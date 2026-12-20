# Plan: M7 – MAUI-Host (Android), responsives Layout, Touch-Bedienung, APK auf GitHub

**Date**: 2026-11-07 · Grundlage: `docs/requirements.md` (freigegeben) · Vorgänger: `plan-M6.md` · Branch: `feature/m7-maui` (von `main`)

## Antwort auf die Frage «geht das wie bei MiniMate?»

Ja. Belege:

- MiniMate: `MiniMate.Maui.csproj` (Sdk `Microsoft.NET.Sdk.Razor`, `UseMaui`, `ProjectReference` auf alle Module), `MauiProgram.cs` (`AddMauiBlazorWebView()` plus `Add<X>Module()`), `MainPage.xaml` (`BlazorWebView HostPage="wwwroot/index.html"`, `RootComponent Selector="#app"`), `wwwroot/index.html` mit `_framework/blazor.webview.js`.
- HeroPath hat einen Unterschied zu MiniMate: Die Seiten (`StartPage`, `PlayPage`, `EditorPage` in `Game.UI/Pages`) und das Layout (`MainLayout`, `NotFound` in `Shared.UI`) liegen **schon in den RCLs**. Der Web-Host enthält nur `App.razor` (Router), `Program.cs`, `index.html` und `Services/`. Der MAUI-Host braucht deshalb nur dieselbe `Routes`/`App.razor`, keine eigenen Pages.
- Architekturvorgabe: `docs/Architektur C4.md` §4.3 (Regeln 1–6), Nr. 2a, Nr. 9.

## Modulübersicht (betroffene Projekte)

| Projekt | Änderung in M7 |
|---|---|
| `Hosts/HeroPath.Maui` (neu) | Startcode, `MauiProgram`, `MainPage.xaml`, `Routes.razor`, `wwwroot/index.html`, Plattformdienste, Android-Ressourcen. **Nicht** in `HeroPath.slnx` (D1) |
| `Shared.UI` | `theme.css` (Tippflächen, Safe-Area), `MainLayout.razor.css` (schmale Breite) |
| `Game.UI` | `PlayPage.razor.css`, `StartPage.razor.css`, `BlockPalette`/`ProgramBlock`/`ControlBar` CSS (Hochformat, ≥ 44 px), ggf. Touch-Drag-Modul (S5, bedingt) |
| `Levels.UI` | Editor-Layout (`EditorPage` ist in `Game.UI`, Editor-Komponenten in `Levels.UI`), Board-Grösse im Hochformat |
| `Shared`, `Levels`, `Game` (rein) | **keine Änderung** geplant |
| `tests/HeroPath.E2E` | `AppFixture` mit Touch/Mobile-Kontext, neue Hochformat-Tests, Screenshots |
| `.github/workflows/android.yml` (neu) | APK-Build und Release |
| `docs/` | Anleitung `docs/Android.md`, Nachführung `Architektur C4.md`, `Projekt_Kontext.md`, Probelauf-Checkliste |

## Offene Entscheide (Optionen, Empfehlung, Quellen)

**D1 – Wo hängt das MAUI-Projekt?**

| Option | Pro | Contra |
|---|---|---|
| A. Nicht in `HeroPath.slnx`, Build per Projektpfad **(Empfehlung)** | `dotnet build/test/format HeroPath.slnx` und `ci.yml` bleiben Web-only und schnell (NFR5), kein MAUI-Workload nötig | `dotnet format` deckt den MAUI-Host nicht ab, deshalb im Android-Workflow separat `dotnet format --include` |
| B. In `HeroPath.slnx` | Alles in einer Lösung | `ci.yml` (ubuntu) und Rechner ohne Workload scheitern an Restore. MS Learn warnt zusätzlich: `dotnet publish` auf einer Lösung publiziert jedes Projekt einzeln |
| C. Zweite Lösung `HeroPath.Android.slnx` | IDE-Komfort | Zusätzliche Datei, bringt wenig |

Quelle: MS Learn, «Publish an Android app using the command line» (Warnung zu Lösungen); `ci.yml` Z. 22–30 (Restore/Build auf `HeroPath.slnx`). `ArchitectureTests` verbieten `HeroPath.Maui` bereits als Referenz der reinen Projekte (`DependencyRuleTests.cs` Z. 29).

