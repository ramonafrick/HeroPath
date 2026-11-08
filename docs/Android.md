# HeldenWeg für Android

Anleitung zu M7 (`Hosts/HeroPath.Maui`). Planung: `plan.md`, Anforderungen: `requirements.md` (FR7, FR8, NFR5, NFR6).

Stand: Die Workflows `.github/workflows/android.yml` (signierte APK, Release) und `.github/workflows/android-build.yml` (nur Bauen auf Pull Requests) sind geschrieben, auf YAML-Syntax geparst und auf Sicherheitsregeln geprüft (`WorkflowSafetyTests`), aber **beide sind noch nie in GitHub Actions gelaufen**. Der erste Probelauf (Abschnitt 4) zeigt, ob Workload, Android-SDK und Signierung auf dem Runner so funktionieren wie hier beschrieben. Zum Merge nach `main` und zum Zukunftstag: Abschnitt 8.

## 1. Was ist das?

HeldenWeg als Android-App: dieselben Module wie die Web-App (`Shared`, `Levels`, `Game`), aber in einer `BlazorWebView` statt im Browser. Nur Android, kein iOS, kein Play Store. Die App wird als signierte APK-Datei an ein GitHub Release gehängt und von Hand installiert.

- App-Name: HeldenWeg, Paket-ID: `io.github.ramonafrick.heropath` (nach der Installation nicht mehr änderbar).
- Mindestens Android 7.0 (API 24).
- Eigene Daten (Sprache, Ton, eigene Levels) liegen in Dateien im App-Speicher. Der Heldenname wird nie gespeichert.

## 2. Installation auf dem Gerät

1. Auf dem Gerät die Seite «Releases» des GitHub-Repositories öffnen und aus dem Release mit dem Tag `android-v…` die Datei `HeroPath-<Version>.apk` herunterladen. Die Prüfsumme (SHA-256) steht in den Release-Notizen und lässt sich mit dem Download vergleichen.
2. Die Datei öffnen. Android fragt, ob der Browser (oder die Dateien-App) Apps installieren darf: **«Aus dieser Quelle zulassen»** bestätigen (Einstellungen > Apps > Spezieller App-Zugriff > Unbekannte Apps installieren). Nach der Installation kann die Erlaubnis wieder entzogen werden.
3. Play Protect kann warnen, weil die App nicht aus dem Play Store stammt. «Trotzdem installieren» wählen.
4. **Update:** eine neuere APK über die installierte App installieren. Das klappt nur, wenn die APK mit demselben Keystore signiert ist (Abschnitt 3) und die Versionsnummer höher ist. Der Workflow nimmt dafür die Nummer des Workflow-Laufs (`github.run_number`) als `ApplicationVersion`. Daten bleiben beim Update erhalten.
5. Wer eine Test-APK (Pre-release) installiert hat, kann sie genauso durch eine spätere ersetzen. Eine APK mit anderem Keystore muss man erst deinstallieren, dabei gehen die eigenen Levels verloren.

## 3. Keystore und Secrets (einmalig)

Android installiert nur signierte Apps. Die Signatur ist die Identität der App: **ohne denselben Keystore gibt es keine Updates mehr über die installierte App.** Pro App ein eigener Keystore (Beschluss in `plan.md`, D9).

### Keystore erzeugen

Auf dem eigenen Rechner, **nicht** im Repository-Ordner (JDK nötig; die neueste Version verwenden):

```powershell
keytool -genkeypair -v -keystore heropath.keystore -alias heropath -keyalg RSA -keysize 2048 -validity 10000
```

`-validity 10000` sind rund 27 Jahre (Android verlangt mindestens 25). Beim Passwort-Abfragen ein starkes Passwort wählen. Den Key-Passwort-Prompt mit Enter bestätigen (= gleiches Passwort): Der Standard-Keystore-Typ geht davon aus, dass Key- und Keystore-Passwort gleich sind, deshalb gibt es im Workflow nur **ein** Passwort-Secret.

