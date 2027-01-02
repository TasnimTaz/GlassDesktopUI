# Glass Desktop UI

A standalone Windows 11 (22H2+) glassmorphism desktop companion built with **C#**, **.NET 10**, **WPF**, **CommunityToolkit.Mvvm**, and **Microsoft.Extensions.DependencyInjection**.

No admin privileges, no system file patching, no background Windows services, and no registry writes.

![Glass Desktop UI v0.1.2](docs/screenshot.png)

## Features (v0.1.2)

- **Friendly Home Screen & First-Run Welcome**
  - Home screen with large buttons for Files, Monitor, Settings and Widgets, plus wallpaper and theme controls.
  - 3-step first-run welcome: pick a wallpaper, choose widgets, and optionally start with Windows (off by default).
- **Wallpaper-Driven Glass Theme (`Shell.Theme`, `Shell.Core`)**
  - Extracts a 5-color palette from the active Windows wallpaper and picks a vivid accent color.
  - Enforces WCAG text contrast across Dark and Light modes.
  - Windows 11 Acrylic backdrop with a solid theme fallback on older builds.
  - Custom application icon for the executable, windows and tray; tooltips, themed text boxes and clear on/off toggles throughout.
- **Desktop Widgets, Edit Mode & Floating Dock (`Shell.Widgets`, `Shell.App`)**
  - Glass widgets (`Clock`, `Calendar`, `CPU / RAM`, `Notes`, `App Launcher`) with cached blurred wallpaper crop.
  - App Launcher supports adding apps with a Browse picker, edit-mode-only removal and visible launch errors; the dock updates immediately.
  - Edit mode banner with "Drag to move, pull edges to resize", Done and confirmed Reset layout.
  - Widgets are clamped to the monitor work area on load and drop, with minimum sizes that fit their content and layout migration for older saved layouts.
  - Bottom floating glass Dock (including Show/Hide Widgets and Exit) and Windows System Tray menu; closing the Home screen hides to tray with a one-time notice, and launching again focuses the running instance.
- **System Dashboard (`Shell.Monitor`)**
  - 1-second sampling for CPU, RAM, Disk, Network and GPU with live graphs.
  - Virtualized, searchable, sortable process list with End Task confirmation and access-denied handling.
  - Pauses sampling when minimized or closed.
- **File Manager & Settings (`Shell.Files`, `Shell.App`)**
  - Quick Access, drives, Back/Forward/Up navigation, clickable breadcrumbs, async enumeration and search.
  - Safe file operations: overwrite confirmation, Recycle Bin-only delete, cross-volume move fallback, and junction/symlink copy protection.
  - Settings with live Appearance preview (including opacity percentage), Widget layout Export/Import, native Windows settings shortcuts, and optional user Startup folder shortcut.
  - Crash logs written to `%AppData%\GlassDesktopUI\logs\` with a notice on the next launch.

## Project Structure

```text
src/
  Shell.App/      Startup, DI, Home screen, Welcome, Dock, Tray, Settings
  Shell.Core/     Settings store, wallpaper & palette services, system metrics, crash logger
  Shell.Theme/    GlassWindow, tokens, control styles, custom app icon
  Shell.Widgets/  WidgetHost, WidgetWindow, blurred backdrop, 5 built-in widgets, edit banner
  Shell.Monitor/  System Dashboard, background sampling, process monitor
  Shell.Files/    File Manager, shell icon cache, Recycle Bin file operations
tests/
  Shell.Tests/    xUnit test suite
```

## Build, Test & Publish

```powershell
# Build
dotnet build GlassDesktopUI.sln

# Run tests
dotnet test tests\Shell.Tests\Shell.Tests.csproj

# Run app
dotnet run --project src\Shell.App\Shell.App.csproj

# Self-contained release publish (win-x64)
dotnet publish src\Shell.App\Shell.App.csproj -c Release -r win-x64 --self-contained
```

## License

[MIT](LICENSE)
