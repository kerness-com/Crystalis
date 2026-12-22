<p align="center">
  <img src="crystalis_app/Assets/crystalis.png" width="80" alt="">
</p>

<h1 align="center">Crystalis</h1>
<p align="center">Track resource usage, close process trees, and uninstall apps on Windows.</p>
<p align="center">
  <a href="https://github.com/kerness-com/Crystalis/releases/latest/download/Crystalis.exe"><strong>Download for Windows x64</strong></a> ·
  <a href="https://github.com/kerness-com/Crystalis/releases/latest">Release notes</a> ·
  <a href="https://github.com/kerness-com/Crystalis/issues/new/choose">Report a bug</a>
</p>

## Get started

Download **Crystalis.exe** and open it. The standalone build includes the .NET runtime. If you already have the .NET 8 Desktop Runtime for x64, you can use the [smaller ZIP](https://github.com/kerness-com/Crystalis/releases/latest/download/Crystalis-Fast-win-x64.zip). Extract the entire folder before opening the executable.

Open Settings next to the theme menu to choose Russian, English, Spanish, German, French, Portuguese or Simplified Chinese. Adjust brightness, panel transparency and animation. Still Lake follows local time. Choose a preset from the top menu. To make a custom theme, click + under My background in Settings. Use a landscape image of 2560 × 1440 pixels for best results. Crystalis samples the photo and stores a resized copy at `%LOCALAPPDATA%\Crystalis\Background.png`. Remove photo clears that copy. Edit Base or Accent with the color square, hue strip or RGB inputs. Click Apply custom theme to save the colors or return to the saved photo after using a preset. Colors are adjusted for contrast.

Minimize to keep Crystalis in the notification area. Left-click its icon to restore the window. Right-click for themes, settings, a mini monitor with its own themed header (drag to move, click × to close) with 60 samples, or Exit. With tray mode enabled, closing the main window hides it. Use Exit from the tray menu to quit. Disable tray mode in Settings to remove the icon, minimize to the taskbar and quit on close.

## Find out what's slowing down your PC

Open **Processes** and sort by CPU, GPU, or memory. Expand a row to see which child processes account for the total. Right-click a process to open its file location or restart it without command-line arguments.

- The top bar shows system-wide usage. The list focuses on accessible processes in your Windows session and filters out protected system processes.
- Memory is the working set. Adding up a group can count shared pages more than once. GPU usage reflects the busiest engine. A dash means a reading is unavailable or still warming up.
- Right-click an executable to protect or unprotect it. Crystalis skips protected paths when closing processes, blocks restart and checks for protected targets before uninstall. This does not control Windows or third-party uninstallers.
- Selecting a parent includes its children, even when collapsed. **Select all** includes eligible items hidden by search. **Close selected** ends processes immediately, so save your work first.

## Uninstall apps and check for leftovers

1. Open **Apps**, select the programs you want to remove, and click **Uninstall**.
2. Review the list during the 10-second countdown. Save your work before confirming. Crystalis can force matching processes to close, and an uninstaller can remove settings or data for other users.
3. Review the results. Crystalis flags restart requests, removal errors, possible leftover files, and paths it couldn't check.

Crystalis uses Windows Installer for MSI packages and Windows Appx for Store apps. For other supported desktop apps, WinGet requests a silent uninstall by exact product code and scope. A publisher may still show a dialog, and Windows may ask for permission. If an app isn't listed or its registration can't be verified, try **Settings → Apps → Installed apps**.

After a successful uninstall without a pending restart, review eligible user caches by path and size. Nothing is selected initially. Confirming permanently deletes the selected files. Changed caches, links and inaccessible entries are skipped or reported.

The quick check looks at the registered install location, executable when known, and common cache and app data folders. A matching name alone doesn't prove ownership. Crystalis leaves possible matches for review. It only automatically removes an extra MSI installation folder when it can verify that the folder is empty, unchanged, and exclusive to that app. A clean report covers the paths checked, not every file on the drive.

| Shortcut | Action |
| --- | --- |
| Ctrl+F | Focus search |
| F11 | Toggle fullscreen including the taskbar area. Esc returns to the previous size. |
| F5 | Refresh the current tab |
| Esc | Clear search or dismiss a warning |

## Build from source

Use Windows x64, the .NET 8 SDK, and stable Rust for `x86_64-pc-windows-msvc`. MSBuild uses the Rust toolchain's linker. Set `-p:RustCompiler=path-to-rustc.exe` to override the compiler path.

~~~powershell
dotnet build Crystalis.sln -c Release
dotnet run --project tests -c Release --no-build
.\build.bat
.\start.bat
~~~

Run tests in an interactive desktop session. They use temporary files, a disposable child process, live counters, read-only app inventory, and off-screen WPF windows. They don't uninstall your apps. Use `--profile` or `--profile-ui` after `--` to measure sampling or UI performance.

The build writes the standalone executable to `dist/Crystalis.exe` and the runtime-dependent version to `dist/Fast/`. The C# and WPF interface lives in [crystalis_app](crystalis_app). [Rust](native) reads process and system metrics. To change the artwork, edit the [vector sources](tools/artwork/vectors) and run [the PNG exporter](tools/artwork/README.md). Python is only needed to regenerate artwork.

[Windows builds](https://github.com/kerness-com/Crystalis/actions/workflows/windows.yml) · [Tests](tests) · [Release history](https://github.com/kerness-com/Crystalis/releases)
