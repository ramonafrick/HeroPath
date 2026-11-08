# HeldenWeg für Android

Anleitung zu M7 (`Hosts/HeroPath.Maui`). Planung: `plan.md`, Anforderungen: `requirements.md` (FR7, FR8, NFR5, NFR6).

Stand: Der Workflow `.github/workflows/android.yml` ist geschrieben und auf YAML-Syntax und Sicherheitsregeln geprüft (`WorkflowSafetyTests`), aber **noch nie in GitHub Actions gelaufen**. Der erste Probelauf (Abschnitt 4) zeigt, ob Workload, Android-SDK und Signierung auf dem Runner so funktionieren wie hier beschrieben.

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

### Als Secrets eintragen

Keystore als Base64-Text ausgeben (PowerShell) und in die Zwischenablage legen:

```powershell
[Convert]::ToBase64String([IO.File]::ReadAllBytes("heropath.keystore")) | Set-Clipboard
```

Auf GitHub: Repository > Settings > Secrets and variables > Actions > New repository secret. Drei Secrets, genau diese Namen:

| Secret | Inhalt |
|---|---|
| `ANDROID_KEYSTORE_BASE64` | der Base64-Text aus der Zwischenablage |
| `ANDROID_KEY_ALIAS` | der Alias (im Beispiel `heropath`) |
| `ANDROID_KEYSTORE_PASSWORD` | das Passwort (gilt für Keystore und Key) |

Der Workflow bricht sofort mit einer klaren Meldung ab, wenn eines fehlt. Er schreibt nie einen Wert ins Log. Der Keystore wird nur nach `$RUNNER_TEMP` entschlüsselt (nie in den Arbeitsordner) und am Ende des Laufs gelöscht.

## 4. Workflow starten, Release erstellen

Der Workflow `Android` (`.github/workflows/android.yml`) baut mit `windows-latest` die signierte APK (`dotnet publish -f net10.0-android -c Release`), prüft sie mit `apksigner verify`, gibt die SHA-256 aus und legt sie als Workflow-Artefakt `HeroPath-apk` ab.

| Auslöser | Ergebnis |
|---|---|
| Actions > Android > Run workflow, ohne Eingabe | nur Artefakt (Version `0.0.0-dev`) |
| Run workflow mit `prerelease_tag`, z. B. `android-v0.1.0-test1` | Artefakt und GitHub **Pre-release** vom gewählten Branch (zum Testen vor dem Merge). Der Tag braucht ein Suffix; ein bestehendes normales Release wird nie überschrieben |
| Tag `android-vX.Y.Z` pushen | Artefakt und Release. Der Commit muss auf `main` liegen und dort ein grünes `CI` haben (wie in `package.yml`) |

Ein Release erst nach Rücksprache erstellen (sichtbar für andere):

```powershell
git tag android-v0.1.0
git push origin android-v0.1.0
```

Der Tag ohne `android-v`-Präfix wird zum `ApplicationDisplayVersion` (`0.1.0`). Der Workflow `package.yml` (Tags `v*`, ZIP für die Web-App) bleibt davon getrennt.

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

- **Workflow nicht gelaufen:** `android.yml` wurde noch nicht in GitHub Actions ausgeführt. Unverifiziert sind: Workload-ID `maui-android` auf `windows-latest` (die Microsoft-Anleitung nennt sie für Linux; unter Windows steht dort `maui`), die Manifest-Version der Workload auf dem Runner gegenüber der lokalen (SDK 10.0.401, Android-Manifest 36.1.69), die JDK-Version von `InstallAndroidDependencies` (lokal läuft JDK 21) und der Pfad der signierten APK. Ein Fehler zeigt sich im ersten Probelauf.
- `ubuntu-latest` ist als Runner nicht ausprobiert.
- **Debug und Release unterscheiden sich:** Debug nutzt Fast Deployment und ist mit Debug-Keystore signiert, Release ist getrimmt und mit dem eigenen Keystore signiert. Release-spezifische Fehler (Trimmen, Satelliten-Assemblies der Sprachen) zeigen sich erst mit der echten APK; deshalb die Checkliste mit der Release-APK wiederholen.
- **INTERNET-Berechtigung:** Im Debug-Manifest (zusammengeführt, `obj/Debug/…/AndroidManifest.xml`) steht `android.permission.INTERNET`. Ob sie auch in der Release-APK steckt, ist **unverifiziert**. Die App braucht kein Netz; sie sollte in Release nicht erscheinen. Prüfen: `aapt dump permissions HeroPath-<Version>.apk` aus den SDK-Build-Tools.
- Kein iOS, kein Mac-Catalyst, kein Play Store (also keine automatischen Updates; Updates sind manuell, Abschnitt 2).
- Eine APK mit dem Debug-Keystore oder fremdem Keystore lässt sich nicht über die Release-App installieren.
- Quellen: Microsoft Learn «Publish an Android app using the command line» (Signierung, `env:`-Präfix für Passwörter, `keytool`), «Install .NET MAUI» (Workload), «Dependencies» von .NET für Android (`InstallAndroidDependencies`).