**Backup:** Keystore-Datei, Alias und Passwort getrennt vom Repository sichern, am besten an zwei Orten (Passwort-Manager und verschlüsselter USB-Stick). Geht einer davon verloren, lässt sich die App nie mehr aktualisieren. Den Keystore niemals committen (`*.keystore` steht in `.gitignore`).

### Als Secrets eintragen: Environment `android-signing`

Die drei Secrets gehören **nicht** als Repository-Secrets ins Repository, sondern als **Environment-Secrets** eines Environments namens `android-signing`. Nur ein Job, der dieses Environment verwendet und dessen Branch oder Tag das Environment erlaubt, kommt an die Secrets. Ohne Environment könnte jeder Workflow-Lauf von jedem Branch (oder jedem Tag auf einem beliebigen Commit) die Signierschlüssel lesen.

Keystore als Base64-Text ausgeben (PowerShell) und in die Zwischenablage legen:

```powershell
[Convert]::ToBase64String([IO.File]::ReadAllBytes("heropath.keystore")) | Set-Clipboard
```

Einrichtung auf GitHub (einmalig, nur Repository-Admins können das):

1. Repository > Settings > Environments > **New environment**, Name genau `android-signing`.
2. **Deployment branches and tags** auf **Selected branches and tags** stellen. Mit **Add deployment branch or tag rule** zwei Regeln anlegen (Branch und Tag werden einzeln konfiguriert): Ref type **Branch** mit Muster `main`, und Ref type **Tag** mit Muster `android-v*`. Damit laufen Builds mit Secrets nur von `main` (Run workflow) und von Tags `android-v…`.
3. Optional: **Required reviewers** eintragen (zum Beispiel sich selbst). Jeder Lauf, der die Secrets braucht, wartet dann auf eine Freigabe in der Actions-Oberfläche.
4. Unter **Environment secrets** > Add secret drei Secrets anlegen, genau diese Namen:

   | Secret | Inhalt |
   |---|---|
   | `ANDROID_KEYSTORE_BASE64` | der Base64-Text aus der Zwischenablage |
   | `ANDROID_KEY_ALIAS` | der Alias (im Beispiel `heropath`) |
   | `ANDROID_KEYSTORE_PASSWORD` | das Passwort (gilt für Keystore und Key) |

