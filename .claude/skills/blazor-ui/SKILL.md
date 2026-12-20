---
name: blazor-ui
description: Blazor WebAssembly and Razor Class Library conventions for the module UI projects (HeroPath.Shared.UI, HeroPath.Modules.*.UI) and the web host — MAUI-ready component rules (everything in RCLs, no direct localStorage/window access, _content paths), component structure (code-behind, CSS isolation, parameters, EventCallback), GameSession state and re-rendering, ExecutionRunner play loop, Fluent UI Blazor usage, HTML5 drag & drop with click alternative, CSS Grid board and animations, accessibility, IAppStorage, and bUnit testing patterns. Use when creating or changing Razor components, UI services, styles, the web host, or bUnit tests.
---

# Blazor UI — module UI projects and web host

Docs: `docs/Architektur C4.md` §4.1 (components), §4.3 (MAUI rules), §5 (Play/Debug sequence), §6 (decisions). Placement comes from the `architecture` skill, game behaviour from `game-rules`, texts from `localization`, graphics from `svg-assets`, E2E from `e2e-playwright`.

## Placement rules (non-negotiable, Architektur §4.3)

1. Components live in the UI project of their module: `HeroPath.Modules.Game.UI` (StartPage, PlayPage, HeroBadge, HeroFigure, BlockPalette, ProgramEditor, ControlBar), `HeroPath.Modules.Levels.UI` (board view, LevelPicker, LevelEditor). Cross-module UI (MainLayout, NotFound, theme, SVG graphics, LanguageSwitcher) lives in `HeroPath.Shared.UI`. `Hosts/HeroPath.Web` contains only `Program.cs`, `wwwroot/index.html` + `css/app.css` (loading/error UI), `App.razor` (router with module assemblies in `AdditionalAssemblies`) and **web implementations** of `Shared` contracts.
2. Components never touch `localStorage`, `window`, files or relative `HttpClient` URLs. They use `IAppStorage` and `IFileDownload` (export, M5 S5); `InputFile` (Blazor) is the only way to read an imported file.
3. Every drag & drop action has a **click alternative** (click on a palette block appends it; buttons to remove/move).
4. Responsive layout: CSS Grid/Flexbox, relative units, container queries. No fixed pixel widths. Click/tap targets ≥ 44 px. Narrow screens (M7 S2): `@media (max-width: 60rem)` in `PlayPage`, `LevelEditor` and `ShortcutHelp` switches to one column (board on top, page scrolls, no inner scroll areas); wide rules stay untouched, so add new narrow rules inside such a query. Respect `env(safe-area-inset-*)` (MAUI uses `viewport-fit=cover`) and give hover styles a non-hover equivalent (`theme.css` has `touch-action: manipulation` and `button:active` under `(hover: none)`). Landscape (M7 S2b, touch only): `@media (min-width: 40rem) and (max-width: 81.99rem) and (min-device-aspect-ratio: 1/1) and (pointer: coarse)` after the 60rem rules (it overrides them): board left and `position: sticky`, one right column scrolling with the page. `pointer: coarse` keeps a desktop window of 640 to 1311 px (mouse) on the desktop layout; the orientation comes from the device screen (`min-device-aspect-ratio`, deprecated but supported by Chromium and Android WebView), not the viewport, so a soft keyboard that shrinks the viewport of a portrait tablet (`adjustResize`) cannot flip the layout (`SoftKeyboard_OnAPortraitTablet_...` emulates it with `Emulation.setDeviceMetricsOverride`: viewport 768x500, screen 768x1024). The same query appears in `PlayPage`, `StartPage` (up to 59.99rem), `ShortcutHelp`, `LevelEditor`, `MainLayout` and `theme.css`; the `(max-width: 60rem) and (pointer: coarse)` rules (names, editor columns) belong to the portrait side. In `PlayPage` the column uses `display: contents` on `.side-tools`/`.controls` and `order` so the program follows status and message, tempo and the actions row come after it (visual order only). **Known deviation, decided in the M7 phase-6 review:** Tab follows the DOM, so tempo (and `next-level`/`play-edit`) come before the program, which is visually above them in landscape. Options weighed: (A) keep the landscape order and document the deviation (chosen, no risk for desktop and portrait), (B) landscape visual order = DOM order (no `order`): desktop and portrait unchanged, but the program moves about 100 px down and is no longer fully visible at 1024x600 (the S2b criterion), (C) DOM order = landscape order (program before tempo, `ControlBar` split into controls and a tempo component, `display: contents` plus `order` on desktop and portrait to keep their visuals): restructures the desktop and portrait layout for a keyboard path touch users rarely use, (D) positive `tabindex`: rejected. The deviation is pinned by `TouchLayoutDetailsTests.PlayPage_TabOrder_...` (portrait and tablet: Tab order equals visual order; landscape: the documented difference, the test fails when someone removes it so this note gets updated). The level heading `level-name` stays in the DOM but is visually hidden in this layout (the picker names the level), so the hero badge gets the whole head row. Up to 31rem height (phones) boards that are not wide put head, hero badge and item counter in a column right of the board (the board takes the whole free height, cells 29.6 px at 844x390 and 33.6 px at 915x412, before 21.8 and 24.0) and `--hp-header-height` shrinks to 3.25rem. The hero name wraps (`overflow-wrap: anywhere`) instead of ending in an ellipsis on coarse pointers up to 60rem and in landscape; with a mouse it stays an ellipsis after 10rem. `ShortcutHelp` is `display: none` under `(hover: none) and (pointer: coarse)` (touch-only: no keyboard shortcuts to learn; `IKeyboardShortcuts` is a no-op in the MAUI host); a `side-actions` row that held only the help is hidden with `:has()`.
5. Static assets from an RCL: `_content/<AssemblyName>/...` (e.g. `_content/HeroPath.Shared.UI/css/theme.css`).
6. Interactive elements and state carriers get a `data-testid` (`palette-right`, `control-play`, `status` with `data-state`) for E2E tests. Shell ids: `app-title` (the single `<h1>` in `MainLayout`, which `FocusOnNavigate Selector="h1"` relies on, so pages must not add another h1), `language-de` / `language-en` (`aria-pressed` marks the active one), `sound-toggle` (`aria-pressed`, icons `sound-icon-on|off`).
7. No CDN links. Fonts, icons and graphics are local.
8. The MAUI host `Hosts/HeroPath.Maui` (M7) follows the same rules as the web host: no own pages, `Routes.razor` mirrors `App.razor` and in addition initialises the stored language, sound setting and custom levels inside the BlazorWebView scope (it has its own service scope, so the web host's startup on the root provider would fill other scoped instances; the three steps run through `StartupSteps`, so a failing step is skipped and the app starts with the defaults of that step, never blank, and the exception is neither logged nor shown; an empty text-free placeholder shows meanwhile), platform services behind the `Shared` contracts (storage in files, the html `lang` through `MauiDocumentLanguage`, export through the share sheet, sound through an own copy of `sound.js` that `HostReferenceTests` keeps identical to the web file, keyboard shortcuts silent on touch). It is not in `HeroPath.slnx`; build it with `dotnet build src/Hosts/HeroPath.Maui -f net10.0-android`. Android insets: targetSdk 36 enforces edge-to-edge and .NET 10 `ContentPage.SafeAreaEdges` defaults to `None`, so `MainPage.xaml` sets `SafeAreaEdges="Container"` (system bars and display cutout become padding around the `BlazorWebView`; the WebView's `env(safe-area-inset-*)` stays 0, the CSS fallbacks are for other hosts). `wwwroot/index.html` needs `autostart="false"` on `blazor.webview.js`. Debug builds use Fast Deployment: deploy with `dotnet build src/Hosts/HeroPath.Maui -f net10.0-android -c Debug -t:Run`, a plain `adb install` of the APK crashes with «No assemblies found».