**D2 – Target Frameworks:** Nur `net10.0-android` **(Empfehlung, laut Requirements)**. Ein `net10.0-windows`-Target würde das lokale Debuggen ohne Gerät erleichtern (Workload `maui-windows` ist installiert), erhöht aber Umfang und das Risiko durch Application Control (CLAUDE.md, Known pitfalls). Kann später ergänzt werden.

**D3 – Mindest-Android-Version:** API 24 wie bei MiniMate (`MiniMate.Maui.csproj`: `SupportedOSPlatformVersion` 24.0). Der Build prüft, ob .NET 10 das erlaubt. Der Wert wird in S1 verifiziert, nicht angenommen.

**D4 – Geteilte JS/CSS-Dateien des Web-Hosts:** Der Web-Host hat `wwwroot/css/app.css` (nur Ladekreis und Fehlerleiste, 47 Zeilen) und `js/{blazor-start,file-download,keyboard,pwa,sound}.js`. Im MAUI-Host braucht es davon nur `sound.js`.

| Option | Pro | Contra |
|---|---|---|
| A. `sound.js` in den MAUI-Host kopieren, eigene kleine `MauiSoundPlayer`-Klasse **(Empfehlung)** | Web-Host bleibt byte-gleich (wichtig: CSP-Hash und `service-worker-assets.js` hängen daran, CLAUDE.md «Known pitfalls»). `main` wird nicht berührt | Etwa 50 Zeilen doppelt. Falls Sound im Android-WebView nicht geht (unverifiziert), entfällt die Kopie ganz |
| B. `sound.js` + `BrowserSoundPlayer` nach `Shared.UI/wwwroot/js` verschieben | Eine Quelle | Ändert den Web-Publish (Pfad, Service Worker, Tests). Nicht nötig für das Ziel |

**D5 – Speicher im MAUI-Host (`IAppStorage`):** Architektur Nr. 9 erlaubt «Preferences oder Dateisystem».

| Option | Pro | Contra |
|---|---|---|
| A. Dateien in `FileSystem.AppDataDirectory`, eine Datei pro Schlüssel **(Empfehlung)** | Eigene Levels können gross werden: bis `MaxCustomLevels` = 20 × `MaxJsonLength` = 64 K Zeichen (`LevelLimits.cs`, `LevelJson.cs`), also bis etwa 1,3 MB. Schreibfehler sind klar fangbar (`false`) | Eigener Code für sicheren Dateinamen (Schlüssel nie als Pfad verwenden), atomares Schreiben |
| B. `Preferences` | Wenig Code | SharedPreferences lädt alles in den Speicher. Grenzen für grosse Werte sind **unverifiziert**. MS Learn nennt Preferences für kleine Einstellungen |

Quelle: MS Learn «.NET MAUI Preferences» und «File system helpers» (in S3 gegenprüfen, hier nicht abgerufen = unverifiziert). Der Schlüssel wird nie direkt als Dateiname verwendet (Allowlist auf `StorageKeys`, Pfad-Traversal-Test).

**D6 – Start, Sprache, Scope:** Im Web läuft `ApplyStoredCultureAsync()`, `ApplyStoredSoundAsync()`, `LoadCustomLevelsAsync()` auf `host.Services` (`Program.cs`). `LanguageService` und `SoundSettings` sind **scoped** (`SharedUIExtensions.cs`). Im MAUI-Host gibt es keinen WebAssembly-Root-Scope. Empfehlung: in `MauiProgram` die Dienste in einem eigenen Scope initialisieren und die Kultur global (`CultureInfo.DefaultThreadCurrent*`) setzen, wie MiniMate in `App.xaml.cs`. Das wird in S3 mit einem Test auf dem Gerät belegt, nicht angenommen.

**D7 – Satellitenassemblies (resx) auf Android:** Der Web-Host braucht `loadAllSatelliteResources` (CLAUDE.md). Im Android-Build könnte der Linker Sprachen entfernen. Empfehlung: `SatelliteResourceLanguages` auf `de;en` prüfen und Spracheumschaltung auf dem Gerät in die Checkliste aufnehmen. **Unverifiziert**, wird in S3 gemessen.

