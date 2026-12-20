using HeroPath.E2E.Infrastructure;
using static Microsoft.Playwright.Assertions;

namespace HeroPath.E2E;

/// <summary>M7 S2: Start, Play and Editor on touch phones (portrait and landscape) and tablets, driven by taps.</summary>
public class MobileLayoutTests(AppFixture app)
{
    internal static readonly string[] _playElements =
    [
        "level-name", "hero-badge", "game-board", "level-picker", "palette", "control-play", "control-debug", "control-reset",
        "control-tempo", "status", "message", "program",
    ];

    /// <summary>Only present while there is something to say (an empty program gets a hint, a long program does not).</summary>
    internal static readonly string[] _optionalElements = ["message"];

    internal static readonly string[] _successElements = [.. _playElements, "next-level"];

    internal const string NarrowLevel = """
        [
          {"schemaVersion":1,"id":"custom-narrow1","name":"Turm","width":3,"height":20,
           "start":{"x":1,"y":19},"goal":{"x":1,"y":0},"requireAllItems":false,"obstacles":[],"items":[]}
        ]
        """;

    internal static async Task SwitchLanguageAsync(IPage page, string lang)
    {
        await page.GetByTestId($"language-{lang}").TapAsync();
        await Expect(page.GetByTestId($"language-{lang}")).ToHaveAttributeAsync("aria-pressed", "true");
    }

    internal static async Task StartByTapAsync(IPage page, BrowserErrors errors, string levelId)
    {
        await page.GotoAsync("./");
        await page.WaitForRenderedAsync("[data-testid=start-page]", errors);
        await page.GetByTestId($"level-card-{levelId}").TapAsync();
        await page.GetByTestId("start-go").TapAsync();
        await page.WaitForRenderedAsync("[data-testid=game-board]", errors);
    }

    internal static async Task AssertPageFitsAsync(IPage page, params string[] elements)
    {
        await MobileAssertions.AssertNoHorizontalOverflowAsync(page);
        await MobileAssertions.AssertTapTargetsAsync(page);
        if (elements.Length > 0)
        {
            await MobileAssertions.AssertNoOverlapAsync(page, elements.Where(id => !_optionalElements.Contains(id)), elements.Where(_optionalElements.Contains));
        }
    }

    [Theory]
    [InlineData(360, 740, "portrait")]
    [InlineData(390, 844, "portrait")]
    [InlineData(412, 915, "portrait")]
    [InlineData(915, 412, "landscape")]
    [InlineData(844, 390, "landscape")]
    [InlineData(768, 1024, "tablet")]
    [InlineData(1024, 768, "tablet")]
    public async Task StartPage_FitsTheScreen_AndIsUsableByTap(int width, int height, string kind)
    {
        Assert.SkipUnless(E2EEnvironment.Enabled, "Set HEROPATH_E2E=1 to run E2E tests.");

        await using var context = await app.NewMobileContextAsync("de-CH", width, height);
        var page = await context.NewPageAsync();
        var errors = BrowserErrors.Track(page);
        await page.GotoAsync("./");
        await page.WaitForRenderedAsync("[data-testid=start-page]", errors);

        foreach (var lang in new[] { "de", "en" })
        {
            await SwitchLanguageAsync(page, lang);
            await Screenshots.CaptureAsync(page, $"m7-start-{kind}.{width}x{height}.{lang}");
            await AssertPageFitsAsync(page, "app-title", "sound-toggle", "language-de", "language-en", "hero-max", "hero-lisa", "hero-name", "start-go", "start-build");
            await MobileAssertions.AssertReachableAsync(page, "hero-lisa", "hero-name", "level-card-easy-2", "start-go", "start-build");
        }

        await page.GetByTestId("hero-lisa").TapAsync();
        await Expect(page.GetByTestId("hero-lisa")).ToHaveAttributeAsync("aria-pressed", "true");
        await page.GetByTestId("level-card-easy-1").TapAsync();
        await page.GetByTestId("start-go").TapAsync();
        await page.WaitForRenderedAsync("[data-testid=game-board]", errors);

        Assert.Empty(errors.Errors);
    }

