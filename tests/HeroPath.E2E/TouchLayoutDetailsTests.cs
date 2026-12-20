using HeroPath.E2E.Infrastructure;
using static Microsoft.Playwright.Assertions;

namespace HeroPath.E2E;

/// <summary>
/// M7 phase-6 review: names that are shown completely, the soft keyboard on a portrait tablet, the Tab order of the side panel and the
/// shortcut list that touch-only devices do not get.
/// </summary>
public class TouchLayoutDetailsTests(AppFixture app)
{
    private const string LongHeroName = "WWWWWWWWWWWWWWWWWWWW";

    private static readonly string _longLevel = System.Text.Json.JsonSerializer.Serialize(new[]
    {
        new
        {
            schemaVersion = 1,
            id = "custom-long",
            name = new string('W', 50),
            width = 10,
            height = 10,
            start = new { x = 0, y = 9 },
            goal = new { x = 9, y = 0 },
            requireAllItems = false,
            obstacles = Array.Empty<object>(),
            items = Array.Empty<object>(),
        },
    });

    [Theory]
    [InlineData(360, 740)]
    [InlineData(390, 844)]
    [InlineData(768, 1024)]
    [InlineData(844, 390)]
    [InlineData(915, 412)]
    [InlineData(1024, 600)]
    [InlineData(1024, 768)]
    [InlineData(1280, 800)]
    public async Task PlayPage_ShowsTheLevelAndHeroNameCompletely_AlsoAtTheMaximumLength(int width, int height)
    {
        Assert.SkipUnless(E2EEnvironment.Enabled, "Set HEROPATH_E2E=1 to run E2E tests.");

        await using var context = await app.NewMobileContextAsync("de-CH", width, height);
        var page = await context.NewPageAsync();
        await page.AddInitScriptAsync($"if (localStorage.getItem('heropath.levels') === null) localStorage.setItem('heropath.levels', {System.Text.Json.JsonSerializer.Serialize(_longLevel)});");
        var errors = BrowserErrors.Track(page);
        var tag = $"{width}x{height}";

        await MobileLayoutTests.StartByTapAsync(page, errors, "strawberries");
        foreach (var lang in new[] { "de", "en" })
        {
            await MobileLayoutTests.SwitchLanguageAsync(page, lang);
            await Expect(page.GetByTestId("hero-badge-name")).ToHaveTextAsync("Max");
            await Screenshots.CaptureViewportAsync(page, $"m7-names-normal.{tag}.{lang}");
            await MobileLayoutTests.AssertPageFitsAsync(page, MobileLayoutTests._playElements);
            await MobileAssertions.AssertNamesNotClippedAsync(page);
        }

        await page.GetByTestId("hero-change").TapAsync();
        await page.WaitForRenderedAsync("[data-testid=start-page]", errors);
        await page.GetByTestId("hero-name").FillAsync(LongHeroName);
        await page.GetByTestId("level-card-custom-long").TapAsync();
        await page.GetByTestId("start-go").TapAsync();
        await page.WaitForRenderedAsync("[data-testid=game-board]", errors);
        await Expect(page.GetByTestId("hero-badge-name")).ToHaveTextAsync(LongHeroName);

        foreach (var lang in new[] { "de", "en" })
        {
            await MobileLayoutTests.SwitchLanguageAsync(page, lang);
            await Screenshots.CaptureViewportAsync(page, $"m7-names-longest.{tag}.{lang}");
            await MobileLayoutTests.AssertPageFitsAsync(page, MobileLayoutTests._playElements);
            await MobileAssertions.AssertNamesNotClippedAsync(page);
            await MobileAssertions.AssertReachableAsync(page, "hero-change", "level-picker", "palette-up", "control-play", "program");
            await page.EvaluateAsync("() => window.scrollTo(0, 0)");
        }

        Assert.Empty(errors.Errors);
    }

    [Fact]
    public async Task SoftKeyboard_OnAPortraitTablet_DoesNotFlipToTheLandscapeLayout()
    {
        Assert.SkipUnless(E2EEnvironment.Enabled, "Set HEROPATH_E2E=1 to run E2E tests.");

        await using var context = await app.NewMobileContextAsync("de-CH", 768, 1024);
        var page = await context.NewPageAsync();
        var errors = BrowserErrors.Track(page);
        await page.GotoAsync("./");
        await page.WaitForRenderedAsync("[data-testid=start-page]", errors);
        await page.GetByTestId("hero-name").TapAsync();
        await Screenshots.CaptureViewportAsync(page, "m7-keyboard-start.768x1024.before");

        // An Android soft keyboard with adjustResize shrinks the viewport but not the screen.
        var cdp = await context.NewCDPSessionAsync(page);
        await cdp.SendAsync("Emulation.setDeviceMetricsOverride", new()
        {
            ["width"] = 768,
            ["height"] = 500,
            ["deviceScaleFactor"] = 2,
            ["mobile"] = true,
            ["screenWidth"] = 768,
            ["screenHeight"] = 1024,
        });

        var state = await page.EvaluateAsync<string>(@"() => `${matchMedia('(orientation: landscape)').matches}|${matchMedia('(min-device-aspect-ratio: 1/1)').matches}|${getComputedStyle(document.querySelector('[data-testid=start-page]')).gridTemplateColumns.split(' ').length}`");
        Assert.Equal("true|false|1", state);
        await Screenshots.CaptureViewportAsync(page, "m7-keyboard-start.768x500.keyboard");
        await MobileAssertions.AssertNoHorizontalOverflowAsync(page);

        await page.GetByTestId("start-build").TapAsync();
        await page.WaitForRenderedAsync("[data-testid=editor-page]", errors);
        await page.GetByTestId("editor-name").TapAsync();
        var board = await page.EvaluateAsync<string>("() => getComputedStyle(document.querySelector('[data-testid=game-board]')).position");
        Assert.NotEqual("sticky", board);
        var stacked = await page.EvaluateAsync<bool>("() => document.querySelector('[data-testid=game-board]').getBoundingClientRect().bottom <= document.querySelector('[data-testid=editor-panel]').getBoundingClientRect().top + 1");
        Assert.True(stacked, "the editor board is not above the panel while the keyboard is open");
        await Screenshots.CaptureViewportAsync(page, "m7-keyboard-editor.768x500.keyboard");
        await MobileAssertions.AssertNoHorizontalOverflowAsync(page);

        Assert.Empty(errors.Errors);
    }

