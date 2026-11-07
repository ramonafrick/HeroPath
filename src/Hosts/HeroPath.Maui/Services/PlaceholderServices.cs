using System.Collections.Concurrent;
using HeroPath.Shared.Application.Contracts;

namespace HeroPath.Maui.Services;

// S1 placeholder: memory only, nothing survives an app restart. Replaced in S3.
internal sealed class PlaceholderAppStorage : IAppStorage
{
    private readonly ConcurrentDictionary<string, string> _values = new();

    public ValueTask<string?> GetAsync(string key, CancellationToken cancellationToken) =>
        ValueTask.FromResult(_values.TryGetValue(key, out var value) ? value : null);

    public ValueTask<bool> SetAsync(string key, string value, CancellationToken cancellationToken)
    {
        _values[key] = value;
        return ValueTask.FromResult(true);
    }

    public ValueTask<bool> RemoveAsync(string key, CancellationToken cancellationToken)
    {
        _values.TryRemove(key, out _);
        return ValueTask.FromResult(true);
    }
}

internal sealed class PlaceholderDocumentLanguage : IDocumentLanguage
{
    public ValueTask SetAsync(string cultureName, CancellationToken cancellationToken) => ValueTask.CompletedTask;
}

internal sealed class PlaceholderFileDownload : IFileDownload
{
    public ValueTask<bool> SaveTextAsync(string fileName, string content, CancellationToken cancellationToken) => ValueTask.FromResult(false);
}

internal sealed class PlaceholderSoundPlayer : ISoundPlayer
{
    public ValueTask PlayAsync(SoundEffect effect, CancellationToken cancellationToken) => ValueTask.CompletedTask;
}

internal sealed class PlaceholderKeyboardShortcuts : IKeyboardShortcuts
{
    public ValueTask<IAsyncDisposable> SubscribeAsync(IReadOnlyCollection<KeyChord> handled, Func<string, bool, Task> onKey, CancellationToken cancellationToken) =>
        ValueTask.FromResult<IAsyncDisposable>(new Subscription());

    private sealed class Subscription : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
