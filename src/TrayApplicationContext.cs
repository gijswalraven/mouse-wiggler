using System.Reflection;

namespace MouseWiggler;

public class TrayApplicationContext : ApplicationContext
{
    private readonly NotifyIcon _trayIcon;
    private readonly System.Windows.Forms.Timer _timer;
    private readonly System.Windows.Forms.Timer _batteryCheckTimer;
    private readonly WigglerSettings _settings;
    private readonly Icon _activeIcon;
    private readonly Icon _inactiveIcon;
    private readonly Icon _batteryIcon;
    private bool _enabled;
    private bool _pausedDueToBattery;

    public TrayApplicationContext(bool startDisabled = false)
    {
        _settings = new WigglerSettings();
        _enabled = startDisabled ? false : _settings.Enabled;

        _activeIcon = LoadEmbeddedIcon("MouseWiggler.mouse-active.ico");
        _inactiveIcon = LoadEmbeddedIcon("MouseWiggler.mouse-inactive.ico");
        _batteryIcon = LoadEmbeddedIcon("MouseWiggler.mouse-battery.ico");

        _trayIcon = new NotifyIcon
        {
            Icon = _enabled ? _activeIcon : _inactiveIcon,
            Text = "Mouse Wiggler",
            Visible = true,
            ContextMenuStrip = CreateContextMenu()
        };

        _trayIcon.DoubleClick += (s, e) => ToggleEnabled();

        _timer = new System.Windows.Forms.Timer
        {
            Interval = _settings.IntervalSeconds * 1000
        };
        _timer.Tick += Timer_Tick;

        if (_enabled)
        {
            _timer.Start();
        }

        // Battery check timer - check every 10 seconds
        _batteryCheckTimer = new System.Windows.Forms.Timer
        {
            Interval = 10000
        };
        _batteryCheckTimer.Tick += BatteryCheckTimer_Tick;
        _batteryCheckTimer.Start();

        // Initial battery check
        CheckBatteryStatus();

        UpdateTrayIcon();

        // Update existing startup shortcut to ensure it has --disabled flag
        UpdateStartupShortcutIfExists();
    }

    private static Icon LoadEmbeddedIcon(string resourceName)
    {
        var assembly = Assembly.GetExecutingAssembly();
        using var stream = assembly.GetManifestResourceStream(resourceName);
        if (stream != null)
        {
            return new Icon(stream);
        }
        return SystemIcons.Application;
    }

    private ContextMenuStrip CreateContextMenu()
    {
        var menu = new ContextMenuStrip();

        var enableItem = new ToolStripMenuItem("Enabled", null, (s, e) => ToggleEnabled())
        {
            Checked = _enabled,
            Name = "enableItem"
        };
        menu.Items.Add(enableItem);

        menu.Items.Add(new ToolStripSeparator());

        var intervalMenu = new ToolStripMenuItem("Interval");
        foreach (var seconds in new[] { 10, 30, 60, 120, 300 })
        {
            var label = seconds < 60 ? $"{seconds}s" : $"{seconds / 60}m";
            var item = new ToolStripMenuItem(label, null, (s, e) => SetInterval(seconds))
            {
                Checked = _settings.IntervalSeconds == seconds
            };
            intervalMenu.DropDownItems.Add(item);
        }
        menu.Items.Add(intervalMenu);

        var patternMenu = new ToolStripMenuItem("Pattern");
        patternMenu.DropDownItems.Add(new ToolStripMenuItem("Simple", null, (s, e) => SetPattern(WigglePattern.Simple))
        {
            Checked = _settings.Pattern == WigglePattern.Simple
        });
        patternMenu.DropDownItems.Add(new ToolStripMenuItem("Circle", null, (s, e) => SetPattern(WigglePattern.Circle))
        {
            Checked = _settings.Pattern == WigglePattern.Circle
        });
        patternMenu.DropDownItems.Add(new ToolStripMenuItem("Ctrl key", null, (s, e) => SetPattern(WigglePattern.CtrlKey))
        {
            Checked = _settings.Pattern == WigglePattern.CtrlKey
        });
        menu.Items.Add(patternMenu);

        var batteryItem = new ToolStripMenuItem("Pause on Battery", null, (s, e) => TogglePauseOnBattery())
        {
            Checked = _settings.PauseOnBattery,
            Name = "batteryItem"
        };
        menu.Items.Add(batteryItem);

        menu.Items.Add(new ToolStripSeparator());

        var startupItem = new ToolStripMenuItem("Start with Windows", null, (s, e) => ToggleStartup())
        {
            Checked = IsInStartup(),
            Name = "startupItem"
        };
        menu.Items.Add(startupItem);

        menu.Items.Add(new ToolStripSeparator());

        menu.Items.Add(new ToolStripMenuItem("About", null, (s, e) => ShowAbout()));
        menu.Items.Add(new ToolStripMenuItem("Exit", null, (s, e) => Exit()));

        return menu;
    }

