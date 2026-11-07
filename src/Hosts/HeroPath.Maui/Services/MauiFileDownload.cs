using HeroPath.Shared.Application.Contracts;

namespace HeroPath.Maui.Services;

/// <summary>
/// <see cref="IFileDownload"/> through the Android share sheet: the text is written to a sanitized file in the app cache
/// (<see cref="ExportFiles"/>) and handed to <see cref="Share"/>. Any failure reports <c>false</c>; a cancellation requested by the caller is not swallowed.
/// </summary>
internal sealed class MauiFileDownload : IFileDownload
{
    private const string FolderName = "exports";
    private static readonly TimeSpan _maxAge = TimeSpan.FromDays(1);

    public async ValueTask<bool> SaveTextAsync(string fileName, string content, CancellationToken cancellationToken)
    {
        try
        {
            var directory = Path.Combine(FileSystem.CacheDirectory, FolderName);
            ExportFiles.DeleteOlderThan(directory, _maxAge, DateTime.UtcNow);
            var path = await ExportFiles.WriteAsync(directory, fileName, content, cancellationToken);
            if (path is null)
            {
                return false;
            }

            var request = new ShareFileRequest { Title = Path.GetFileName(path), File = new ShareFile(path, "application/json") };
            await MainThread.InvokeOnMainThreadAsync(() => Share.Default.RequestAsync(request));
            return true;
        }
        catch (Exception ex) when (!(ex is OperationCanceledException && cancellationToken.IsCancellationRequested))
        {
            return false;
        }
    }
}