5. **Tags schützen:** Settings > Rules > Rulesets > New ruleset > **New tag ruleset**. Enforcement `Active`, Ziel: Tags mit dem Muster `android-v*`. Die Regeln **Restrict creations** (und sinnvollerweise **Restrict updates** und **Restrict deletions**) aktivieren, Bypass-Liste nur die Maintainer (zum Beispiel die Rolle Repository admin). Dann können nur diese Personen `android-v*`-Tags anlegen.
6. **Repository-Secrets mit denselben Namen löschen** (Settings > Secrets and variables > Actions > Repository secrets), falls es sie gibt oder früher gab. Ein Environment, das im Workflow steht, aber nicht existiert, legt GitHub beim ersten Lauf **automatisch ohne Schutzregeln und ohne Secrets** an (GitHub Docs, «Manage environments»: «Running a workflow that references an environment that does not exist will create an environment with the referenced name … the newly created environment will not have any protection rules or secrets configured», <https://docs.github.com/en/actions/how-tos/deploy/configure-and-manage-deployments/manage-environments>, am 2026-11-08 gelesen). Wer das Environment vergisst, hat also ein ungeschütztes Environment, und gleichnamige Repository-Secrets wären weiterhin lesbar. Reihenfolge deshalb: erst die Schritte 1 bis 5, dann den ersten Lauf.

Der Workflow bricht sofort mit einer klaren Meldung ab, wenn eines der drei Secrets fehlt. Er schreibt nie einen Wert ins Log. Der Keystore wird nur nach `$RUNNER_TEMP` entschlüsselt (nie in den Arbeitsordner) und am Ende des Laufs gelöscht.

Folge der Regeln: Ein Lauf von einem anderen Branch als `main` bekommt keinen Zugriff auf das Environment, der Build-Job wird dann abgelehnt, bevor ein Schritt läuft. Das ist gewollt. Dass GitHub die Branch- und Tag-Regeln genau so anwendet, steht in der Dokumentation, wurde aber an diesem Repository noch nicht ausprobiert.

## 4. Workflow starten, Release erstellen

Der Workflow `Android` (`.github/workflows/android.yml`) hat drei Jobs:

1. `guard` (ohne Secrets): liest Tag und Version (strenge Muster) und prüft bei einem **endgültigen** Release-Tag, dass der Commit auf `main` liegt und dort ein grünes `CI` hat (wie in `package.yml`). Schlägt das fehl, wird der Build-Job nie gestartet, die Secrets bleiben unberührt.
2. `build` (`windows-latest`, braucht `guard`, läuft im Environment `android-signing`): baut die signierte APK (`dotnet publish -f net10.0-android -c Release`), prüft sie mit `apksigner verify`, gibt die SHA-256 aus, prüft mit `aapt2`, dass `android.permission.INTERNET` fehlt, und legt die APK als Workflow-Artefakt `HeroPath-apk` ab.
3. `release` (nur bei einem Tag): legt das GitHub Release an. Ein bestehendes **veröffentlichtes** Release wird nie überschrieben. Ersetzt werden dürfen nur ein Entwurf (Draft) und, bei einem Pre-release-Tag, ein bestehendes Pre-release.

| Auslöser | Ergebnis |
|---|---|
| Actions > Android > Run workflow (gewählter Branch oder Tag) | nur Artefakt (Version `0.0.0-dev`), kein Release. Ob dabei Secrets verfügbar sind, entscheiden die Regeln des Environments (Abschnitt 3): von `main` ja, von anderen Branches nein |
| Tag `android-vX.Y.Z-suffix` pushen, z. B. `android-v0.1.0-test1` | Artefakt und GitHub **Pre-release** vom getaggten Commit, auch von einem Branch. Zum Testen vor dem Merge, kein `main`-Zwang |
| Tag `android-vX.Y.Z` (ohne Suffix) pushen | Artefakt und endgültiges Release. Der Commit muss auf `main` liegen und dort ein grünes `CI` haben |

Beides erst nach Rücksprache (sichtbar für andere):

```powershell
git tag android-v0.1.0-test1
git push origin android-v0.1.0-test1
```

Der Tag ohne `android-v`-Präfix wird zum `ApplicationDisplayVersion` (`0.1.0-test1`). Der Workflow `package.yml` (Tags `v*`, ZIP für die Web-App) bleibt davon getrennt.

**Wer einen Pre-release-Tag pushen darf, kommt an die Signierschlüssel.** Das Tag-Ruleset aus Abschnitt 3 (nur Maintainer) ist deshalb keine Kür.

Zusätzlich gibt es `.github/workflows/android-build.yml`: bei jedem Pull Request, der `src/Hosts/HeroPath.Maui/**`, `Directory.Packages.props`, `Directory.Build.props`, `global.json` oder den Workflow selbst ändert (und per Run workflow), wird der Host mit `dotnet build -f net10.0-android -c Release` gebaut (ohne Signierung, ohne Secrets, nur Leserechte) und mit `dotnet format --verify-no-changes` geprüft. Ändert ein Pull Request nur Shared- oder Modul-Code, läuft er nicht (so festgelegt; `ci.yml` baut den Host nicht). **Auch dieser Workflow ist noch nie gelaufen.**

## 5. Lokal im Emulator

Voraussetzungen: Workload (`dotnet workload install maui-android` oder über Visual Studio), Android-SDK und JDK. Umgebungsvariablen (Benutzervariablen, danach VS Code beziehungsweise das Terminal neu starten):

- `ANDROID_HOME` und `ANDROID_SDK_ROOT`: `C:\Users\ramon\AppData\Local\Android\Sdk`
- `JAVA_HOME`: `C:\Program Files\Android\openjdk\jdk-21.0.8`

Emulatoren auf diesem Rechner: `MAUI_Emulator_API_36` und `MAUI_Emulator_API_36_1`. Emulator starten (Android Device Manager oder `emulator -avd MAUI_Emulator_API_36`), dann:

```powershell
dotnet build src/Hosts/HeroPath.Maui -f net10.0-android -c Debug -t:Run
```

**Nicht** `adb install` mit der Debug-APK: Debug-Builds nutzen Fast Deployment (die Assemblies liegen nicht in der APK), die App stürzt mit «No assemblies found» ab. Das Projekt ist nicht in `HeroPath.slnx`; `dotnet build HeroPath.slnx` braucht keine Workload.

## 6. Geräte-Checkliste

Zum selbst Durchspielen, jeweils im Emulator und auf einem echten Gerät.

| # | Punkt | Was prüfen | Emulator (am 2026-11-08 vom Benutzer) | Echtes Gerät |
|---|---|---|---|---|
| 1 | Start | App startet, Startseite sichtbar, kein weisser Bildschirm | ok | nicht geprüft |
| 2 | Bausteine antippen | Baustein antippen hängt ihn ans Programm | ok | nicht geprüft |
| 3 | Ziehen | Baustein per Finger ins Programm ziehen (Drag & Drop) | ok | nicht geprüft |
| 4 | Sprache | DE/EN umschalten, Texte wechseln sofort | ok | nicht geprüft |
| 5 | Speicherung | eigenes Level und Sprache bleiben nach App-Neustart | ok | nicht geprüft |
| 6 | Ton | Ton einschalten, Erfolgs- und Fehlerton hörbar | ok | nicht geprüft |
| 7 | Export | eigenes Level exportieren (Teilen-Dialog) | nicht geprüft | nicht geprüft, am Handy testen |
| 8 | Import | Level-Datei importieren | nicht geprüft | nicht geprüft, am Handy testen |
| 9 | Zurück-Taste | Verhalten auf Startseite, Spielseite und Editor | ok | nicht geprüft |
| 10 | Drehung | Hoch- und Querformat, Zustand (Programm) bleibt | ok | nicht geprüft |
| 11 | Layout | nichts abgeschnitten, Ränder an Statusleiste und Kamera-Aussparung stimmen | ok | nicht geprüft |

Fazit: Im Emulator ist alles ausser Export und Import in Ordnung (Ziehen im Emulator ok). Export und Import sind noch ungetestet und gehören auf ein echtes Handy. **Ein echtes Gerät wurde noch nicht geprüft.**

## 7. Bekannte Einschränkungen

- **Workflows nicht gelaufen:** `android.yml` und `android-build.yml` wurden noch nicht in GitHub Actions ausgeführt. Unverifiziert sind ausserdem das Environment `android-signing` mit seinen Regeln (Abschnitt 3), der Release-Schritt (Entwurf-Prüfung mit `gh release list`, Entwürfe über den Tag zu finden) und: Workload-ID `maui-android` auf `windows-latest` (die Microsoft-Anleitung nennt sie für Linux; unter Windows steht dort `maui`), die Manifest-Version der Workload auf dem Runner gegenüber der lokalen (SDK 10.0.401, Android-Manifest 36.1.69), die JDK-Version von `InstallAndroidDependencies` (lokal läuft JDK 21) und der Pfad der signierten APK. Ein Fehler zeigt sich im ersten Probelauf.
- `ubuntu-latest` ist als Runner nicht ausprobiert.
- **Debug und Release unterscheiden sich:** Debug nutzt Fast Deployment und ist mit Debug-Keystore signiert, Release ist getrimmt und mit dem eigenen Keystore signiert. Release-spezifische Fehler (Trimmen, Satelliten-Assemblies der Sprachen) zeigen sich erst mit der echten APK; deshalb die Checkliste mit der Release-APK wiederholen.
- **INTERNET-Berechtigung (lokal geprüft am 2026-11-08):** Die App braucht kein Netz. Das eigene `Platforms/Android/AndroidManifest.xml` deklariert keine Berechtigung. Im zusammengeführten **Debug**-Manifest (`obj/Debug/net10.0-android/AndroidManifest.xml`) steht `android.permission.INTERNET` (das .NET-SDK fügt sie für Fast Deployment und Debugging ein). Im zusammengeführten **Release**-Manifest (`obj/Release/net10.0-android/android/AndroidManifest.xml`) und in der gebauten Release-APK steht sie **nicht**: `aapt2 dump permissions` (Build-Tools 36.0.0) listet dort nur `io.github.ramonafrick.heropath.DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION`. Gebaut wurde lokal mit `dotnet build src/Hosts/HeroPath.Maui -f net10.0-android -c Release -p:AndroidPackageFormats=apk` (mit dem Test-Schlüssel des SDK signiert, nicht mit dem eigenen Keystore). Deshalb gibt es keine Manifest-Änderung, und Debug bleibt unverändert. `android.yml` bricht den Lauf ab, falls `aapt2 dump permissions` auf der fertigen APK doch `android.permission.INTERNET` zeigt (auf dem Runner noch nie gelaufen). Von Hand: `aapt2 dump permissions HeroPath-<Version>.apk` aus `%LOCALAPPDATA%\Android\Sdk\build-tools\<Version>`.
- Kein iOS, kein Mac-Catalyst, kein Play Store (also keine automatischen Updates; Updates sind manuell, Abschnitt 2).
- Eine APK mit dem Debug-Keystore oder fremdem Keystore lässt sich nicht über die Release-App installieren.
- Quellen: Microsoft Learn «Publish an Android app using the command line» (Signierung, `env:`-Präfix für Passwörter, `keytool`), «Install .NET MAUI» (Workload), «Dependencies» von .NET für Android (`InstallAndroidDependencies`).
- Weitere Quelle: GitHub Docs «Manage environments» (Environment-Secrets, Deployment branches and tags, automatisches Anlegen eines fehlenden Environments), <https://docs.github.com/en/actions/how-tos/deploy/configure-and-manage-deployments/manage-environments>.

## 8. Merge-Checkliste vor dem Zukunftstag / Merge nach main

Oberstes Ziel: Die Web-App, die am Zukunftstag läuft, darf sich durch M7 nicht ändern. Der Branch `feature/m7-maui` ändert gemeinsame UI-Dateien (Layout für Touch und Querformat). Darum gilt: **Erst nach dem Zukunftstag nach `main` mergen, ausser alles unten ist geprüft.**

1. **Web-Host und Web-Workflows unverändert:** `git diff main --stat -- src/Hosts/HeroPath.Web` muss leer sein, ebenso `git diff main --stat -- .github/workflows/ci.yml .github/workflows/pages.yml .github/workflows/package.yml`.
2. **Geänderte gemeinsame UI-Dateien ansehen.** Aktuelle Liste mit `git diff main --stat -- src/Shared src/Modules`. Stand 2026-11-08 sind es sechs Dateien, alle CSS (kein C#, kein Razor-Markup):
   - `src/Modules/Game/HeroPath.Modules.Game.UI/Components/ShortcutHelp.razor.css`
   - `src/Modules/Game/HeroPath.Modules.Game.UI/Pages/PlayPage.razor.css`
   - `src/Modules/Game/HeroPath.Modules.Game.UI/Pages/StartPage.razor.css`
   - `src/Modules/Levels/HeroPath.Modules.Levels.UI/Components/LevelEditor.razor.css`
   - `src/Shared/HeroPath.Shared.UI/Layout/MainLayout.razor.css`
   - `src/Shared/HeroPath.Shared.UI/wwwroot/css/theme.css`

   Die neuen Regeln stehen in `@media`-Abfragen für schmale Fenster und Touch-Geräte (`max-width: 60rem`, `pointer: coarse`); ein Desktop mit Maus soll das alte Layout behalten (`DesktopPointerTests`). Ob das stimmt, zeigt der Bildvergleich in Punkt 5.
3. **Bauen, testen, formatieren:** `dotnet build HeroPath.slnx`, `dotnet test --solution HeroPath.slnx`, `dotnet format HeroPath.slnx --verify-no-changes`, dazu `dotnet format src/Hosts/HeroPath.Maui/HeroPath.Maui.csproj --verify-no-changes`.
4. **E2E:** `HEROPATH_E2E=1 dotnet test --project tests/HeroPath.E2E` auf dem Branch, alles grün.
5. **Desktop-Screenshots gegen `main` vergleichen** (1366x768 = `laptop`, 1920x1080 = `desktop`): E2E auf `main` und auf dem Branch laufen lassen und die Ordner `artifacts/screenshots` vergleichen, nur die Namen mit `.laptop.` oder `.desktop.` (die Bilder `m7-…` gibt es nur auf dem Branch). Beispiel in PowerShell, mit einem zweiten Arbeitsordner für `main`:

   ```powershell
   git worktree add ..\HeroPath-main main
   $env:HEROPATH_E2E = '1'
   Push-Location ..\HeroPath-main; dotnet test --project tests/HeroPath.E2E; Pop-Location
   dotnet test --project tests/HeroPath.E2E
   $a = '..\HeroPath-main\artifacts\screenshots'; $b = 'artifacts\screenshots'
   Get-ChildItem $a -Filter *.png | Where-Object { $_.Name -match '\.(laptop|desktop)\.' } | ForEach-Object {
     $other = Join-Path $b $_.Name
     if (-not (Test-Path $other)) { "FEHLT auf dem Branch: $($_.Name)" }
     elseif ((Get-FileHash $_.FullName).Hash -ne (Get-FileHash $other).Hash) { "ANDERS: $($_.Name)" }
   }
   git worktree remove ..\HeroPath-main --force
   ```

   Pixelgleiche Bilder sind nicht garantiert (Schriftglättung, Konfetti, Animationen). Bei jeder Zeile `ANDERS` beide Bilder ansehen und entscheiden. Das Skript ist **nicht ausprobiert**.
6. **Veröffentlichte Seite prüfen:** veröffentlichen, mit `deploy/finish-site.ps1` fertigstellen und `PublishedSiteTests` gegen die lokal ausgelieferte Seite laufen lassen (Befehle im Skill `release`).
7. **PWA im Browser des Zukunftstag-Laptops ausprobieren:** installieren, offline neu laden, ein Level lösen, Sprache wechseln.
8. **Reihenfolge:** Nur wenn 1 bis 7 vollständig gelaufen und in Ordnung sind, darf vor dem Zukunftstag gemergt werden. Sonst: Merge **nach** dem Zukunftstag.

## 9. Offene Punkte

- Export und Import auf einem **echten Handy** prüfen (Teilen-Dialog, Dateiauswahl). Im Emulator ungeprüft.
- Ein **echtes Tablet** und ein echtes Handy durch die Geräte-Checkliste (Abschnitt 6) führen.
- Der **erste Lauf von `android.yml`** (am besten als Pre-release-Tag wie `android-v0.1.0-test1` vom Branch) und von `android-build.yml`: Workload-ID, Android-SDK, Signierung, INTERNET-Prüfung, Release-Schritt.
- **Environment `android-signing`** einrichten (Abschnitt 3: Environment, Branch- und Tag-Regeln, Secrets als Environment-Secrets, Tag-Ruleset, gleichnamige Repository-Secrets löschen).
- Tab-Reihenfolge im Querformat: bekannte, dokumentierte Abweichung (Skill `blazor-ui`, Regel 4).
- Die Merge-Checkliste (Abschnitt 8) ist noch nicht durchlaufen.