    [Theory]
    [InlineData(360, 740, "portrait")]
    [InlineData(390, 844, "portrait")]
    [InlineData(412, 915, "portrait")]
    [InlineData(915, 412, "landscape")]
    [InlineData(844, 390, "landscape")]
    [InlineData(768, 1024, "tablet")]
    [InlineData(1024, 768, "tablet")]
    public async Task PlayPage_FitsTheScreen_AndIsSolvedByTapOnly(int width, int height, string kind)
    {
        Assert.SkipUnless(E2EEnvironment.Enabled, "Set HEROPATH_E2E=1 to run E2E tests.");

        await using var context = await app.NewMobileContextAsync("de-CH", width, height);
        var page = await context.NewPageAsync();
        var errors = BrowserErrors.Track(page);
        await StartByTapAsync(page, errors, "strawberries");

        foreach (var lang in new[] { "de", "en" })
        {
            await SwitchLanguageAsync(page, lang);
            await Screenshots.CaptureAsync(page, $"m7-play-{kind}.{width}x{height}.{lang}");
            await AssertPageFitsAsync(page, _playElements);
            await MobileAssertions.AssertNamesNotClippedAsync(page);
            await MobileAssertions.AssertReachableAsync(page, "level-picker", "palette-up", "palette-right", "palette-repeat", "control-play", "control-debug", "control-reset", "control-tempo", "status", "message", "program");
        }

        string[] moves = ["right", "right", "up", "up", "up", "right", "right", "right", "up", "up"];
        foreach (var move in moves)
        {
            await page.GetByTestId($"palette-{move}").TapAsync();
        }

        await Expect(page.GetByTestId("program-block")).ToHaveCountAsync(moves.Length);
        await Screenshots.CaptureAsync(page, $"m7-play-program-{kind}.{width}x{height}.en");
        await AssertPageFitsAsync(page, _playElements);
        await MobileAssertions.AssertReachableAsync(page, "program-select-10", "control-play");
        await page.GetByTestId("program-select-10").TapAsync();
        await AssertPageFitsAsync(page, _playElements);
        await MobileAssertions.AssertReachableAsync(page, "program-remove", "program-up", "program-down");
        await page.GetByTestId("program-select-10").TapAsync();

        await page.GetByTestId("control-tempo").FillAsync("2");
        await page.GetByTestId("control-play").TapAsync();
        await Expect(page.GetByTestId("status")).ToHaveAttributeAsync("data-state", "succeeded", new() { Timeout = 30_000 });
        await Screenshots.CaptureAsync(page, $"m7-play-success-{kind}.{width}x{height}.en");
        await AssertPageFitsAsync(page, _successElements);
        await MobileAssertions.AssertReachableAsync(page, "message", "next-level", "control-reset");

        await SwitchLanguageAsync(page, "de");
        await Screenshots.CaptureAsync(page, $"m7-play-success-{kind}.{width}x{height}.de");
        await AssertPageFitsAsync(page, _successElements);

        await page.GetByTestId("next-level").TapAsync();
        await Expect(page.GetByTestId("status")).ToHaveAttributeAsync("data-state", "ready");

        Assert.Empty(errors.Errors);
    }

