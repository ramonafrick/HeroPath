using HeroPath.Shared.Application.Contracts;

namespace HeroPath.Maui.Services;

/// <summary>Touch devices have no keyboard shortcuts: the subscription is silent.</summary>
internal sealed class NoOpKeyboardShortcuts : IKeyboardShortcuts
{
    public ValueTask<IAsyncDisposable> SubscribeAsync(IReadOnlyCollection<KeyChord> handled, Func<string, bool, Task> onKey, CancellationToken cancellationToken) =>
        ValueTask.FromResult<IAsyncDisposable>(new Subscription());

    private sealed class Subscription : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
