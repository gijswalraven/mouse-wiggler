# Mouse Wiggler

A Windows system tray application that prevents screen lock by periodically moving the mouse cursor or pressing the Ctrl key.

> **Security Warning**: Preventing your screen from locking leaves your computer vulnerable to unauthorized access. Only use this tool when you are physically present and can monitor your workstation. Never use it in shared or public environments. Your organization's security policies may prohibit disabling screen lock.

## Features

- **System Tray Icon**: Lives in the Windows notification area with visual status indicator
- **Toggle On/Off**: Double-click the tray icon or use the context menu
- **Configurable Interval**: Choose between 10s, 30s, 1m, 2m, or 5m
- **Patterns**: Simple (back-and-forth), Circle, or Ctrl key (briefly presses Control instead of moving the mouse, for systems where mouse movement is no longer detected as activity)
- **Visual Feedback**: Green icon when active, red X icon when paused
- **Start with Windows**: Option to launch automatically at Windows startup (starts disabled)
- **Single File**: Distributable as a single ~169 KB executable

## Usage

1. Run `MouseWiggler.exe`
2. The application appears in the system tray (notification area)
3. **Double-click** the icon to toggle enable/disable
4. **Right-click** for options menu:
   - Enable/Disable toggle
   - Interval selection
   - Pattern selection (Simple, Circle, Ctrl key)
   - Start with Windows
   - About
   - Exit

## Start with Windows

To have Mouse Wiggler launch automatically when Windows starts:

1. Right-click the tray icon
2. Select "Start with Windows" (a checkmark appears when enabled)
3. The app will start in **disabled mode** at Windows startup for safety
4. Double-click the icon to enable wiggling when needed

## System Requirements

- Windows 10/11 (x64)
- .NET 8.0 Desktop Runtime

## Download

Get the latest `MouseWiggler.exe` from the `publish` folder (~169 KB).

## Building from Source

```bash
# Build and run for development
dotnet run --project src/MouseWiggler.csproj

# Publish single-file release (framework-dependent, ~169 KB)
dotnet publish src/MouseWiggler.csproj -c Release -r win-x64 -p:DebugType=none -o publish
```
