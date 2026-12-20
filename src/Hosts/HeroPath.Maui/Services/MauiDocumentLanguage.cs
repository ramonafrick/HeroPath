using HeroPath.Shared.Application.Contracts;
using Microsoft.JSInterop;

namespace HeroPath.Maui.Services;

/// <summary>
/// <see cref="IDocumentLanguage"/> on the <c>lang</c> attribute of the html element in the BlazorWebView. Unavailable interop stays silent;
/// a cancellation requested by the caller is not swallowed.
/// </summary>
internal sealed class MauiDocumentLanguage(IJSRuntime js) : IDocumentLanguage
{
    public async ValueTask SetAsync(string cultureName, CancellationToken cancellationToken)
    {
        try
        {
            await js.InvokeVoidAsync("document.documentElement.setAttribute", cancellationToken, "lang", cultureName);
        }
        catch (Exception ex) when (JsInterop.IsUnavailable(ex, cancellationToken))
        {
        }
    }
}