**D8 – App-Name und Package-ID:** Die ID ist nach der Installation nicht mehr änderbar. Empfehlung: `ApplicationId` = `io.github.ramonafrick.heropath` (GitHub-Pages-Muster `ramonafrick.github.io`, `release/SKILL.md`), `ApplicationTitle` = «HeldenWeg». Icon aus der vorhandenen App-Icon-Zeichnung (`icon-512.png`, Commit `dd656c6`). **Du entscheidest die ID** (Gate unten).

**D9 – Release-Auslöser und Runner:**

| Option | Pro | Contra |
|---|---|---|
| A. Tag `android-v*` + `workflow_dispatch`, Runner `windows-latest` **(Empfehlung)** | Trennt sich vom bestehenden `v*`-Tag (`package.yml` baut ZIP). `windows-latest` ist der Runner im gefundenen Beispiel-Workflow (tsjdev-apps/github-actions-dotnet-maui) | Windows-Runner sind langsamer. `ubuntu-latest` ist **unverifiziert**, wird in S6 probiert |
| B. Tag `v*` wiederverwenden | Ein Tag für alles | Jeder Web-Release baut auch eine APK, Fehler im Android-Build blockieren das ZIP |

Keystore: **ein eigener Keystore pro App** (freigegeben 2026-11-07). Grund: GitHub-Secrets liegen pro Repository, ein gemeinsamer Key würde in jedem Repo als Secret stehen und ein Leck träfe alle Apps. Quelle: Android Developers, «App signing» (Key bleibt über die Lebensdauer gleich, Verlust = keine Updates, gleiche Zertifikate verbinden Apps in der Vertrauensfrage). Package-ID `io.github.ramonafrick.heropath` ist freigegeben.

Signierung: `dotnet publish src/Hosts/HeroPath.Maui -f net10.0-android -c Release -p:AndroidPackageFormats=apk -p:AndroidKeyStore=true -p:AndroidSigningKeyStore=… -p:AndroidSigningKeyAlias=… -p:AndroidSigningKeyPass=env:… -p:AndroidSigningStorePass=env:…`. `env:`-Präfix ist für APK unterstützt (MS Learn, «Publish an Android app using the command line»), Passwörter erscheinen so nicht im Log. Keystore wird aus Secret base64-decodiert in `$RUNNER_TEMP` (nicht ins Repo) und nach dem Lauf gelöscht. Bedingung wie im `package.yml`: Tag muss auf `main` liegen **(oder** für die Testphase `workflow_dispatch` auf dem Branch, Entscheid in S6, weil M7 erst nach dem Zukunftstag in `main` kommt).

**D10 – Zurück-Taste, Drehung:** `MainActivity` mit `ConfigurationChanges` (wie MiniMate), damit die Drehung den Zustand nicht zerstört. Verhalten der Zurück-Taste in `BlazorWebView` ist unverifiziert und kommt in die Gerät-Checkliste.

## Slices