## Component structure

```
Components/ProgramEditor.razor        markup only
Components/ProgramEditor.razor.cs     partial class: parameters, handlers, state
Components/ProgramEditor.razor.css    CSS isolation
```

- No game logic in markup or code-behind: call the module's `Domain` (`LevelValidator`) or `Application` services (`GameSession`, `ExecutionRunner`).
- Small components. Parameters are `[Parameter] public required T X { get; set; }` or have defaults; child → parent via `EventCallback<T>`.
- Inject with `[Inject] private T X { get; set; } = default!;` in code-behind (or `@inject` in markup, consistently per project; prefer code-behind).
- Lists with `@key="command.Id"` (stable ids from Core, important for drag & drop and highlighting).
- Event handlers return `Task`, not `async void`.

## State and services

The services are pure C# in the module's `Application` folder (no Blazor types), registered by `Add<X>Module()`.

| Service | Lifetime | Role |
|---|---|---|
| `GameSession` (Game) | scoped (= one per tab in WASM) | current grid, hero (avatar + name, **memory only**), program, current `ExecutionStep`, status |
| `ExecutionRunner` (Game) | scoped | Play loop / Debug step / Reset, owns the `Interpreter` and the `CancellationTokenSource` |
| `LevelRepository` (Levels) | scoped | embedded standard levels + custom levels (loaded at startup through `ICustomLevelStore` over `IAppStorage`, see `game-rules`) |
| `SoundSettings` (Shared) / `ISoundPlayer` (Shared contract, host `BrowserSoundPlayer`) / `RunSounds` (Game) | scoped | sound on/off (stored under `StorageKeys.Sound`, default off, loaded in `Program.cs` through `ApplyStoredSoundAsync` beside the culture); `SoundToggle` (Shared.UI, in `MainLayout` next to `LanguageSwitcher`) switches it; `RunSounds` plays the step sound, started explicitly by `PlayPage.OnInitialized` (`Sounds.Start()`, idempotent; see `game-rules`) |
| `IAppStorage` (Shared contract) | scoped, host implementation | `GetAsync`/`SetAsync`/`RemoveAsync` for strings (JSON); writes return `ValueTask<bool>` (`false` = not stored) |

