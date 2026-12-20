using HeroPath.E2E.Infrastructure;
using static Microsoft.Playwright.Assertions;

namespace HeroPath.E2E;

/// <summary>M7 S2b: landscape phones and tablets. Board on the left and fixed in view, one scrolling column of tools and program on the right.</summary>
public class LandscapeLayoutTests(AppFixture app)
{
    private static string Tag(int width, int height) => $"{width}x{height}";

    private static Task WaitFramesAsync(IPage page) =>
        page.EvaluateAsync("() => new Promise(r => requestAnimationFrame(() => requestAnimationFrame(r)))");

    private static async Task AssertLandscapeLayoutAsync(IPage page, string panelId, bool boardIsSticky = true)
    {
        await MobileAssertions.AssertBoardLeftOfPanelAsync(page, "game-board", panelId);
        if (boardIsSticky)
        {
            await MobileAssertions.AssertBoardStaysInViewWhenScrolledAsync(page, "game-board");
        }
    }

    [Theory]
    [InlineData(844, 390)]
    [InlineData(915, 412)]
    [InlineData(960, 600)]
    [InlineData(1024, 600)]
    [InlineData(1024, 768)]
    [InlineData(1280, 800)]
    public async Task StartPage_InLandscape_FitsAndLevelsAreNextToTheChoice(int width, int height)
    {
        Assert.SkipUnless(E2EEnvironment.Enabled, "Set HEROPATH_E2E=1 to run E2E tests.");

        await using var context = await app.NewMobileContextAsync("de-CH", width, height);
        var page = await context.NewPageAsync();
        var errors = BrowserErrors.Track(page);
        await page.GotoAsync("./");
        await page.WaitForRenderedAsync("[data-testid=start-page]", errors);

        foreach (var lang in new[] { "de", "en" })
        {
            await MobileLayoutTests.SwitchLanguageAsync(page, lang);
            await Screenshots.CaptureAsync(page, $"m7-start-landscape-layout.{Tag(width, height)}.{lang}");
            await MobileLayoutTests.AssertPageFitsAsync(page, "app-title", "sound-toggle", "language-de", "language-en", "hero-max", "hero-lisa", "hero-name", "start-go", "start-build");
            await MobileAssertions.AssertReachableAsync(page, "hero-lisa", "hero-name", "level-card-easy-2", "start-go", "start-build");

            var goBox = await page.GetByTestId("start-go").BoundingBoxAsync();
            var cardBox = await page.GetByTestId("level-card-free-field").BoundingBoxAsync();
            Assert.True(goBox is not null && cardBox is not null && cardBox.X > goBox.X + goBox.Width - 1, "the level cards are not next to the hero choice");
        }

        Assert.Empty(errors.Errors);
    }

