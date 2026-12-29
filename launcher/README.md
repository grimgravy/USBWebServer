# New USBWebServer launcher (C#)

This is a new launcher, built from scratch in C# (Windows Forms, .NET Framework 4.8,
with no external dependencies), to replace the original `usbwebserver.exe` —
the one whose source code we do not have, because it came from a third party and only the
components (Apache, PHP, MySQL, phpMyAdmin) were updated.

It plays the same role as the original:

- Reads the ports from `settings/usbwebserver.ini`.
- Generates `apache2/conf/httpd.conf`, `php/php.ini` and `mysql/my.ini` from the
  templates in the `settings/` folder, replacing `{path}`, `{port}` and `{rootdir}` with
  the current folder path. That is why it stays portable: it works from a USB flash drive and
  from any folder.
- Starts and stops Apache (`apache2/bin/httpd_usbwv8.exe`) and MySQL
  (`mysql/bin/mysqld_usbwv8.exe`) hidden, showing the status of each one.
- Has buttons to open `localhost` and phpMyAdmin in the browser.
- Has the original program's two start options, on the **Configurações**
  (Settings) page: **Abrir navegador ao iniciar** (open the browser when
  Apache starts) and **Ocultar USBWebserver ao iniciar** (start hidden in
  the system tray). They are saved in the `local` and `hide` keys of the
  `[algemeen]` section of `settings/usbwebserver.ini`, just like the
  original.
- Minimizing sends the window to the system tray (background),
  with the servers continuing to run.
- When the window is closed (X button), it stops both servers before exiting.

MySQL / phpMyAdmin login: user **root**, password **usbw**.

## Look in the style of the original

The window was redesigned to look like the original USBWebserver one,
without changing how it works:

- Navy blue frame and header, with the name **USBWebserver** in
  white at the top and the computer case icon next to it.
- White central area. On the **Geral** (General) page, navy blue buttons
  stacked on the left — **Root dir** (opens the `root` folder in
  Explorer), **Localhost** and **PHPMyAdmin** —, an image of a server
  with a globe next to the buttons
  (`servidor.png`, embedded in the executable),
  server status/ports and **Iniciar tudo** (Start all) /
  **Parar tudo** (Stop all) buttons at the bottom.
- Blue sidebar on the right, as in the original: **Geral**,
  **Apache** and **Mysql** (with a green **✓** badge when running),
  **Configurações** (Settings) and **Sobre** (About). Clicking switches the central page:
  - **Apache** / **Mysql**: status, port and Start/Stop for each one,
    with the Apache feather / MySQL dolphin image in the top-right corner.
  - **Configurações**: changes the Apache port, the MySQL port and the
    root folder, and has the **Abrir navegador ao iniciar** (open the
    browser when Apache starts, at `http://localhost:<Apache port>`) and
    **Ocultar USBWebserver ao iniciar** (the window starts hidden in the
    system tray; the servers do not start by themselves) checkboxes,
    saving to `settings/usbwebserver.ini` (keys `local` and `hide` in the
    `[algemeen]` section). Ports and root take effect on the next server
    startup (with a server running, close and reopen the launcher); the
    two checkboxes apply right away, with hiding naturally taking effect
    the next time the program is opened.
  - **Sobre**: slogan *"Your portable web server, ready in
    seconds"*, component versions, login and credit to the original
    project.
- Footer with `www.UsbWebserver.net` and a **Registro de mensagens** (Message log)
  button, which opens/closes the log (it also opens by itself when an error occurs).
- Computer case icon (blue PC tower with a lit green
  power button) — it becomes the icon of the executable and of the window.
  The icon files (`usbwebserver.ico` and the preview
  `usbwebserver-icon.png`) are included in this folder, so the project
  builds with the custom icon right away, with nothing to generate first.

## Minimizing to the tray (background)

- When you **minimize** the window (**–** button), it disappears from the taskbar
  and stays only in the system tray, near the clock, with the computer case
  icon. Apache and MySQL **keep running** normally.
  The first time, a small balloon appears warning about this.