- `GameSession` raises `event Action? Changed`. Components get the subscription from the base classes below.
- `ExecutionRunner.PlayAsync`: `while` running → `Step()` → `session.UpdateRun(status, step)` → `await Task.Delay(session.Tempo.Duration, timeProvider, ct)`, in `try/finally` (an exception ends the run `Paused`, never `Running`). `Reset` cancels the token and discards the interpreter, `Stop` cancels and leaves the run `Paused`. Catch `OperationCanceledException` only in the runner.
- Disable controls by state: Play/Debug disabled while running, the editor is read-only during a run, Reset always enabled.
- The hero name never goes into `IAppStorage`.

## Component lifecycle (rules for ALL components)

Base classes remove the subscription boilerplate: `LocalizedComponentBase` (`Shared.UI/Components`, subscribes `LanguageService.Changed`, `Dispose(bool)`, idempotent) and `SessionComponentBase : LocalizedComponentBase` (`Game.UI/Components`, adds `GameSession.Changed`, protected `Session`). `GraphicBase`, `MainLayout`, `LanguageSwitcher`, `GameBoard` use the first, `PlayPage`, `ControlBar`, `ProgramEditor`, `BlockPalette` the second. A razor file repeats the base with `@inherits` (the code-behind names the same base). A language switch calls the virtual `OnLanguageChanged()` before the re-render, for state that depends on the language (`LevelEditor` regenerates an untouched default name there, see `LevelEditorState.RenameDefault`). `MainLayout` is a layout by convention: it declares `[Parameter] Body` itself.

| Hook | Use for | Never |
|---|---|---|
| `OnInitialized` | one-time work: load state into services (`PlayPage`: `Session.Load`, **before** `base.OnInitialized()`), subscribe to service events (in the base classes) | async loading, re-reading parameters |
| `OnParametersSet` | derive render values from parameters, only where parameters exist (`GameBoard`: styles and cell kinds, rebuilt when the `Grid` instance changes) | subscribing, loading services |
| `OnAfterRender` | JS interop that needs the DOM | loading or changing state (it triggers another render) |
| service event | `InvokeAsync(StateHasChanged)` (`HandleChanged` in the base) | calling `StateHasChanged` directly: events can arrive outside the render context |
| own UI handler (`@onclick`) | change the service, nothing else: Blazor re-renders after the handler | manual `StateHasChanged` |
| `Dispose` | unsubscribe; `PlayPage` additionally calls `Runner.Stop()` | leaving a loop running |

State is durable because it lives in the scoped services, not in components: `GameSession.Load` of an equal grid is a no-op, so a component that is created again (return to the page, re-render) finds program and run as they were. Leaving `PlayPage` pauses a running Play (`Runner.Stop()`: status `Paused`, program, position and interpreter kept), so the page shows a consistent state on return and the child continues with Play or Debug. Reset would have thrown away progress the child did not ask to lose.

## Web host (`Hosts/HeroPath.Web/Program.cs`)

```csharp
builder.Services
    .AddSharedUI()                                    // localization, layout services
    .AddLevelsModule()
    .AddGameModule();
// platform implementations of the Shared contracts, all in Hosts/HeroPath.Web/Services; registered after AddSharedUI() so the host wins
builder.Services.AddScoped<IAppStorage, LocalStorageAppStorage>();
builder.Services.AddScoped<IDocumentLanguage, BrowserDocumentLanguage>();
builder.Services.AddScoped<IFileDownload, BrowserFileDownload>();
builder.Services.AddScoped<ISoundPlayer, BrowserSoundPlayer>();
builder.Services.AddScoped<IKeyboardShortcuts, BrowserKeyboardShortcuts>();
var host = builder.Build();
await host.Services.ApplyStoredCultureAsync();        // see localization skill
await host.Services.ApplyStoredSoundAsync();          // stored sound on/off (default off)
await host.Services.LoadCustomLevelsAsync();          // custom levels known before the first render
await host.RunAsync();
```