    [Theory]
    [InlineData(844, 390)]
    [InlineData(915, 412)]
    [InlineData(960, 600)]
    [InlineData(1024, 600)]
    [InlineData(1024, 768)]
    [InlineData(1280, 800)]
    public async Task PlayPage_InLandscape_KeepsBoardInViewAndIsSolvedByTapOnly(int width, int height)
    {
        Assert.SkipUnless(E2EEnvironment.Enabled, "Set HEROPATH_E2E=1 to run E2E tests.");

        await using var context = await app.NewMobileContextAsync("de-CH", width, height);
        var page = await context.NewPageAsync();
        var errors = BrowserErrors.Track(page);
        await MobileLayoutTests.StartByTapAsync(page, errors, "strawberries");
        var tag = Tag(width, height);

        foreach (var lang in new[] { "de", "en" })
        {
            await MobileLayoutTests.SwitchLanguageAsync(page, lang);
            await WaitFramesAsync(page);
            await Screenshots.CaptureViewportAsync(page, $"m7-play-landscape-sticky.{tag}.{lang}");

            await MobileAssertions.AssertFullyInViewportAsync(page, "game-board");
            var cell = await page.GetByTestId("cell-0-0").BoundingBoxAsync();
            await MobileLayoutTests.AssertPageFitsAsync(page, MobileLayoutTests._playElements);
            await MobileAssertions.AssertNamesNotClippedAsync(page);
            await AssertLandscapeLayoutAsync(page, "side-panel");

            var program = await page.GetByTestId("program").BoundingBoxAsync();
            var programFits = await page.EvaluateAsync<bool>("() => { const r = document.querySelector(\"[data-testid='program']\").getBoundingClientRect(); return r.top >= 0 && r.bottom <= innerHeight; }");
            var scrollRoom = await page.EvaluateAsync<int>("() => document.documentElement.scrollHeight - innerHeight");
            await File.WriteAllTextAsync(
                Path.Combine(E2EEnvironment.ScreenshotDirectory, $"m7-landscape-fit.{tag}.{lang}.txt"),
                $"viewport {tag}: cell {cell?.Width:0.#} px, program top {program?.Y:0} bottom {program?.Y + program?.Height:0}, program fully visible at ready: {programFits}, page scroll room {scrollRoom} px",
                TestContext.Current.CancellationToken);
            if (height >= 600)
            {
                Assert.True(programFits, $"at {tag} the program drop zone is not fully visible next to the board without scrolling (top {program?.Y}, height {program?.Height})");
                await MobileAssertions.AssertFullyInViewportAsync(page, "game-board", "control-play", "program");
            }

            await MobileAssertions.AssertReachableAsync(page, "level-picker", "palette-up", "palette-right", "palette-repeat", "control-play", "control-debug", "control-reset", "control-tempo", "status", "message", "program");
            await page.EvaluateAsync("() => window.scrollTo(0, 0)");
        }

        string[] moves = ["right", "right", "up", "up", "up", "right", "right", "right", "up", "up"];
        foreach (var move in moves)
        {
            await page.GetByTestId($"palette-{move}").TapAsync();
        }

        await Expect(page.GetByTestId("program-block")).ToHaveCountAsync(moves.Length);
        await page.EvaluateAsync("() => window.scrollTo(0, 0)");
        await WaitFramesAsync(page);
        await Screenshots.CaptureViewportAsync(page, $"m7-play-landscape-program.{tag}.en");
        await MobileLayoutTests.AssertPageFitsAsync(page, MobileLayoutTests._playElements);
        await AssertLandscapeLayoutAsync(page, "side-panel");
        await page.EvaluateAsync("() => window.scrollTo(0, document.documentElement.scrollHeight)");
        await Screenshots.CaptureViewportAsync(page, $"m7-play-landscape-scrolled.{tag}.en");
        await MobileAssertions.AssertReachableAsync(page, "program-select-10", "control-play");

        await page.GetByTestId("control-tempo").FillAsync("2");
        await page.GetByTestId("control-play").TapAsync();
        await Expect(page.GetByTestId("status")).ToHaveAttributeAsync("data-state", "succeeded", new() { Timeout = 30_000 });
        await Screenshots.CaptureViewportAsync(page, $"m7-play-landscape-success.{tag}.en");
        await MobileLayoutTests.AssertPageFitsAsync(page, MobileLayoutTests._successElements);
        await AssertLandscapeLayoutAsync(page, "side-panel");
        await MobileAssertions.AssertReachableAsync(page, "message", "next-level", "control-reset");
        await MobileLayoutTests.SwitchLanguageAsync(page, "de");
        await Screenshots.CaptureViewportAsync(page, $"m7-play-landscape-success.{tag}.de");
        await MobileLayoutTests.AssertPageFitsAsync(page, MobileLayoutTests._successElements);

        await page.GetByTestId("next-level").TapAsync();
        await Expect(page.GetByTestId("status")).ToHaveAttributeAsync("data-state", "ready");

        Assert.Empty(errors.Errors);
    }

