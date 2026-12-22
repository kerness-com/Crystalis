# Crystalis

Run **dist\Crystalis.exe** or **start.bat** on 64-bit Windows. The self-contained build includes .NET 8. For faster startup on machines with the x64 .NET 8 Desktop Runtime, start.bat prefers dist\Fast\Crystalis.exe. Keep its adjacent files together. The standalone dist\Crystalis.exe still works without any installed runtime. Administrator access is no longer required at startup. Some machine-wide operations require additional Windows permissions.

The WPF application lives in the original **crystalis_app** directory. It reads the existing **theme** and **language** values from **HKCU\Software\Crystalis\Crystalis**. Choose Default, Modern, Sakura, Molten, Violet, Pine Tree or Ocean. Former Iris and Daylight preferences map to Violet and Ocean respectively. Unavailable themes fall back to Default. Click the language code to switch between English and Russian. Windows supplies localized package names and error messages.

## Build and verify

Use the .NET 8 SDK and stable Rust for x86_64-pc-windows-msvc on Windows x64. MSBuild compiles native/snapshot.rs and native/metrics.rs with the bundled rust-lld. It uses the compiler in %LOCALAPPDATA%\Crystalis\rust\bin if present, otherwise rustc from PATH. Override with -p:RustCompiler=path-to-rustc.exe. No Cargo or NuGet dependencies are needed. The standalone executable bundles the native library. The Fast build loads it from its application folder. End users do not need Rust.

~~~powershell
dotnet build Crystalis.sln -c Release
dotnet run --project tests -c Release --no-build
dotnet run --project tests -c Release --no-build -- --profile
dotnet run --project tests -c Release --no-build -- --profile-ui
dotnet run --project crystalis_app
.\build.bat
~~~

The console test runner exits nonzero on failure. Run it in an interactive Windows session. It uses temporary filesystem fixtures, a disposable child process, live read-only monitoring and inventory, and off-screen WPF windows. It exercises a real ten-second delay. It does not remove installed software or change user preferences. Windows PowerShell is used for Store inventory.

**build.bat** publishes under **dist\publish** and updates **dist\Crystalis.exe**. Re-run it after editing sources to refresh the packaged copy. Python is no longer required for building or running the app. Point old Python shortcuts to **start.bat** or **dist\Crystalis.exe**. The previous executable remains in **legacy\dist**.

Use `--profile` to measure process sampling, GPU counters and grouping. Use `--profile-ui` for selection, GPU sorting and reopening Apps in an off-screen window. Compare runs with similar item counts. UI timings include WPF layout but exclude frame presentation. Allocation counts cover the measuring thread only.

## Controls and behavior

- **Ctrl+F** focuses search. **F5** refreshes the current tab. **Escape** clears search or dismisses a warning. Use the stop button to cancel an inventory scan.
- **Processes** displays accessible processes belonging to the signed-in user in this session. Crystalis excludes itself, critical processes and Windows shell hosts. The arrow reveals descendants. Click a parent to include its entire group, including new children while that group remains selected. Search matches names, paths and PIDs.
- **Select all** covers every eligible item on the current tab, including collapsed and filtered items. **Deselect all** clears that tab. The circular indicator counts individual processes or apps. Sizes use decimal units from B through EB with up to two fractional digits.
- Click NAME, CPU, GPU or MEMORY to sort process groups. Click again to reverse. Unknown readings stay last. Right-click a row to reveal its file or restart only that process without arguments. Save work before restarting. The theme menu includes live effects, brightness and panel transparency. The process page samples Windows counters and publishes one set of readings per refresh, normally once per second. The header includes the whole system, including processes outside the list. A dash indicates unavailable or warming counters.
- System CPU uses Windows idle, kernel and user time deltas. Per-process CPU uses changes in process execution time divided by elapsed time and logical processor count. GPU shows the busiest engine after combining activity on each physical engine across the group's processes. The RAM header reports physical memory use. Each row displays its working set in bytes and the bar shows its share of physical memory. Group working sets may count shared pages more than once.
- **Apps** uses installed product registrations and the Windows PowerShell Appx module. It filters system components, common dependencies, provisioned packages and entries without supported removal records. Windows cannot always establish who installed a desktop app. Desktop sizes are registry estimates. Store sizes come from package block maps. A dash indicates unavailable metadata.
- Crystalis rechecks the selected registration before removal. MSI and Store packages use Windows Installer and Appx. Other registered desktop applications require Windows Package Manager with product-code support. Crystalis passes the exact product code and scope to WinGet, which may start the publisher's uninstaller. Crystalis then checks the registration again. If WinGet is missing, blocked or cannot match a package, use Installed apps in Windows Settings.
- Removal may affect all users, require a restart or delete app data. Back up important files first. Additional folder cleanup only covers a verified, unchanged, empty MSI install directory with an exact product name under a recognized programs root. Crystalis does not recursively erase folders matched by name.
- **Close selected** immediately terminates the selected processes, including any hidden by search. Unsaved work can be lost. Crystalis checks identity, ownership and protection before closing each process. A successful close refreshes the list silently. Errors and other notices appear below the list. Uninstallation requires a ten-second confirmation.

The Rust sampler enumerates processes and reads their token owner, CPU times and working set from Windows. C# retains the process handles and validates ownership, session, critical status, path and creation time independently before termination.

## Code map

| Area | Files |
| --- | --- |
| Project and startup | Crystalis.sln, crystalis_app/Crystalis.csproj, App.xaml and App.xaml.cs |
| Window and shared controls | MainWindow.xaml, MainWindow.xaml.cs, UI/Styles.xaml, UI/Preferences.cs, UI/ItemRow.cs, UI/Meter.cs |
| Icon source and export | Assets/Mark.xaml, Assets/ExportIcon.ps1, Assets/Icon.md |
| Interaction and confirmation | UI/LiveView.cs, UI/Selection.cs, UI/Actions.cs, UI/Confirm.xaml and its code-behind |
| Sampling and identity | native/snapshot.rs, native/metrics.rs, Monitoring/ProcessMonitor.cs, Monitoring/ProcessTree.cs, Monitoring/SystemLoad.cs |
| Inventory and removal | Applications/Inventory.cs, Applications/Msi.cs, Applications/Store.cs, Applications/DesktopPackage.cs, Applications/Removal.cs |
| Verification | tests/Profile.cs, tests/Program.cs, tests/Monitoring.cs, tests/Applications.cs, tests/Interface.cs |