`LocalStorageAppStorage` uses `IJSRuntime.InvokeAsync<string?>("localStorage.getItem", key)` etc. No custom JS file needed. Wrap calls in try/catch for `JSException` (storage may be blocked or full), return `null` / `false` and degrade gracefully: the game must still be playable without storage.

## Fluent UI Blazor

- No Fluent UI component is used so far (decision D4 of M4: the start page has own cards, the LevelPicker is a native `<select>`; the package is in `Directory.Packages.props` but not referenced or registered). Fluent UI is only a candidate for a slider or dialogs later. Board, palette and program blocks are **custom** components with playful styling.
- Override the look with CSS custom properties / isolated CSS. Don't fight Fluent's internals with `!important` chains.
- Fluent UI's web components and CSS ship with the NuGet package (local `_content`), so no CDN is needed. Verify that after publishing.

## Feature references

- `references/play-page.md`: drag & drop (ProgramEditor), board and animation, start page and routes, level switching and progress, play page components and `GameSession` API.
- `references/level-editor.md`: `GameBoard` edit mode, `EditorPage`/`LevelEditor` and their parts, `ConfirmDialog`, the NavigationLock pattern, fragment navigation, export and import, the scrolling editor columns.

## Accessibility (for kids, but it applies to all)

- Real `<button>` elements for all actions (keyboard-accessible by default), visible focus.
- A `<button>` may contain only phrasing content (no `<div>`, no `GameBoard`). For a clickable card with block content use a `<div>` card with a real button whose `::after` is stretched over the card (StartPage level cards). Further buttons on such a card (the custom level cards get Â«EditÂ») need `position: relative; z-index: 1`, or the stretched `::after` takes their taps. On touch phones held upright (`max-device-aspect-ratio: 99/100`, `pointer: coarse`, under 60rem) the Â«Los!Â» button of the start page is `position: fixed` at the bottom and shows the name of the selected level after the label (CSS `::after` with `attr(data-level)`); do not switch it by input focus, the layout would shift under the finger when a tap blurs the field.
- Start and goal distinguishable by **pattern and shape**, not just colour.
- Localized `aria-label`/`<title>` on blocks and SVGs.

## bUnit tests (in `tests/HeroPath.Modules.<X>.Tests` next to the xUnit tests)

```csharp
public class ControlBarTests : BunitContext
{
    public ControlBarTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddLocalization();
        Services.AddSingleton<IAppStorage, InMemoryAppStorage>();
    }

    [Fact]
    public void Play_IsDisabled_WhileRunning() { /* Render<ControlBar>(p => p.Add(...)); */ }
}
```

- bUnit 2.x API: `BunitContext`, `Render<T>()`, `Find`, `FindAll`, `WaitForAssertion`.
- Shared fakes live in `tests/HeroPath.Testing` (a plain class library without tests): `InMemoryAppStorage`, `ThrowingAppStorage`, `FakeFileDownload`, `FakeSoundPlayer` (a test that renders `PlayPage` registers `ISoundPlayer` with it), `FakeDocumentLanguage` (`AddSharedUI()` registers a silent `NullDocumentLanguage` with `TryAdd`, so tests need nothing; `Services.AddFakeDocumentLanguage()` only in a test that asserts the language values, after `AddSharedUI()`), `FakeKeyboardShortcuts` (every test that renders `PlayPage` registers `IKeyboardShortcuts` with it; `PressAsync(key, shift)` delivers a key like the platform), `CultureScope`, `CultureBunitContext`. Don't copy them into a test project; the three test projects have `HeroPath.Testing` as a global using.
- bUnit classes that assert localized text derive from `CultureBunitContext` (explicit culture, default `de-CH`, restored on dispose) and carry `[Collection("Culture")]`. `DisposeComponentsAsync()` simulates leaving a page.
- Full user flows across components are E2E tests (`e2e-playwright` skill), not bUnit.
- Priority per Architektur §8: `ProgramEditor` (add, remove, nest), `ControlBar`, `GameBoard` rendering, language switching.
- Test via the click alternative where possible. Drag handlers are covered with bUnit `DragStart/Drop/DragEnd` (`ProgramDragTests`) and real drag & drop by the dedicated E2E `DragDropTests`.
- For the runner, use `FakeTimeProvider`. No real delays in tests.


