# Requirements: M7 – MAUI-Host (Android), responsives Layout, Touch-Bedienung, APK auf GitHub

**Date**: 2026-11-07 · Vorgänger: `requirements-M6.md` (umgesetzt), `requirements-M5.md`, `requirements-M4.md`, `requirements-M3.md`, `requirements-M2.md`, `requirements-M1.md`

**Branch**: `feature/m7-maui`, abgeleitet von `main`. `main` bleibt unverändert lauffähig (Zukunftstag). Erst nach ausdrücklicher Freigabe wird gemerged.

## Problem

HeroPath läuft heute nur im Browser. Kinder und Mentoren sollen die App auch als Android-App auf Tablet oder Handy verwenden können, die sich von GitHub herunterladen und installieren lässt. Dafür fehlen ein MAUI-Blazor-Hybrid-Host (`Hosts/HeroPath.Maui`, in `docs/Architektur C4.md` §4.3 vorgesehen, nicht angelegt), ein Layout für kleine Bildschirme im Hochformat (`docs/Architektur C4.md` §4.3: «Ein Hochformat-Layout für MAUI gibt es noch nicht (M7)»), eine Touch-Bedienung der Bausteine und ein Build der APK in GitHub Actions.

## Users & Context

- Kinder von 11 bis 13 Jahren und Mentoren, auf Android-Tablet oder -Handy, per Touch, Hoch- und Querformat.
- Installation der APK ausserhalb des Play Stores (Sideloading von GitHub-Release).
- Der Web-Host bleibt unverändert verfügbar (GitHub Pages, ZIP für Büro-Laptops).

## Functional Requirements

- FR1: Neues Projekt `src/Hosts/HeroPath.Maui` (Sdk `Microsoft.NET.Sdk.Razor`, `UseMaui`, Blazor Hybrid). Es enthält nur Startcode, Registrierung (`AddSharedUI().AddLevelsModule().AddGameModule()`), `Routes`/`App.razor`, `index.html` und die MAUI-Implementierungen der Plattformdienste. Seiten und Layout bleiben in den `.UI`-Projekten und werden per `ProjectReference` wiederverwendet (wie bei MiniMate, aber ohne eigene Pages im Host).
- FR2: Plattformdienste im MAUI-Host: `IAppStorage` über MAUI `Preferences` (Schreiben meldet Erfolg per `bool`), `IDocumentLanguage` ohne Wirkung, `IKeyboardShortcuts` ohne Wirkung (Touch), `ISoundPlayer` mit Web-Audio-JS im WebView (wie Web), `IFileDownload` über MAUI Share/Datei-Speichern. Was im WebView nicht funktioniert, wird gemessen und dokumentiert, nicht erzwungen.
- FR3: Level-Import (`InputFile`) wird auf Android geprüft. Funktioniert er nicht, wird das dokumentiert (bekannte Einschränkung) und die Oberfläche zeigt eine verständliche Meldung statt eines Fehlers.
- FR4: Statische Dateien der `.UI`-Projekte (`_content/<Projekt>/...`) sind im MAUI-Host verfügbar (CSS, Grafiken, JS-Module). Gemeinsame Styles und Skripte, die heute nur im Web-Host liegen (`wwwroot/css/app.css`, `wwwroot/js/*`), werden in die `.UI`-Projekte verschoben, wenn der MAUI-Host sie braucht (Vorschlag und Optionen im Plan).
- FR5: Responsives Layout: Start-, Spiel- und Editorseite sind auf Hochformat ab 360 px Breite und im Querformat benutzbar, ohne horizontales Scrollen und ohne abgeschnittene Bedienelemente. Tippflächen mindestens 44 px (§4.3 Regel 4, Ausnahme Editor-Felder dokumentiert).
- FR6: Touch-Bedienung: Zuerst wird auf einem Android-Gerät gemessen, ob HTML5 Drag & Drop im WebView funktioniert (Architektur C4 Nr. 20, `Projekt_Kontext.md` Risiko Z.153). Nur wenn nicht, folgt ein Pointer-Event-Drag in einem kleinen JS-Modul der `Game.UI` (mit Entscheidungsvermerk). Tippen zum Hinzufügen bleibt in jedem Fall.
- FR7: Neuer Workflow `.github/workflows/android.yml` (manuell per `workflow_dispatch` und bei Tag), der die Android-Workload installiert, den Host als signierte APK baut und sie an ein GitHub Release hängt. Signierung mit eigenem Keystore aus GitHub-Secrets (base64-Keystore, Alias, Passwörter). Aktionen sind wie in den bestehenden Workflows auf Commit-SHA gepinnt, Berechtigungen minimal.
- FR8: Anleitung (deutsch, `docs/`) für Keystore-Erzeugung, Secrets, Release und Installation der APK auf dem Gerät.

## Non-Functional Requirements

- NFR1: Dependency-Regeln und Architekturtests bleiben grün. Reine Projekte bleiben ohne Blazor/MAUI. Der MAUI-Host darf nur Hosts-Code enthalten (`ArchitectureTests` werden ggf. um `Hosts/HeroPath.Maui` erweitert, nicht gelockert).
- NFR2: Der Name des Helden wird in der MAUI-App weder gespeichert noch geloggt (auch nicht in Debug-Logs).
- NFR3: Keine CDNs, keine Drittgrafiken, keine Web-Fonts von Dritten im MAUI-Host (MiniMate lädt Google Fonts; das wird hier nicht übernommen). Die App läuft offline.
- NFR4: Texte nur über resx, DE (Schweizer Schreibweise, kein «ß») und EN.
- NFR5: `main`-Pipeline (`ci.yml`) bleibt Web-only und wird durch M7 nicht langsamer. `dotnet build HeroPath.slnx` auf einem Rechner ohne MAUI-Workload darf nicht fehlschlagen (Entscheid im Plan, z. B. MAUI-Projekt nicht in der `slnx` oder bedingt).
- NFR6: Keystore und Passwörter kommen nie ins Repository oder in Logs.

