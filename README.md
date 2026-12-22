<p align="center">
  <img src="crystalis_app/Assets/crystalis.png" width="80" alt="">
</p>

<h1 align="center">Crystalis</h1>
<p align="center">A Windows task manager and uninstaller with live CPU, GPU and memory graphs.</p>

<p align="center">
  <a href="https://github.com/kerness-com/Crystalis/releases/latest"><img alt="Latest release" src="https://img.shields.io/github/v/release/kerness-com/Crystalis?color=91e5ff&amp;labelColor=151e38"></a>
  <a href="https://github.com/kerness-com/Crystalis/actions/workflows/windows.yml"><img alt="Windows build" src="https://github.com/kerness-com/Crystalis/actions/workflows/windows.yml/badge.svg?branch=main"></a>
</p>

<p align="center">
  <a href="https://github.com/kerness-com/Crystalis/releases/latest/download/Crystalis.exe"><strong>Download for Windows x64</strong></a>
  · <a href="#install">Other downloads</a>
  · <a href="https://github.com/kerness-com/Crystalis/releases">Release notes</a>
  · <a href="https://github.com/kerness-com/Crystalis/issues/new/choose">Report a bug</a>
</p>

<img src="docs/images/cavern.png" alt="Cave theme with violet and turquoise crystals growing along the edges of a subterranean lake" width="100%">

## Install

| Windows x64 | What to do |
| --- | --- |
| [Standalone EXE](https://github.com/kerness-com/Crystalis/releases/latest/download/Crystalis.exe) | Open the downloaded file. It includes the .NET runtime. |
| [Smaller ZIP](https://github.com/kerness-com/Crystalis/releases/latest/download/Crystalis-Fast-win-x64.zip) | Install the .NET 8 Desktop Runtime x64, extract the entire archive and open Crystalis.exe. |
| [SHA-256 checksums](https://github.com/kerness-com/Crystalis/releases/latest/download/SHA256SUMS.txt) | Compare the matching entry with the result of `Get-FileHash .\Crystalis.exe` in PowerShell. |

## Window and updates

Opening Crystalis again restores the existing window, including when you switch between the standalone and Fast builds. With tray mode on, closing the main window keeps Crystalis running. Left-click the tray icon to restore it. Right-click to switch themes or choose **Exit**.

Open **Settings → About** for the installed version, change history and GitHub links. Crystalis checks the latest stable release at startup and every 12 hours. You can turn this off or check manually. To update, choose **Download and install** and confirm. Crystalis checks the package size and SHA-256 against the GitHub asset before replacing files. Exit completely and reopen the app to finish. Keep the name `Crystalis.exe` and use a writable folder. If you renamed the executable, download the new version from Releases.

## Find out what's slowing down your PC

Open **Processes** and sort by CPU, GPU, or memory. Expand a row to see which child processes account for the total. Right-click a process to open its file location or restart it without command-line arguments.

- The top bar shows system-wide usage. The list focuses on accessible processes in your Windows session and filters out protected system processes.
- Memory is the working set. Adding up a group can count shared pages more than once. GPU usage reflects the busiest engine. A dash means a reading is unavailable or still warming up.
- Right-click an executable to protect or unprotect it. Crystalis skips protected paths when closing processes, blocks restart and checks for protected targets before uninstall. This does not control Windows or third-party uninstallers.
- Selecting a parent includes its children, even when collapsed. **Select all** includes eligible items hidden by search. Closing one process is immediate. Closing multiple processes requires confirmation, including children selected with a parent.

## Uninstall apps and check for leftovers

1. Open **Apps**. Use the menu by the search box to sort by name, size or installation date. Select the same field again to reverse the order. Unknown sizes and dates appear last.
2. Select the programs you want to remove and click **Uninstall**.
3. Review the list during the 10-second countdown. Save your work before confirming. Crystalis can force matching processes to close, and an uninstaller can remove settings or data for other users.
4. Review the results. Crystalis flags restart requests, removal errors, possible leftover files, and paths it couldn't check.

Crystalis uses Windows Installer for MSI packages and Windows Appx for Store apps. For other supported desktop apps, WinGet requests a silent uninstall by exact product code and scope. A publisher may still show a dialog, and Windows may ask for permission. If an app isn't listed or its registration can't be verified, try **Settings → Apps → Installed apps**.

After a successful uninstall without a pending restart, review eligible user caches by path and size. Nothing is selected initially. Confirming permanently deletes the selected files. Changed caches, links and inaccessible entries are skipped or reported.

The quick check looks at the registered install location, executable when known, and common cache and app data folders. A matching name alone doesn't prove ownership. Crystalis leaves possible matches for review. It only automatically removes an extra MSI installation folder when it can verify that the folder is empty, unchanged, and exclusive to that app. A clean report covers the paths checked, not every file on the drive.

## Personalize your workspace

Pick a scene from the top bar. **Still Lake** follows the local time. **Cave** lights the rock faces with a slow pulse. Background motion pauses on minimize, while hidden, and when the foreground window covers Crystalis. Turn off animations in **Settings** for a still background and instant theme changes.

Adjust **Interface scale** from 75% to 150%. The settings cards stack in narrow windows. Enable **Acrylic** or **Mica** on supported Windows versions to let the desktop show through.

<details>
<summary><strong>Settings preview and custom colors</strong></summary>

![Settings with the photo chooser, saturation and brightness square, hue strip and RGB inputs](docs/images/settings-en.png)

1. Click **+** under **My background**. For best results, use a 2560 × 1440 landscape photo.
2. Crystalis samples two colors. Adjust **Base** and **Accent** in the color square or type RGB values. The interface adapts the colors for text contrast.
3. Choose **Apply custom theme** to use your palette. Under **Saved themes**, enter a unique name and click **Save** to keep a separate copy of the colors and photo.
4. Click a saved theme to restore it. Click **×** to delete its saved copy.

Crystalis saves a resized copy at `%LOCALAPPDATA%\Crystalis\Background.png`. Removing the background clears that copy and leaves the original file alone.

The language menu includes Русский, English, Español, Deutsch, Français, Português and 简体中文.

</details>

## Keyboard shortcuts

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

After both packages build successfully, the build removes earlier versioned Crystalis EXEs, redundant debug symbols and the old publish copy. The build writes the standalone executable to `dist/Crystalis.exe` and the runtime-dependent version to `dist/Fast/`. The C# and WPF interface lives in [crystalis_app](crystalis_app). [Rust](native) reads process and system metrics. To change the artwork, edit the [vector sources](tools/artwork/vectors) and run [the PNG exporter](tools/artwork/README.md). Python is only needed to regenerate artwork.

[Windows builds](https://github.com/kerness-com/Crystalis/actions/workflows/windows.yml) · [Tests](tests) · [Release history](https://github.com/kerness-com/Crystalis/releases)