    private static void ShowAbout()
    {
        var result = MessageBox.Show(
            "Mouse Wiggler\n\n" +
            "Prevents screen lock by periodically moving the mouse cursor\nor pressing the Ctrl key.\n\n" +
            "GitHub: github.com/gijswalraven/mouse-wiggler\n\n" +
            "Click OK to open the repository.",
            "About Mouse Wiggler",
            MessageBoxButtons.OKCancel,
            MessageBoxIcon.Information);

        if (result == DialogResult.OK)
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = "https://github.com/gijswalraven/mouse-wiggler",
                UseShellExecute = true
            });
        }
    }

    private static string StartupShortcutPath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Startup),
            "MouseWiggler.lnk");

    private static bool IsInStartup() => File.Exists(StartupShortcutPath);

    private void ToggleStartup()
    {
        if (IsInStartup())
        {
            File.Delete(StartupShortcutPath);
        }
        else
        {
            CreateShortcut(StartupShortcutPath, Application.ExecutablePath);
        }
        UpdateStartupMenu();
    }

    /// <summary>
    /// Recreates the startup shortcut if it exists (to update arguments).
    /// Call this after updating the app to ensure --disabled flag is present.
    /// </summary>
    private static void UpdateStartupShortcutIfExists()
    {
        if (File.Exists(StartupShortcutPath))
        {
            File.Delete(StartupShortcutPath);
            CreateShortcut(StartupShortcutPath, Application.ExecutablePath);
        }
    }

    private void UpdateStartupMenu()
    {
        if (_trayIcon.ContextMenuStrip?.Items["startupItem"] is ToolStripMenuItem item)
        {
            item.Checked = IsInStartup();
        }
    }

    private static void CreateShortcut(string shortcutPath, string targetPath)
    {
        // Use PowerShell to create shortcut (avoids COM interop issues in .NET Core)
        // Start with --disabled flag so it doesn't wiggle until user enables it
        var script = $@"
            $ws = New-Object -ComObject WScript.Shell
            $s = $ws.CreateShortcut('{shortcutPath}')
            $s.TargetPath = '{targetPath}'
            $s.Arguments = '--disabled'
            $s.WorkingDirectory = '{Path.GetDirectoryName(targetPath)}'
            $s.Description = 'Mouse Wiggler'
            $s.Save()
        ";

        var psi = new System.Diagnostics.ProcessStartInfo
        {
            FileName = "powershell.exe",
            Arguments = $"-NoProfile -Command \"{script.Replace("\"", "\\\"")}\"",
            UseShellExecute = false,
            CreateNoWindow = true
        };

        using var process = System.Diagnostics.Process.Start(psi);
        process?.WaitForExit();
    }

    private void Timer_Tick(object? sender, EventArgs e)
    {
        if (_enabled && !_pausedDueToBattery)
        {
            // Prevent Windows from sleeping/locking
            MouseMover.PreventSleep();

            switch (_settings.Pattern)
            {
                case WigglePattern.Circle:
                    MouseMover.CircleWiggle(_settings.PixelDistance);
                    break;
                case WigglePattern.CtrlKey:
                    MouseMover.PressControl();
                    break;
                default:
                    MouseMover.Wiggle(_settings.PixelDistance);
                    break;
            }
        }
    }

    private void BatteryCheckTimer_Tick(object? sender, EventArgs e)
    {
        CheckBatteryStatus();
    }

    private void CheckBatteryStatus()
    {
        if (!_settings.PauseOnBattery)
        {
            if (_pausedDueToBattery)
            {
                _pausedDueToBattery = false;
                UpdateTrayIcon();
            }
            return;
        }

        var powerStatus = SystemInformation.PowerStatus;
        var isOnBattery = powerStatus.PowerLineStatus == PowerLineStatus.Offline;

        if (isOnBattery && !_pausedDueToBattery)
        {
            _pausedDueToBattery = true;
            MouseMover.AllowSleep();
            UpdateTrayIcon();
        }
        else if (!isOnBattery && _pausedDueToBattery)
        {
            _pausedDueToBattery = false;
            UpdateTrayIcon();
        }
    }

    private void ToggleEnabled()
    {
        _enabled = !_enabled;

        if (_enabled)
        {
            _timer.Start();
        }
        else
        {
            _timer.Stop();
            MouseMover.AllowSleep();
        }

        UpdateTrayIcon();
        UpdateMenuChecked();
    }

    private void SetInterval(int seconds)
    {
        _settings.IntervalSeconds = seconds;
        _timer.Interval = seconds * 1000;
        UpdateIntervalMenu();
    }

    private void SetPattern(WigglePattern pattern)
    {
        _settings.Pattern = pattern;
        UpdatePatternMenu();
    }

    private void TogglePauseOnBattery()
    {
        _settings.PauseOnBattery = !_settings.PauseOnBattery;
        UpdateBatteryMenu();
        CheckBatteryStatus();
    }

    private void UpdateBatteryMenu()
    {
        if (_trayIcon.ContextMenuStrip?.Items["batteryItem"] is ToolStripMenuItem item)
        {
            item.Checked = _settings.PauseOnBattery;
        }
    }

    private void UpdateTrayIcon()
    {
        if (_pausedDueToBattery && _enabled)
        {
            _trayIcon.Icon = _batteryIcon;
            _trayIcon.Text = "Mouse Wiggler (Paused - On Battery)";
        }
        else if (_enabled)
        {
            _trayIcon.Icon = _activeIcon;
            _trayIcon.Text = "Mouse Wiggler (Active)";
        }
        else
        {
            _trayIcon.Icon = _inactiveIcon;
            _trayIcon.Text = "Mouse Wiggler (Paused)";
        }
    }

    private void UpdateMenuChecked()
    {
        if (_trayIcon.ContextMenuStrip?.Items["enableItem"] is ToolStripMenuItem item)
        {
            item.Checked = _enabled;
        }
    }

    private void UpdateIntervalMenu()
    {
        if (_trayIcon.ContextMenuStrip?.Items[2] is ToolStripMenuItem intervalMenu)
        {
            foreach (ToolStripMenuItem item in intervalMenu.DropDownItems)
            {
                var seconds = item.Text switch
                {
                    "10s" => 10,
                    "30s" => 30,
                    "60s" or "1m" => 60,
                    "2m" => 120,
                    "5m" => 300,
                    _ => 0
                };
                item.Checked = _settings.IntervalSeconds == seconds;
            }
        }
    }

    private void UpdatePatternMenu()
    {
        if (_trayIcon.ContextMenuStrip?.Items[3] is ToolStripMenuItem patternMenu)
        {
            for (var i = 0; i < patternMenu.DropDownItems.Count; i++)
            {
                if (patternMenu.DropDownItems[i] is ToolStripMenuItem item)
                    item.Checked = (int)_settings.Pattern == i;
            }
        }
    }

    private void Exit()
    {
        _timer.Stop();
        _batteryCheckTimer.Stop();
        MouseMover.AllowSleep();
        _trayIcon.Visible = false;
        _trayIcon.Dispose();
        Application.Exit();
    }
}