## Keyboard shortcuts (M6 S6)

- `IKeyboardShortcuts` (Shared contract, host `BrowserKeyboardShortcuts` plus `wwwroot/js/keyboard.js`): `SubscribeAsync(handled, onKey, ct)` takes the table of handled keys (`ShortcutKeys.Handled`, a list of `KeyChord(Key, Shift)` from `HeroPath.Shared`) and returns an `IAsyncDisposable`; a new subscription replaces the old one, a missing platform gives a silent subscription, and a cancellation that ends the call (even while the JS `start` is in flight) stops the listener and frees the `DotNetObjectReference` before it propagates, so no orphan listener keeps calling `preventDefault`. `BrowserKeyboardShortcuts` has no unit test (no host test project exists and nothing may reference a host); `KeyboardTests` covers the filter in the browser. Only `PlayPage` subscribes (in `OnAfterRenderAsync` on the first render, when a hero is chosen and a level is loaded) and releases it in `Dispose`, so the start page and the editor have no shortcuts. A key that arrives after the page is disposed is ignored. `main.play-page` carries `data-shortcuts="active"` once the subscription exists (E2E waits for it before pressing keys, the JS import is asynchronous).
- The filter runs synchronously in JS, because only there can `preventDefault` be decided per key: it ignores `event.repeat`, `isComposing`, Ctrl, Alt and Meta, keys outside the handled set, a target or the active element that is `input`, `textarea`, `select`, `[contenteditable]`, `[role=dialog]` or `dialog`, and Space while a `button`, `a[href]` or `summary` is focused (that key belongs to the control). Handled keys get `preventDefault`, never `stopPropagation`. `keyboard.js` has no own list of keys: `start(callback, keys, shifts)` receives `ShortcutKeys.Handled` as two parallel arrays (plain values, so trimming cannot remove anything) and filters on it, the same table `ShortcutKeys.Resolve` reads. `KeyboardTests.HandledKeys_ArePreventedAndOthersAreNot` dispatches every chord of the table and some unhandled ones and checks `defaultPrevented`.
- `PlayPage.HandleKeyAsync` dispatches through `InvokeAsync` (the call comes from JS), maps the action to the same members as the buttons and awaits `Runner.PlayAsync`; an exception goes to `DispatchExceptionAsync`, so it is not lost silently. The page re-renders through `Session.Changed`.
- `ShortcutHelp` (`Game.UI/Components`, `data-testid="shortcut-help"`, `shortcut-help-toggle` on the `summary`, `shortcut-help-body` on the table box): a `<details>` in the `side-actions` row (beside «Nächstes Level») below `MessageBox`. Its open state is bound (`Open`/`OpenChanged`, `PlayPage` keeps `_helpOpen`): the `summary` click is `preventDefault`ed and toggles the state in C#, so the page can close the list without JS. Closed it is one 44 px button; open, the body is a compact two-column list (`ul.shortcut-list`, `repeat(auto-fit, minmax(12.5rem, 1fr))`, key chips above or beside the action) that floats over the lower part of the board area to the left of the side panel (`position: absolute` against `.side-panel`, `right: calc(100% + 1.5rem)`, `bottom: 0`, `max-height: 100%`, scrolls inside itself), so the castle, level name, hero badge and item counter at the top (the goal is mostly top right), palette, controls, status, message and program stay free and the page never scrolls. Width: `--hp-help-width` of `.play-page`, 30rem; a narrow board (`data-narrow`, width less than 0.8 of the height, e.g. a 3x20 custom level) leaves little room left of the panel, so there it is `min(30rem, (100vw - panel width) / 2 - 2rem)` (`--hp-panel-w` is set per layout) and stays inside the window. The list can still cover the start cell and the lower rows (the hero at the start); it never covers the goal or the hero at the goal in the standard levels (E2E). Below 64rem width it spans the side panel at the top instead. It closes when a run starts (Play or Debug, button or key: `PlayPage` closes it on `GameSession.Changed` while the status is `Running` or `Paused`) and stays closed for the run: the summary has `aria-disabled` and does not open it (`Disabled` parameter) until Reset, success or failure. Escape closes an open list first and keeps the selection; Escape again clears the selection (`PlayPage.RunAsync`, `ClearSelection when _helpOpen`). Keys are `<kbd>`, rows pair keys and action; the open state is shown by the dashed border, not by colour alone.
