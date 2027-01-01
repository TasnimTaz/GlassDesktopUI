# Glass Desktop UI

A standalone Windows 11 (22H2+) glassmorphism desktop companion built with **C#**, **.NET 10**, **WPF**, **CommunityToolkit.Mvvm**, and **Microsoft.Extensions.DependencyInjection**.

No admin privileges, no system file patching, no background Windows services, and no registry writes.

![Glass Desktop UI v0.1](docs/screenshot.png)

## Features (v0.1)

- **Wallpaper-Driven Glass Theme (`Shell.Theme`, `Shell.Core`)**
  - Extracts 5 palette colors from the active Windows wallpaper (`100×100` downscale + seeded k-means) and picks the most vivid color as accent.
  - Enforces WCAG `>= 4.5:1` text contrast across Dark and Light modes.
  - Windows 11 Acrylic backdrop (`DWMWA_SYSTEMBACKDROP_TYPE = 38`) with solid theme fallback on older builds.
- **Desktop Widgets & Floating Dock (`Shell.Widgets`, `Shell.App`)**
  - Borderless glass widgets (`Clock`, `Calendar`, `CPU / RAM`, `Notes`, `App Launcher`) with cached blurred wallpaper crop so inactive widgets stay translucent.
  - Edit mode with drag, 8px edge/corner resize, 8/16 DIP grid snapping, multi-monitor PerMonitorV2 DIP placement, and atomic JSON layout persistence (`%AppData%\GlassDesktopUI\widgets.json`).
  - Bottom floating glass Dock and Windows System Tray menu.
- **System Dashboard (`Shell.Monitor`)**
  - 1-second background sampling (`PeriodicTimer`) for CPU, RAM, Disk, Network, and GPU (`engtype_3D`) with live `StreamGeometry` graphs.
  - Virtualized, searchable, and sortable process list with themed End Task confirmation and access-denied handling.
  - Automatically pauses sampling when minimized or closed.
- **File Manager & Settings (`Shell.Files`, `Shell.App`)**
  - Quick Access, drives, Back/Forward/Up navigation, clickable breadcrumbs, async folder enumeration, search, and system icons.
  - Safe file operations: overwrite confirmation and Recycle Bin-only delete (`SendToRecycleBin`).
  - Settings screen with live Appearance preview, Widget layout Export/Import, native Windows settings shortcuts (`ms-settings:`, `taskmgr`), and optional user Startup folder shortcut.
  - Crash logs written to `%AppData%\GlassDesktopUI\logs\`.

## Project Structure

```text
src/
  Shell.App/      Startup, DI, Control Center, Dock, Tray, Settings
  Shell.Core/     Settings store, wallpaper & palette services, system metrics, crash logger
  Shell.Theme/    GlassWindow, Dark/Light DynamicResource tokens, control styles
  Shell.Widgets/  WidgetHost, WidgetWindow, blurred backdrop, 5 built-in widgets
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