- To reopen it, **double-click** the tray icon, or right-click
  and choose **Abrir** (Open).
- In the right-click menu you can also **Iniciar tudo**, **Parar
  tudo** and **Reiniciar tudo** (Restart all) without opening the window, as well as the
  **Apache** and **MySQL** submenus, each with **Iniciar**, **Parar** and
  **Reiniciar** for that server only. Restarting stops the server
  (waiting for it to stop completely) and starts it again; if it is already
  stopped, Restart simply starts it. The **Apache** and
  **Mysql** pages in the window also gained a **Reiniciar** button. Hovering the
  mouse over the icon shows whether Apache and MySQL are running
  or stopped.
- Note the difference: **minimizing** only hides the window in the tray.
  The **X** button (or **Sair** in the tray menu), on the other hand, **really closes the
  program**, stopping both servers before exiting,
  as it always did.
- With **Ocultar USBWebserver ao iniciar** checked on the **Configurações**
  page, the program already opens hidden in the tray, with no window on
  screen. Double-click the tray icon to show the window. Hiding only
  affects the window: Apache and MySQL still start only when you click
  **Iniciar** / **Iniciar tudo** (in the window or in the tray menu), and
  with **Abrir navegador ao iniciar** checked, the browser opens at
  `http://localhost:<Apache port>` as soon as Apache comes up.

> Note about the ports: the launcher respects whatever is in
> `settings/usbwebserver.ini`. In the repository today, that file has
> Apache on **8080** and MySQL on **3307**, even though the project README mentions
> 80 and 3306. If you want 80/3306, edit the ini before opening the launcher
> (keeping in mind that port 80 may ask for administrator permission and may
> be taken by another program).

## Files

| File | What it is |
| --- | --- |
| `USBWebServer.csproj` | Project to open in Visual Studio |
| `Program.cs` | Entry point (prevents opening twice) |
| `MainForm.cs` | The window, the buttons and the message log |
| `LauncherConfig.cs` | Reads the ini and generates the configuration files |
| `Language.cs` | Interface language from the `lang/*.ini` files |
| `ServerProcess.cs` | Starts/stops Apache and MySQL safely |
| `UpdateChecker.cs` | Checks the latest GitHub Release for a newer version |
| `StampVersion.ps1` | Stamps the program version at build time |
| `App.config` | Declares .NET Framework 4.8 |
| `compilar.bat` | Builds without Visual Studio |
| `usbwebserver.ico` | Computer case icon used by the executable and the window |
| `usbwebserver-icon.png` | Preview of the icon |
| `gerar-icone.py` | Regenerates the computer case icon (`.ico` + `.png` preview), if you ever want to redraw it |
| `servidor.png` | Server image shown next to the buttons on the **Geral** page (embedded in the executable) |
| `apache.png` | Feather image shown on the **Apache** page (embedded in the executable) |
| `mysql.png` | Dolphin image shown on the **Mysql** page (embedded in the executable) |

## Icon

The computer case icon is already included in this folder
(`usbwebserver.ico`, with `usbwebserver-icon.png` as a preview), so just
build normally using either option below and the executable comes out with
the custom icon.

The `gerar-icone.py` script is only needed if you want to regenerate the
icon from scratch (requires Python with the Pillow library):

```
pip install Pillow
python gerar-icone.py
```

## How to build — option 1: Visual Studio

1. Open the `USBWebServer.csproj` file in Visual Studio (2019 or newer).
2. At the top, switch the configuration from **Debug** to **Release**.
3. Menu **Build → Build Solution** (or `Ctrl+Shift+B`).
4. The executable is generated as `USBWebServer.exe` in the **root of the
   USBWebServer folder** (one level above this `launcher` folder), ready to use.

## How to build — option 2: without Visual Studio

1. Double-click `compilar.bat`.
2. It uses the `csc.exe` that already comes with .NET Framework 4.8 on Windows and generates
   `USBWebServer.exe` in the **root of the USBWebServer folder** (one level above
   this `launcher` folder), ready to use.

