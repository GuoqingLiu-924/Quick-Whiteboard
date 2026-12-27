# Quick Whiteboard

The app icon is included as PNG for the desktop window and Linux launcher, with a multi-resolution ICO for Windows builds.

Quick Whiteboard is a small cross-platform screen annotation tool written in C# with Avalonia. Launching it opens the transparent drawing overlay immediately. There is no separate launcher screen. Use the toolbar to choose drawing tools, adjust settings, capture a screenshot, or exit.

## Features

- Opens directly into a compact toolbar over a transparent full-screen drawing surface
- Mouse, touch, and stylus drawing with a pressure-sensitive pen, a broad opaque marker, a translucent highlighter, and an eraser in five colors
- Pressure-sensitive pen width with an adjustable response, plus steady-width drawing for input devices without pressure data
- Adjustable pen width, a broad-stroke eraser, undo, and clear, with compact icon controls and a size-aware tool cursor
- Settings dashboard for default ink, pen width, pressure response, eraser radius, and configurable shortcuts for the drawing tools and screenshot
- Save the drawing as a transparent SVG file
- Copy a full-desktop screenshot to the clipboard, including the visible whiteboard strokes
- Esc or **Close** exits Quick Whiteboard
- Keyboard shortcuts while the overlay has focus

## Run

Install the .NET 10 SDK, then run:

```sh
dotnet restore
dotnet run
```

## Development

The solution contains the application and its automated tests. Run the full
suite with:

```sh
dotnet restore QuickWhiteboard.sln --locked-mode
dotnet format QuickWhiteboard.sln --verify-no-changes --no-restore
dotnet test QuickWhiteboard.sln --configuration Release --no-restore
```

The tests cover shortcut parsing, pen pressure response, and settings
normalization and persistence. GitHub Actions is configured to build and test
on Linux, Windows, and macOS for pushes and pull requests. NuGet versions are
centrally defined in `Directory.Packages.props`, with lock files committed for
repeatable restores.

The application keeps platform-specific screenshot capture in
`DesktopScreenshotService`, drawing input and stroke rendering in
`DrawingSurface`, and user preferences in the injected `SettingsStore`.

## Install on Linux

Create a self-contained Linux x64 build, then install it from the project folder.
The published bundle does not require a separate .NET runtime.

```sh
dotnet publish QuickWhiteboard.csproj -c Release -r linux-x64 \
  --self-contained true -o dist/QuickWhiteboard-linux-x64
./install-linux.sh
```

The installer copies the bundle to
`~/.local/share/quick-whiteboard` and adds **Quick Whiteboard** to your desktop
application menu. You can also start it directly with:

```sh
~/.local/share/quick-whiteboard/QuickWhiteboard
```

This package is for 64-bit Linux. Windows and macOS need their matching
published build.

To publish framework-dependent builds:

```sh
dotnet publish -c Release -r linux-x64 --self-contained false
dotnet publish -c Release -r win-x64 --self-contained false
dotnet publish -c Release -r osx-arm64 --self-contained false
```

The target computer needs the .NET 10 runtime. Use `osx-x64` for Intel Macs.

## Shortcuts

| Shortcut | Action |
| --- | --- |
| `Ctrl+1` | Select Pen |
| `Ctrl+2` | Select Marker |
| `Ctrl+3` | Select Highlighter |
| `Ctrl+4` | Select Eraser |
| `Alt+1`–`Alt+5` | Choose red, blue, green, white, or black |
| `1`–`5` | Choose red, blue, green, white, or black |
| Hold `E` | Erase strokes near the pointer |
| `Ctrl+Z` | Undo the most recent stroke |
| `Ctrl+Delete` | Clear all strokes |
| `Ctrl+S` | Save the drawing as SVG |
| `Escape` | Exit Quick Whiteboard |
| `Ctrl+Shift+C` | Copy a desktop screenshot and keep the overlay open |
| `Ctrl+Alt+S` | Open Settings |
| `Ctrl+Shift+Q` | Close Quick Whiteboard |

Every toolbar action and color shortcut can be reassigned in **Settings**. The unmodified `Delete` key still clears all strokes. Shortcuts must include a modifier, and duplicate assignments are rejected. Saved preferences are stored as JSON in the current user's application-data folder. Closing Settings returns to the still-open overlay. Press **Esc** or click **Close** to exit the app.

Pen uses the regular pressure-aware stroke width. Marker draws a thicker, opaque line. Highlighter draws a wider translucent line, with opacity adjustable in Settings and a default of 18% so the desktop stays visible underneath.

## Desktop integration notes

The drawing and export code is shared across platforms. Full-screen placement, transparency, and always-on-top behavior are controlled by the desktop window system. On Linux, Avalonia currently uses its X11 backend, so a Wayland session needs XWayland. Compositors may still restrict transparency or always-on-top behavior.

The screenshot shortcut works while the overlay has focus and is not a system-wide hotkey. Windows captures the virtual desktop, macOS uses its built-in screenshot utility and may require Screen Recording permission, and Linux requests a screenshot through the XDG desktop portal. The Linux portal may show a confirmation UI. After a successful capture, the screenshot is copied to the clipboard and the overlay stays open. If capture fails or is cancelled, the drawing remains in memory.

The app does not click through to applications underneath the overlay or configure automatic startup. Those features need different integrations for Windows, Linux/X11, Linux/Wayland, and macOS.

The previous Windows-only source and build script are preserved in
[`legacy/windows`](legacy/windows). Generated executables and publish bundles
are excluded from Git so they can be rebuilt for the target system.