| # | Name | Ziel | Hauptprojekte | Tests | Abhängig von |
|---|---|---|---|---|---|
| S1 | MAUI-Host-Gerüst | `Hosts/HeroPath.Maui` baut für `net10.0-android`, zeigt die Startseite im `BlazorWebView`. Spike: laufen `_content`-Dateien (theme.css) ohne `MauiAsset`-Workaround? (MiniMate braucht ihn für Clothing) | `Hosts/HeroPath.Maui` | Build; `ArchitectureTests` grün; neuer Architekturtest: Host referenziert die `.UI`-Projekte, die reinen Projekte referenzieren ihn nicht | – |
| S2 | Responsives Layout und Tippflächen | Start, Spiel, Editor benutzbar in Hochformat (360–768 px breit) und Querformat, Tippflächen ≥ 44 px | `Shared.UI`, `Game.UI`, `Levels.UI` (CSS) | E2E (Playwright, `HasTouch`, `IsMobile`) mit Layout-Assertions; Screenshots `m7-start-portrait-{de,en}`, `m7-play-portrait-…`, `m7-editor-portrait-…`, jeweils normal und grau | – (webtestbar, unabhängig von S1) |
| S3 | Plattformdienste und Start | Speicher (D5), Kultur/Sprache (D6/D7), Sound, Export (`IFileDownload`), Keyboard und Dokumentsprache als No-op, Level-Import prüfen | `Hosts/HeroPath.Maui/Services` | Datei-Speicher: xUnit über verlinkte Quelle in einem Testprojekt (Pfad-Traversal, voll/nicht schreibbar → `false`, Allowlist). Plattform-Aufrufe: Geräte-Checkliste. Siehe Hinweis unten | S1 |
| S4 | Touch-Messung | Messprotokoll (HTML5-Drag, `InputFile`, Audio, Share, Zurück-Taste, Drehung, Sprachwechsel) in `docs/` | `docs/Android.md` | Durchführung durch dich auf dem Gerät | S1, S2, S3 |
| S5 | Touch-Drag (bedingt) | Nur wenn S4 zeigt, dass HTML5-Drag auf Android nicht geht: Pointer-Event-Drag als kleines JS-Modul in `Game.UI`, Tippen bleibt | `Game.UI` | bUnit, E2E (Pointer-Events in Chromium) | S4 |
| S6 | Android-Workflow und Anleitung | `.github/workflows/android.yml`, Keystore-Anleitung, Installation | `.github/`, `docs/` | Probelauf in Actions (`workflow_dispatch`), SHA-Pins wie in `ci.yml`, `permissions` minimal | S1 |
| S7 | Dokumentation und Skills | `Architektur C4.md` §4.3/§6, `Projekt_Kontext.md` M7, README, `release`-/`architecture`-/`blazor-ui`-Skill | `docs/`, `.claude/` | `ClaudeWorkflowTests` | alle |

**Hinweis zu Tests des MAUI-Hosts:** Projekte für `net10.0-android` lassen sich nicht in einem normalen xUnit-Lauf auf dem Desktop ausführen. Plan: die reine Logik (Dateispeicher, Schlüssel-Allowlist) in eine Klasse ohne MAUI-Typen legen, die per `<Compile Include>` in ein Testprojekt `tests/HeroPath.Maui.Tests` (net10.0) gelinkt wird. `FileSystem.AppDataDirectory` wird als Pfad übergeben. Alles, was MAUI-Typen braucht, bleibt dünn und kommt in die Geräte-Checkliste. Das ist eine bewusste Ausnahme von «jede Logikänderung hat einen xUnit-Test» und wird im Doc vermerkt.

**Reihenfolge-Empfehlung:** S1 → S2 → S3 → S4 (Gerät) → S5 (nur bei Bedarf) → S6 → S7. S1 zuerst, weil es das grösste Risiko klärt (baut MAUI hier überhaupt, Application Control, SDK-Pfade). S2 ist danach unabhängig davon im Browser prüfbar.

## Befehle

```bash
dotnet build HeroPath.slnx
dotnet test --solution HeroPath.slnx
dotnet format HeroPath.slnx --verify-no-changes
dotnet build src/Hosts/HeroPath.Maui -f net10.0-android            # neu, nicht in der slnx
HEROPATH_E2E=1 dotnet test --project tests/HeroPath.E2E             # inkl. Hochformat-Tests
dotnet publish src/Hosts/HeroPath.Maui -f net10.0-android -c Release -p:AndroidPackageFormats=apk   # + Signierung, siehe D9
```

Lokale Umgebung (geprüft): .NET SDK 10.0.401, Workloads android 36.1.69, ios, maccatalyst, maui-windows (`dotnet workload list`). Android SDK unter `%LOCALAPPDATA%\Android\Sdk` (Ordner `platforms`, `build-tools`, `platform-tools`). `adb` ist nicht im PATH, `JAVA_HOME` ist nicht gesetzt. Ob ein Emulator-Image existiert, ist **unverifiziert**.

## Risiken

- MAUI-Build lokal blockiert (Application Control, fehlendes JDK) → S1 deckt das früh auf, dann Rückfrage.
- Drag im WebView geht nicht → Tippen als Fallback ist schon da, S5 bedingt.
- `loadAllSatelliteResources`-Verhalten auf Android unbekannt → S3 Messung.
- Keystore-Verlust → Anleitung verlangt Backup. Ohne ihn lassen sich Updates nicht über die alte App installieren.
- `main` bleibt unberührt: Alle Commits nur auf `feature/m7-maui`, kein Merge ohne Freigabe.
