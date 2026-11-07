using System.Text;
using HeroPath.Shared.Application.Contracts;

namespace HeroPath.Maui.Services;

/// <summary>
/// <see cref="IAppStorage"/> on plain files, one file per key in <c>directory</c>. No MAUI types, so a net10.0 test project links this file.
/// Only the keys of <see cref="StorageKeys"/> are accepted and each maps to a fixed file name: the key is never used as a path.
/// Writes go to a temporary file first and replace the target by a move, so a crash never leaves half a value.
/// Unavailable, full or unwritable storage gives <c>null</c> / <c>false</c>; only the caller's cancellation propagates.
/// </summary>
/// <param name="directory">Folder for the files; created on the first write.</param>
/// <param name="maxValueLength">Longest value in characters that is stored or read back.</param>
public sealed class FileAppStorage(string directory, int maxValueLength) : IAppStorage
{
    private const string TemporaryExtension = ".tmp";
    private const int MaxBytesPerChar = 3;

    private static readonly Dictionary<string, string> _fileNames = new(StringComparer.Ordinal)
    {
        [StorageKeys.Language] = "language.txt",
        [StorageKeys.CustomLevels] = "levels.json",
        [StorageKeys.Sound] = "sound.txt",
    };

    private static readonly UTF8Encoding _utf8 = new(encoderShouldEmitUTF8Identifier: false);

    private readonly SemaphoreSlim _gate = new(1, 1);
    private bool _staleCleaned;

    public async ValueTask<string?> GetAsync(string key, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!TryGetPath(key, out var path))
        {
            return null;
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            var file = new FileInfo(path);
            if (!file.Exists || file.Length > (long)maxValueLength * MaxBytesPerChar)
            {
                return null;
            }

            var value = await File.ReadAllTextAsync(path, _utf8, cancellationToken);
            return value.Length > maxValueLength ? null : value;
        }
        catch (Exception ex) when (!IsCallerCancellation(ex, cancellationToken))
        {
            return null;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async ValueTask<bool> SetAsync(string key, string value, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!TryGetPath(key, out var path) || value is null || value.Length > maxValueLength)
        {
            return false;
        }

        await _gate.WaitAsync(cancellationToken);
        var temporaryPath = path + "." + Guid.NewGuid().ToString("N") + TemporaryExtension;
        try
        {
            Directory.CreateDirectory(directory);
            DeleteStaleTemporaryFiles();
            await File.WriteAllTextAsync(temporaryPath, value, _utf8, cancellationToken);
            File.Move(temporaryPath, path, overwrite: true);
            return true;
        }
        catch (Exception ex) when (!IsCallerCancellation(ex, cancellationToken))
        {
            TryDelete(temporaryPath);
            return false;
        }
        catch
        {
            TryDelete(temporaryPath);
            throw;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async ValueTask<bool> RemoveAsync(string key, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!TryGetPath(key, out var path))
        {
            return false;
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }

            return !File.Exists(path);
        }
        catch (Exception ex) when (!IsCallerCancellation(ex, cancellationToken))
        {
            return false;
        }
        finally
        {
            _gate.Release();
        }
    }

    private bool TryGetPath(string key, out string path)
    {
        if (key is not null && _fileNames.TryGetValue(key, out var fileName))
        {
            path = Path.Combine(directory, fileName);
            return true;
        }

        path = string.Empty;
        return false;
    }

    // Leftovers of a crash between write and move; runs once per process, under the gate.
    private void DeleteStaleTemporaryFiles()
    {
        if (_staleCleaned)
        {
            return;
        }

        _staleCleaned = true;
        foreach (var file in Directory.EnumerateFiles(directory, "*" + TemporaryExtension))
        {
            TryDelete(file);
        }
    }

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

    private static bool IsCallerCancellation(Exception exception, CancellationToken cancellationToken) =>
        exception is OperationCanceledException && cancellationToken.IsCancellationRequested;
}