    [Theory]
    [InlineData("long-road", 360, 740, "portrait")]
    [InlineData("castle-maze", 360, 740, "portrait")]
    [InlineData("custom-narrow1", 360, 740, "portrait")]
    [InlineData("long-road", 412, 915, "portrait")]
    [InlineData("castle-maze", 412, 915, "portrait")]
    [InlineData("custom-narrow1", 412, 915, "portrait")]
    [InlineData("long-road", 915, 412, "landscape")]
    [InlineData("castle-maze", 844, 390, "landscape")]
    [InlineData("custom-narrow1", 844, 390, "landscape")]
    [InlineData("long-road", 768, 1024, "tablet")]
    [InlineData("custom-narrow1", 768, 1024, "tablet")]
    [InlineData("long-road", 1024, 768, "tablet")]
    [InlineData("castle-maze", 1024, 768, "tablet")]
    public async Task PlayPage_WideAndTallBoards_FitTheScreen(string levelId, int width, int height, string kind)
    {
        Assert.SkipUnless(E2EEnvironment.Enabled, "Set HEROPATH_E2E=1 to run E2E tests.");

        await using var context = await app.NewMobileContextAsync("de-CH", width, height);
        var page = await context.NewPageAsync();
        await page.AddInitScriptAsync(
            $"if (localStorage.getItem('heropath.levels') === null) localStorage.setItem('heropath.levels', {System.Text.Json.JsonSerializer.Serialize(NarrowLevel)});");
        var errors = BrowserErrors.Track(page);
        await StartByTapAsync(page, errors, levelId);

        foreach (var lang in new[] { "de", "en" })
        {
            await SwitchLanguageAsync(page, lang);
            await Screenshots.CaptureAsync(page, $"m7-play-{levelId}-{kind}.{width}x{height}.{lang}");
            await AssertPageFitsAsync(page, _playElements);
            await MobileAssertions.AssertNamesNotClippedAsync(page);
            await MobileAssertions.AssertReachableAsync(page, "game-board", "palette-up", "control-play", "program");
        }

        Assert.Empty(errors.Errors);
    }

    [Theory]
    [InlineData(360, 740, "portrait")]
    [InlineData(390, 844, "portrait")]
    [InlineData(412, 915, "portrait")]
    [InlineData(915, 412, "landscape")]
    [InlineData(844, 390, "landscape")]
    [InlineData(768, 1024, "tablet")]
    [InlineData(1024, 768, "tablet")]
    public async Task EditorPage_FitsTheScreen_AndBuildsByTap(int width, int height, string kind)
    {
        Assert.SkipUnless(E2EEnvironment.Enabled, "Set HEROPATH_E2E=1 to run E2E tests.");

        await using var context = await app.NewMobileContextAsync("de-CH", width, height);
        var page = await context.NewPageAsync();
        var errors = BrowserErrors.Track(page);
        await page.GotoAsync("./");
        await page.WaitForRenderedAsync("[data-testid=start-page]", errors);
        await page.GetByTestId("start-build").TapAsync();
        await page.WaitForRenderedAsync("[data-testid=editor-page]", errors);
        await Expect(page.GetByTestId("edit-cell-0-0")).ToBeVisibleAsync();

        foreach (var lang in new[] { "de", "en" })
        {
            await SwitchLanguageAsync(page, lang);
            await AssertPageFitsAsync(page, "editor-back", "game-board", "editor-panel");
            await LayoutAssertions.AssertToolLabelsFitAsync(page);
            await MobileAssertions.AssertReachableAsync(page, "editor-back", "edit-cell-0-0", "editor-tool-tree", "editor-width-plus", "editor-clear", "editor-name", "editor-save", "editor-import", "editor-new");
            var cell = await page.GetByTestId("edit-cell-5-5").BoundingBoxAsync();
            Assert.True(cell is { Width: >= 27.5f }, $"editor cell is {cell?.Width} px wide");
            await Screenshots.CaptureAsync(page, $"m7-editor-{kind}.{width}x{height}.{lang}");
        }

        await page.GetByTestId("editor-tool-tree").TapAsync();
        await page.GetByTestId("edit-cell-4-4").TapAsync();
        await Expect(page.GetByTestId("edit-cell-4-4")).ToHaveAttributeAsync("data-kind", "tree");
        await page.GetByTestId("editor-name").FillAsync("Telefon-Weg");
        await page.GetByTestId("editor-save").TapAsync();
        await Expect(page.GetByTestId("editor-saved")).ToBeVisibleAsync();
        await Screenshots.CaptureAsync(page, $"m7-editor-saved-{kind}.{width}x{height}.en");
        await MobileAssertions.AssertReachableAsync(page, "editor-saved", "editor-save", "editor-try");
        await AssertPageFitsAsync(page, "game-board", "editor-panel");

        Assert.Empty(errors.Errors);
    }
}
