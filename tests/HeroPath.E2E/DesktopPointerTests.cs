using HeroPath.E2E.Infrastructure;
using static Microsoft.Playwright.Assertions;

namespace HeroPath.E2E;

/// <summary>
/// M7 phase-6 review: windows with a mouse keep the desktop layout, also between 640 and 1311 px (the landscape touch layout needs a
/// coarse pointer), and keep the keyboard shortcut list.
/// </summary>
public class DesktopPointerTests(AppFixture app)
{
    [Theory]
    [InlineData(1280, 720)]
    [InlineData(1100, 700)]
    public async Task PlayPage_WithAMouse_KeepsTheDesktopLayout_AndTheShortcutList(int width, int height)
    {
        Assert.SkipUnless(E2EEnvironment.Enabled, "Set HEROPATH_E2E=1 to run E2E tests.");

        await using var context = await app.NewContextAsync("de-CH", width, height);
        var page = await context.NewPageAsync();
        var errors = BrowserErrors.Track(page);
        await page.StartGameAsync(errors, "strawberries");
        var tag = $"{width}x{height}";

        Assert.False(await page.EvaluateAsync<bool>("() => matchMedia('(pointer: coarse)').matches"));
        var style = await page.EvaluateAsync<string>(@"() => {
            const area = getComputedStyle(document.querySelector('.board-area'));
            const name = getComputedStyle(document.querySelector('[data-testid=hero-badge-name]'));
            const heading = document.querySelector('[data-testid=level-name]').getBoundingClientRect();
            return `${area.position}|${name.textOverflow}|${name.maxWidth}|${heading.width > 20}`;
        }");
        Assert.Equal("static|ellipsis|160px|true", style);

        await Expect(page.GetByTestId("shortcut-help-toggle")).ToBeVisibleAsync();
        await Expect(page.GetByTestId("side-actions")).ToBeVisibleAsync();
        await Screenshots.CaptureAsync(page, $"desktop-pointer.play.{tag}.de");
        await MobileAssertions.AssertNoHorizontalOverflowAsync(page);
        await MobileAssertions.AssertNoOverlapAsync(page, [.. MobileLayoutTests._playElements.Except(MobileLayoutTests._optionalElements), "side-actions"], MobileLayoutTests._optionalElements);
        var panel = await page.EvaluateAsync<string>("() => `${getComputedStyle(document.querySelector('[data-testid=side-panel]')).display}|${getComputedStyle(document.querySelector('.side-tools')).display}|${getComputedStyle(document.querySelector('[data-testid=control-tempo]').closest('.controls')).display}`");
        Assert.Equal("flex|flex|flex", panel);

        await page.GetByTestId("shortcut-help-toggle").ClickAsync();
        await Screenshots.CaptureAsync(page, $"desktop-pointer.play-help.{tag}.de");
        await page.GetByTestId("shortcut-help-toggle").ClickAsync();

        await page.GotoAsync("./");
        await page.WaitForRenderedAsync("[data-testid=start-page]", errors);
        await page.GetByTestId("start-build").ClickAsync();
        await page.WaitForRenderedAsync("[data-testid=editor-page]", errors);
        var board = await page.EvaluateAsync<string>("() => getComputedStyle(document.querySelector('[data-testid=game-board]')).position");
        Assert.NotEqual("sticky", board);
        await Screenshots.CaptureAsync(page, $"desktop-pointer.editor.{tag}.de");
        await MobileAssertions.AssertNoHorizontalOverflowAsync(page);

        Assert.Empty(errors.Errors);
    }

    [Fact]
    public async Task StartPage_WithAMouse_KeepsTheNarrowLayout_At900px()
    {
        Assert.SkipUnless(E2EEnvironment.Enabled, "Set HEROPATH_E2E=1 to run E2E tests.");

        await using var context = await app.NewContextAsync("de-CH", 900, 600);
        var page = await context.NewPageAsync();
        var errors = BrowserErrors.Track(page);
        await page.GotoAsync("./");
        await page.WaitForRenderedAsync("[data-testid=start-page]", errors);

        var columns = await page.EvaluateAsync<int>("() => getComputedStyle(document.querySelector('[data-testid=start-page]')).gridTemplateColumns.split(' ').length");
        Assert.Equal(1, columns);
        await Screenshots.CaptureAsync(page, "desktop-pointer.start.900x600.de");
        await MobileAssertions.AssertNoHorizontalOverflowAsync(page);

        Assert.Empty(errors.Errors);
    }
}
