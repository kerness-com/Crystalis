<p align="center"><a href="README.md">English</a> · <a href="README.ru.md">Русский</a></p>

<p align="center"><img src="docs/images/logo.png" width="120" alt=""></p>
<h1 align="center">Crystalis</h1>
<p align="center">See what's slowing down your Windows PC and uninstall apps cleanly.</p>

<p align="center">
  <a href="https://github.com/kerness-com/Crystalis/releases/latest/download/Crystalis.exe"><img height="40" alt="Download EXE" src="https://img.shields.io/badge/Download_EXE-1759B8?style=for-the-badge"></a>
  <a href="https://github.com/kerness-com/Crystalis/releases/latest/download/Crystalis-Fast-win-x64.zip"><img height="32" alt="Smaller ZIP" src="https://img.shields.io/badge/Smaller_ZIP-344261?style=for-the-badge"></a>
</p>
<p align="center">
  <a href="https://github.com/kerness-com/Crystalis/releases/latest"><img alt="Latest release" src="https://img.shields.io/github/v/release/kerness-com/Crystalis?color=91e5ff&amp;labelColor=151e38"></a>
  <img alt="Windows x64" src="https://img.shields.io/badge/Windows-x64-91e5ff?labelColor=151e38">
  <img alt=".NET 8" src="https://img.shields.io/badge/.NET-8-c4b5fd?labelColor=151e38">
</p>

<img src="docs/images/processes-en.png" width="100%" alt="Processes sorted by memory use in the Cave theme">

## Features

<table>
  <tr>
    <td width="50%" valign="top"><strong>Processes</strong>
      <ul><li>Sort by CPU, GPU or memory.</li><li>Expand a group to see each child process.</li></ul>
    </td>
    <td width="50%" valign="top"><strong>Uninstall</strong>
      <ul><li>Sort apps by size or installation date.</li><li>Select several apps for removal.</li></ul>
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top"><strong>Leftovers</strong>
      <ul><li>Review possible matches after removal.</li><li>Check cache paths and sizes before deleting.</li></ul>
    </td>
    <td width="50%" valign="top"><strong>Themes and languages</strong>
      <ul><li>Pick a scene or use your own photo.</li><li>Switch languages in Settings.</li></ul>
    </td>
  </tr>
</table>

## Themes

**Presets** · Cave · Moonlight · Sakura · Molten · Pine Tree · Still Lake<br>
**Languages** · Русский · English · Español · Deutsch · Français · Português · 简体中文

Still Lake changes with local time. In **Settings**, you can turn off animations or save a custom theme with your own photo and colors.

![Background and color settings](docs/images/settings-en.png)

<details>
<summary>Preview the Cave background</summary>

![Cave](docs/images/cavern.png)

</details>

## Download

| Windows x64 | What to do |
| --- | --- |
| [Standalone EXE](https://github.com/kerness-com/Crystalis/releases/latest/download/Crystalis.exe) | Open the downloaded file. It includes the .NET runtime. |
| [Smaller ZIP](https://github.com/kerness-com/Crystalis/releases/latest/download/Crystalis-Fast-win-x64.zip) | Install the .NET 8 Desktop Runtime x64, extract the entire archive and open Crystalis.exe. |
| [SHA-256 checksums](https://github.com/kerness-com/Crystalis/releases/latest/download/SHA256SUMS.txt) | In PowerShell, run `Get-FileHash .\Crystalis.exe` and compare the hash with the matching entry. For the ZIP, use the archive name before extracting. |

> **Save your work.** Crystalis can force apps to close. Closing a single process takes effect immediately. Uninstallers may remove other users’ settings or data. Deleting selected cache files is permanent.

<details>
<summary>How memory and GPU usage are measured</summary>

The top bar shows system-wide usage. The list shows accessible processes in your session and filters out protected system processes.

Memory is the working set. Group totals can count shared pages more than once. GPU usage reflects the busiest engine. A dash means a reading is unavailable or still warming up.

</details>

<details>
<summary>Process selection and protection</summary>

Selecting a parent includes its children even when collapsed. **Select all** includes eligible processes hidden by search. Closing multiple processes requires confirmation.

Right-click a process to protect its executable. Crystalis skips protected paths when closing processes, blocks restarts and checks for protected targets before uninstalling. Protection applies only within Crystalis and cannot control Windows or third-party uninstallers.

</details>

<details>
<summary>How uninstalling and leftover checks work</summary>

In **Apps**, select programs and click **Uninstall**. Review the list during the 10-second countdown. Crystalis uses Windows Installer for MSI packages and Appx for Store apps. For other supported desktop apps, WinGet requests a silent uninstall by exact product code and scope.

The report flags errors, restart requests and paths it couldn't check. The scan covers the install folder, known executable and common cache and app data folders. A matching name alone doesn't prove ownership.

After a successful uninstall with no pending restart, you can review eligible caches. Nothing is selected by default. Crystalis automatically removes an extra MSI install folder only after verifying that it’s empty, unchanged and exclusive to that app.

</details>

<details>
<summary>Updates</summary>

Crystalis checks for stable releases at startup and every 12 hours. Open **Settings → About** to disable automatic checks or check manually.

Crystalis verifies the package size and SHA-256 against GitHub before replacing files. Keep the name `Crystalis.exe` and use a writable folder. Exit completely and reopen the app to finish.

</details>

## Keyboard shortcuts

| Shortcut | Action |
| --- | --- |
| Ctrl+F | Focus search |
| F5 | Refresh the current tab |
| F11 | Toggle fullscreen |
| Esc | Leave fullscreen, clear search or dismiss a warning |

## Build from source

Use Windows x64, the .NET 8 SDK and stable Rust for `x86_64-pc-windows-msvc`. Run tests in an interactive Windows desktop session.

~~~powershell
dotnet build Crystalis.sln -c Release
dotnet run --project tests -c Release --no-build
.\build.bat
.\start.bat
~~~