## Technical Constraints

- Owning projects: `Hosts/HeroPath.Maui` (neu), Anpassungen in `Shared.UI` und `Game.UI` (Layout/CSS, ggf. Touch-JS), `Levels.UI` (Editor-Layout). Kein neues Modul. `Levels`/`Game` (rein) bleiben unverändert, ausser eine Regel erzwingt es.
- Zielplattform: Android (min. API 24, wie in MiniMate; im Plan prüfen). Windows-, iOS- und macCatalyst-Targets werden nicht gebaut.
- Persistenz nur über `IAppStorage`. Keine Komponente greift auf Plattform-APIs zu.
- Workload `android` ist lokal installiert (`dotnet workload list`: android 36.1.69). CI-Runner (`windows-latest` laut Beispiel-Workflow, `ubuntu-latest` unverifiziert) wird im Plan recherchiert.
- E2E (Playwright, Chromium): responsives Layout in Hochformat-Viewports (z. B. 390×844, 360×740, 768×1024) mit Screenshots (normal und Graustufen, DE und EN). Die MAUI-App selbst wird nicht mit Playwright getestet.
- Abnahme auf dem Gerät: Android (Emulator oder Gerät) durch die Auftraggeberin, mit Checkliste aus der Anleitung.

## Acceptance Criteria

- [ ] Branch `feature/m7-maui` existiert, `main` ist unverändert.
- [ ] `dotnet build`, `dotnet test --solution HeroPath.slnx` und `dotnet format --verify-no-changes` sind grün (Web-Teil unverändert lauffähig).
- [ ] `dotnet build src/Hosts/HeroPath.Maui -f net10.0-android` baut lokal.
- [ ] Der MAUI-Host verwendet Seiten und Layout der `.UI`-Projekte per `ProjectReference`, ohne eigene Kopien.
- [ ] Alle fünf Plattformdienste sind implementiert und per Test oder dokumentierter Messung abgedeckt.
- [ ] Hochformat-E2E-Tests (Playwright) für Start, Spiel und Editor laufen mit Screenshots, kein horizontaler Overflow, Tippflächen ≥ 44 px.
- [ ] Bausteine lassen sich per Tippen hinzufügen. Die Entscheidung über Touch-Drag ist mit Messung dokumentiert.
- [ ] `android.yml` baut eine signierte APK und hängt sie an ein Release. Ein Probelauf in GitHub Actions ist durchgeführt oder als nicht ausgeführt gekennzeichnet.
- [ ] Anleitung für Keystore, Secrets, Release und Installation liegt in `docs/`.
- [ ] Auf einem Android-Gerät: Level spielen und Programm ausführen (Auftraggeberin, Checkliste).

## Edge Cases & Failure Modes

- Datei-Import/-Export oder Sound funktionieren im Android-WebView nicht → klare Kindermeldung, kein Absturz, Eintrag unter bekannten Einschränkungen.
- Preferences voll oder nicht beschreibbar → `IAppStorage` meldet `false`, die UI zeigt die bestehende Fehlermeldung.
- Secret für Keystore fehlt in GitHub → der Workflow bricht mit klarer Meldung ab und baut keine unsignierte APK als Release.
- Bildschirm sehr schmal (360 px) oder Schrift gross gestellt → kein Inhalt abgeschnitten, vertikal scrollbar.
- Gerät dreht zwischen Hoch- und Querformat → Zustand von Programm und Held bleibt erhalten.
- Zurück-Taste von Android → bleibt in der App-Navigation, verliert keine ungespeicherten Level ohne Warnung (Verhalten im Plan prüfen).
- Fremde oder beschädigte Preferences-Werte → wie im Web als nicht vertrauenswürdig validiert.

## Out of Scope

- iOS und macCatalyst (kein Mac), Windows-MAUI-App.
- Play-Store-Veröffentlichung, AAB.
- Fluent UI Blazor einführen (Entscheid Nr. 24 bleibt Zielbild).
- MAUI-Build im bestehenden `ci.yml`.
- Neue Spiellogik, neue Blöcke, neue Levels.
- Änderungen an `main` (Zukunftstag), auch kein Cherry-Pick von M7-Code vor Freigabe.

## Open Questions

- Funktioniert HTML5 Drag & Drop im Android-WebView? Wird auf dem Gerät gemessen (FR6).
- Funktionieren `InputFile`, Web Audio und Share/Speichern im Android-WebView? Wird gemessen (FR2, FR3).
- Runner für den APK-Build: `windows-latest` (Beispiel-Workflow) oder `ubuntu-latest` (unverifiziert). Wird im Plan recherchiert.
- Package-ID der App (`com.<…>.heropath`) und App-Anzeigename, Icon (vorhandenes `icon-512.png` verwenden?). Vorschlag im Plan.
- Merge-Zeitpunkt in `main` nach dem Zukunftstag, durch die Auftraggeberin zu entscheiden.