    [Theory]
    [InlineData("long-road", 844, 390)]
    [InlineData("castle-maze", 844, 390)]
    [InlineData("custom-narrow1", 844, 390)]
    [InlineData("long-road", 1024, 600)]
    [InlineData("castle-maze", 1024, 600)]
    [InlineData("custom-narrow1", 1024, 600)]
    [InlineData("long-road", 1280, 800)]
    [InlineData("castle-maze", 1280, 800)]
    [InlineData("custom-narrow1", 1280, 800)]
    public async Task PlayPage_InLandscape_WideAndTallBoardsKeepTheLayout(string levelId, int width, int height)
    {
        Assert.SkipUnless(E2EEnvironment.Enabled, "Set HEROPATH_E2E=1 to run E2E tests.");

        await using var context = await app.NewMobileContextAsync("de-CH", width, height);
        var page = await context.NewPageAsync();
        await page.AddInitScriptAsync(
            $"if (localStorage.getItem('heropath.levels') === null) localStorage.setItem('heropath.levels', {System.Text.Json.JsonSerializer.Serialize(MobileLayoutTests.NarrowLevel)});");
        var errors = BrowserErrors.Track(page);
        await MobileLayoutTests.StartByTapAsync(page, errors, levelId);

        foreach (var lang in new[] { "de", "en" })
        {
            await MobileLayoutTests.SwitchLanguageAsync(page, lang);
            await WaitFramesAsync(page);
            await Screenshots.CaptureViewportAsync(page, $"m7-play-landscape-{levelId}.{Tag(width, height)}.{lang}");
            await MobileAssertions.AssertFullyInViewportAsync(page, "game-board");
            await MobileLayoutTests.AssertPageFitsAsync(page, MobileLayoutTests._playElements);
            await MobileAssertions.AssertNamesNotClippedAsync(page);
            await AssertLandscapeLayoutAsync(page, "side-panel");
            await MobileAssertions.AssertReachableAsync(page, "palette-up", "control-play", "program");
            await page.EvaluateAsync("() => window.scrollTo(0, 0)");
        }

        Assert.Empty(errors.Errors);
    }

    [Theory]
    [InlineData(844, 390)]
    [InlineData(915, 412)]
    [InlineData(960, 600)]
    [InlineData(1024, 600)]
    [InlineData(1024, 768)]
    [InlineData(1280, 800)]
    public async Task EditorPage_InLandscape_KeepsBoardInViewAndBuildsByTap(int width, int height)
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
        var tag = Tag(width, height);

        foreach (var lang in new[] { "de", "en" })
        {
            await MobileLayoutTests.SwitchLanguageAsync(page, lang);
            await WaitFramesAsync(page);
            await Screenshots.CaptureViewportAsync(page, $"m7-editor-landscape.{tag}.{lang}");
            await MobileLayoutTests.AssertPageFitsAsync(page, "editor-back", "game-board", "editor-panel");
            await LayoutAssertions.AssertToolLabelsFitAsync(page);
            await AssertLandscapeLayoutAsync(page, "editor-panel");
            await MobileAssertions.AssertReachableAsync(page, "editor-back", "edit-cell-0-0", "editor-tool-tree", "editor-width-plus", "editor-clear", "editor-name", "editor-save", "editor-import", "editor-new");
            var cell = await page.GetByTestId("edit-cell-5-5").BoundingBoxAsync();
            Assert.True(cell is { Width: >= 27.5f }, $"editor cell is {cell?.Width} px wide");
            await page.EvaluateAsync("() => window.scrollTo(0, 0)");
        }

        await page.GetByTestId("editor-tool-tree").TapAsync();
        await page.GetByTestId("edit-cell-4-4").TapAsync();
        await Expect(page.GetByTestId("edit-cell-4-4")).ToHaveAttributeAsync("data-kind", "tree");
        await page.GetByTestId("editor-name").FillAsync("Quer-Weg");
        await page.GetByTestId("editor-save").TapAsync();
        await Expect(page.GetByTestId("editor-saved")).ToBeVisibleAsync();
        await MobileAssertions.AssertReachableAsync(page, "editor-saved", "editor-save", "editor-try");
        await Screenshots.CaptureViewportAsync(page, $"m7-editor-landscape-saved.{tag}.en");
        await MobileLayoutTests.AssertPageFitsAsync(page, "game-board", "editor-panel");
        await AssertLandscapeLayoutAsync(page, "editor-panel");

        Assert.Empty(errors.Errors);
    }
}
