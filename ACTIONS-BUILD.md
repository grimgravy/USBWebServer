# Build USBWebServer on GitHub (GitHub Actions)

GitHub lends a Windows computer, compiles the C# launcher
(`launcher/USBWebServer.csproj`, .NET Framework 4.8, Release) there,
packages the complete ready-to-use `USBWebServer` folder
(Apache, PHP, MySQL, phpMyAdmin, `root`, `settings`, `lang` and the
built `USBWebServer.exe`) into one zip, and gives it back to download.
Nothing is compiled on your PC.

## What is in this zip

- `.github/workflows/build-usbwebserver.yml` — the workflow.
- `ACTIONS-BUILD.md` — this file. It sits in the repository root and
  is also inside the package zip, which is harmless.

## Option 1: build and download (artifact)

1. Publish these two files to the repository root
   (`grimgravy/USBWebServer`), keeping the `.github/workflows/`
   folder structure.
2. On GitHub, open the repository > **Actions** tab >
   **Build USBWebServer** > **Run workflow**.
3. Leave the **tag** field empty and press **Run workflow**.
4. When the run is green, open it and download the
   **USBWebServer-package** artifact at the bottom of the run page.
   Inside it is `USBWebServer-<date>-<commit>.zip` plus a
   `.sha256.txt` checksum file.
5. Extract the `USBWebServer` folder anywhere (including a USB flash
   drive) and run `USBWebServer.exe`.

The artifact is kept for **14 days**, then GitHub deletes it.
Downloading an artifact requires being logged in to GitHub
(a free account is enough), even in a public repository.

## Option 2: publish a Release

Either:

- Run the workflow manually and fill in the **tag** field, for
  example `v1.0.0`; or
- Push a version tag such as `v1.0.0` to the repository.

The tag must be exactly a version — `v1.0.0`, with no name and no
spaces — because it is stamped into the launcher as its version,
and the launcher compares it against the latest Release on startup
to offer updates. A tag in any other shape fails the run in
seconds, before compiling.

The build then also creates a GitHub **Release** with that tag and
attaches `USBWebServer-<tag>.zip` (plus its checksum), so anyone can
download the ready-made package from the repository's **Releases**
page — no GitHub login needed for release downloads.
Running it again with the same tag replaces the release assets
instead of failing.

Normal pushes to `master` never start this build.

## What the workflow does, step by step

1. Checks out the repository on a Windows runner.
2. Builds `launcher/USBWebServer.csproj` in Release with MSBuild,
   stamping the tag version into the launcher (a plain artifact
   build stamps the newest Git tag, like a local build) and
   verifying the executable version matches the tag.
   The project output path puts `USBWebServer.exe` (and its
   `.exe.config`) in the repository root, next to `apache2`,
   `mysql`, `php`, `phpmyadmin`, `root` and `settings`.
3. Verifies the executable exists and is not empty.
4. Copies the whole repository into a staging `USBWebServer` folder
   outside the checkout, excluding only `.git`, `.github`, `.vs`,
   `launcher/bin`, `launcher/obj` and `*.pdb` debug symbols.
   Everything needed to run is kept, including the `launcher/`
   source code.
5. Verifies the package is complete: `USBWebServer.exe`,
   `apache2/bin/httpd_usbwv8.exe`, `mysql/bin/mysqld_usbwv8.exe`,
   `php/php.exe`, `phpmyadmin/index.php`,
   `settings/usbwebserver.ini`, `root/` and `lang/`.
   If anything is missing, the run fails and says what.
6. Zips the folder, computes its SHA256, and uploads it as the
   **USBWebServer-package** artifact.
7. Only when a tag was given: a second job (the only one with write
   permission) downloads that artifact and creates/updates the
   GitHub Release with the zip attached.

## Honest limits

- **It is not proven until a run finishes green and the downloaded
  package is tested on Windows** (open the launcher, start Apache
  and MySQL, open localhost and phpMyAdmin). The workflow was
  written and checked locally; only a real run proves it.
- The package is large (Apache + MySQL + PHP + phpMyAdmin), so the
  checkout, zip and upload/download can be slow, and artifact
  storage limits on the account can make a run fail. If that
  happens, send the log (or a photo of the red step) before
  changing anything.
- This builds the repository **as published on GitHub**. Local
  changes that were never pushed are not included.
- The launcher still needs .NET Framework 4.8 on the user's Windows,
  and Apache/MySQL/PHP need the Microsoft Visual C++
  Redistributable — same as building locally.
- If you do not want to keep this, delete
  `.github/workflows/build-usbwebserver.yml` and this file;
  nothing else changes. Existing releases stay until deleted
  manually.

## Suggested README section (optional)

Paste this near the top of the root `README.md` so visitors know
where to download the ready-made package:

```markdown
## Download the ready-made package

No need to compile anything: open the
[**Releases**](https://github.com/grimgravy/USBWebServer/releases)
page, download the latest `USBWebServer-*.zip`, extract the
`USBWebServer` folder anywhere (including a USB flash drive) and
run `USBWebServer.exe`. MySQL / phpMyAdmin login: user **root**,
password **usbw**.
```
