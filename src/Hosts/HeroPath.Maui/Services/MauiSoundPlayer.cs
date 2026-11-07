using HeroPath.Shared.Application.Contracts;
using Microsoft.JSInterop;

namespace HeroPath.Maui.Services;

/// <summary>
/// <see cref="ISoundPlayer"/> on Web Audio in the Android WebView: loads <c>js/sound.js</c> (a copy of the web host's file) on first use, relative to the base href.
/// Unavailable interop or audio stays silent; a cancellation requested by the caller is not swallowed.
/// </summary>
internal sealed class MauiSoundPlayer(IJSRuntime js) : ISoundPlayer, IAsyncDisposable
{
    private IJSObjectReference? _module;

    public async ValueTask PlayAsync(SoundEffect effect, CancellationToken cancellationToken)
    {
        try
        {
            _module ??= await js.InvokeAsync<IJSObjectReference>("import", cancellationToken, "./js/sound.js");
            await _module.InvokeVoidAsync("play", cancellationToken, effect.ToString().ToLowerInvariant());
        }
        catch (Exception ex) when (IsUnavailable(ex, cancellationToken))
        {
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_module is not { } module)
        {
            return;
        }

        _module = null;
        try
        {
            await module.DisposeAsync();
        }
        catch (Exception ex) when (ex is JSException or JSDisconnectedException or InvalidOperationException)
        {
        }
    }

    private static bool IsUnavailable(Exception exception, CancellationToken cancellationToken) => exception switch
    {
        JSException or JSDisconnectedException or InvalidOperationException => true,
        OperationCanceledException => !cancellationToken.IsCancellationRequested,
        _ => false,
    };
}