    [Theory]
    [InlineData(390, 844, false)]
    [InlineData(768, 1024, false)]
    [InlineData(844, 390, true)]
    [InlineData(1024, 600, true)]
    [InlineData(1280, 800, true)]
    public async Task PlayPage_TabOrder_FollowsTheVisualOrder_ExceptTheDocumentedLandscapeDeviation(int width, int height, bool landscape)
    {
        Assert.SkipUnless(E2EEnvironment.Enabled, "Set HEROPATH_E2E=1 to run E2E tests.");

        await using var context = await app.NewMobileContextAsync("de-CH", width, height);
        var page = await context.NewPageAsync();
        var errors = BrowserErrors.Track(page);
        await MobileLayoutTests.StartByTapAsync(page, errors, "strawberries");
        await page.GetByTestId("palette-right").TapAsync();
        await page.GetByTestId("palette-up").TapAsync();
        await Expect(page.GetByTestId("program-block")).ToHaveCountAsync(2);

        var result = await TabOrder.WalkAsync(page);
        var message = $"Tab order {string.Join(" > ", result.Tab)}; visual order {string.Join(" > ", result.Visual)}; elements {string.Join(", ", result.Elements)}";
        Directory.CreateDirectory(E2EEnvironment.ScreenshotDirectory);
        await File.WriteAllTextAsync(Path.Combine(E2EEnvironment.ScreenshotDirectory, $"m7-tab-order.{width}x{height}.txt"), message, TestContext.Current.CancellationToken);

        Assert.Equal(["picker", "palette", "buttons", "tempo", "program"], result.Tab);
        if (landscape)
        {
            // Known deviation (blazor-ui skill): the landscape layout shows the program before tempo, the DOM keeps tempo (and the
            // buttons of the actions row) first. If this ever fails because the orders are equal, remove the deviation note.
            Assert.Equal(["picker", "palette", "buttons", "program", "tempo"], result.Visual);
        }
        else
        {
            Assert.Equal(result.Tab, result.Visual);
        }

        Assert.Empty(errors.Errors);
    }

    [Theory]
    [InlineData(390, 844)]
    [InlineData(844, 390)]
    [InlineData(1024, 768)]
    public async Task ShortcutHelp_IsNotOfferedOnTouchOnlyDevices_AndTheProgramIsStillBuiltByTap(int width, int height)
    {
        Assert.SkipUnless(E2EEnvironment.Enabled, "Set HEROPATH_E2E=1 to run E2E tests.");

        await using var context = await app.NewMobileContextAsync("de-CH", width, height);
        var page = await context.NewPageAsync();
        var errors = BrowserErrors.Track(page);
        await MobileLayoutTests.StartByTapAsync(page, errors, "strawberries");

        Assert.True(await page.EvaluateAsync<bool>("() => matchMedia('(hover: none) and (pointer: coarse)').matches"));
        await Expect(page.GetByTestId("shortcut-help")).ToBeHiddenAsync();
        await Expect(page.GetByTestId("shortcut-help-toggle")).ToBeHiddenAsync();
        await Expect(page.GetByTestId("side-actions")).ToBeHiddenAsync();

        string[] moves = ["right", "right", "up", "up", "up", "right", "right", "right", "up", "up"];
        foreach (var move in moves)
        {
            await page.GetByTestId($"palette-{move}").TapAsync();
        }

        await page.GetByTestId("control-tempo").FillAsync("2");
        await page.GetByTestId("control-play").TapAsync();
        await Expect(page.GetByTestId("status")).ToHaveAttributeAsync("data-state", "succeeded", new() { Timeout = 30_000 });
        await Expect(page.GetByTestId("next-level")).ToBeVisibleAsync();
        await Expect(page.GetByTestId("shortcut-help")).ToBeHiddenAsync();
        await MobileAssertions.AssertReachableAsync(page, "next-level");
        await MobileLayoutTests.AssertPageFitsAsync(page, MobileLayoutTests._successElements);
        await Screenshots.CaptureViewportAsync(page, $"m7-no-shortcuts-success.{width}x{height}.de");

        Assert.Empty(errors.Errors);
    }
}
