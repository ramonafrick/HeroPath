using System.Text;

namespace HeroPath.Maui.Services;

/// <summary>
/// Temporary export files for the share sheet. No MAUI types, so a net10.0 test project links this file.
/// The file name given by the caller is never trusted: only ASCII letters, digits, <c>-</c>, <c>_</c> and single dots survive, the extension is always <c>.json</c>.
/// </summary>
public static class ExportFiles
{
    public const string Extension = ".json";
    public const int MaxBaseLength = 60;
    private const string FallbackName = "level";

    public static string SanitizeFileName(string? name)
    {
        var text = name ?? string.Empty;
        if (text.EndsWith(Extension, StringComparison.OrdinalIgnoreCase))
        {
            text = text[..^Extension.Length];
        }

        var builder = new StringBuilder();
        foreach (var c in text)
        {
            var mapped = c is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9') or '_' or '.' ? c : '-';
            if (mapped is '.' or '-' && builder.Length > 0 && builder[^1] == mapped)
            {
                continue;
            }

            builder.Append(mapped);
        }

        var baseName = Trim(builder.ToString());
        if (baseName.Length > MaxBaseLength)
        {
            baseName = Trim(baseName[..MaxBaseLength]);
        }

        return (baseName.Length == 0 ? FallbackName : baseName) + Extension;
    }

    /// <summary>
    /// Writes <paramref name="content"/> as UTF-8 (no byte order mark) to <paramref name="directory"/> under the sanitized name through a temporary file.
    /// Returns the full path, or <c>null</c> when it could not be written. Only the caller's cancellation propagates.
    /// </summary>
    public static async Task<string?> WriteAsync(string directory, string fileName, string content, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var path = Path.Combine(directory, SanitizeFileName(fileName));
        var temporaryPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(directory);
            await File.WriteAllTextAsync(temporaryPath, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), cancellationToken);
            File.Move(temporaryPath, path, overwrite: true);
            return path;
        }
        catch (Exception ex) when (!(ex is OperationCanceledException && cancellationToken.IsCancellationRequested))
        {
            TryDelete(temporaryPath);
            return null;
        }
        catch
        {
            TryDelete(temporaryPath);
            throw;
        }
    }

    /// <summary>Deletes the files in <paramref name="directory"/> that were last written more than <paramref name="maxAge"/> before <paramref name="utcNow"/>. Never throws.</summary>
    public static void DeleteOlderThan(string directory, TimeSpan maxAge, DateTime utcNow)
    {
        try
        {
            foreach (var file in Directory.EnumerateFiles(directory))
            {
                if (utcNow - File.GetLastWriteTimeUtc(file) > maxAge)
                {
                    TryDelete(file);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static string Trim(string value) => value.Trim('.', '-', '_');

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}