## Where the executable goes

Both build options generate `USBWebServer.exe` directly in the **root of the
USBWebServer folder**, next to the `apache2`, `mysql`, `php`, `phpmyadmin`,
`root` and `settings` folders — no copying needed.

If you still have an old executable there that you want to keep, rename it
before building, for example to `usbwebserver-original.exe`. That way, if
something goes wrong, you can just go back.

## How to test

1. Build it with either option above; `USBWebServer.exe` appears in the root
   of the USBWebServer folder.
2. Open it. The window opens on the **Geral** page, in the style of the original,
   showing the ports read from the ini and both servers as stopped
   (in the sidebar, Apache and Mysql get the green ✓ badge when running).
3. Click **Iniciar tudo**. Apache and MySQL should become "Rodando" (Running) in
   a few seconds. Their messages appear in the window log.
4. Click **Abrir localhost** (Open localhost): it should open the page from the `root` folder.
5. Click **PHPMyAdmin** and log in with `root` / `usbw`. Also test
   **Root dir** (opens the `root` folder), the **Apache**/**Mysql** pages
   in the sidebar and the **Configurações** page (change a port,
   check **Abrir navegador ao iniciar** / **Ocultar USBWebserver ao
   iniciar**, save and check `settings/usbwebserver.ini` — `local=1` /
   `hide=1` in the `[algemeen]` section; with the browser option on,
   stopping and starting Apache again should open the browser, and with
   the hide option on, reopening the program should start it hidden in
   the tray).
6. Minimize the window: it should disappear to the system tray (near
   the clock) and the site should keep responding. Double-click the
   tray icon to reopen it.
7. Click **Parar tudo** (or close the window with the X) and check that
   both go back to "Parado" (Stopped) and the site stops responding.

If something fails:

- **"A porta já está em uso"** ("The port is already in use"): another program is using the port from the ini
  (an Apache/MySQL already open, for example). Close it or change the port in
  `settings/usbwebserver.ini`.
- **Server stops right after starting**: check the log in the window.
  Apache errors are also in `apache2/logs/error.log` and MySQL ones
  in the `.err` files inside `mysql/data`.
- **Missing DLL error**: install the latest Microsoft Visual C++ Redistributable
  (x64).

Detail: the first time it generates each configuration file, the launcher
keeps a copy of the previous file with `.bak` in the name (for example
`httpd.conf.bak`), in case some manual edit gets lost.

## Languages

The interface language comes from the `lang/*.ini` files next to the
executable, the same files the original USBWebserver used. Pick a
language on the **Settings** page: it applies right away and is saved
in the `lang` key of `settings/usbwebserver.ini`. Portuguese is the
default. Keys missing from a language file fall back to English.
To add a language, copy `lang/English.ini`, rename it and translate
the values; it shows up in the selector automatically.

## Update check and program version

On startup the launcher silently checks the latest GitHub Release
of `grimgravy/USBWebServer`. When that release is newer than the
running version, it offers to open the download page (the release
zip). With the window hidden in the tray, a clickable balloon
appears instead, and the full prompt shows when the window is
reopened. Offline, or with no release published yet, nothing is
shown. The **About** page also has a **Check for updates** link
that always reports the result.

The running version is shown in the window title and on the
**About** page. It is stamped at build time by
`StampVersion.ps1`, the same way in Visual Studio, in
`compilar.bat` and in GitHub Actions:

1. The release tag version, when GitHub Actions builds a tag
   (tag `v8.6.6` stamps `8.6.6`; the tag must be only the
   version, with no name in it).
2. The newest version tag in the local Git clone
   (`git describe`), so compiling after `git pull` already
   carries the current version and does not warn about being
   outdated.
3. The fallback version in `USBWebServer.csproj`
   (`USBWebServerFallbackVersion`, currently `8.6.5`) when
   building without Git/tags, for example from a downloaded ZIP.
   It is also the floor for the Git version. Bump it when a new
   release is published.

## What is left for a future version

- Starting the servers automatically when opened (the `slocal` option in the ini).
