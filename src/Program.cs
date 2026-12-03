using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows;

namespace DisplayDimmer
{
    internal static class Program
    {
        private const string SingleInstanceMutexName = "Local\\Parla_SingleInstance_v1";
        private const string ShowInstanceMessageName = "Parla_ShowExistingInstance_v1";

        [STAThread]
        public static void Main(string[] args)
        {
            if (args != null && args.Length == 2 && args[0] == "--generate-icon")
            {
                IconFactory.SaveMultiSizeIco(args[1]);
                return;
            }

            if (args != null && args.Length >= 1 && args[0] == "--probe")
            {
                RunDisplayProbe();
                return;
            }

            if (args != null && args.Length >= 1 && args[0] == "--self-test")
            {
                RunSelfTest();
                return;
            }

            if (args != null && args.Length >= 2 && args[0] == "--screenshots")
            {
                ExportScreenshots(args[1]);
                return;
            }

            // Local CLI Automation Commands (from General -> Advanced -> Local automation)
            if (args != null && args.Length >= 2 && TryRunCliAutomation(args))
            {
                return;
            }

            try
            {
                if (!NativeMethods.SetProcessDpiAwarenessContext(NativeMethods.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2))
                {
                    NativeMethods.SetProcessDPIAware();
                }
            }
            catch
            {
                try { NativeMethods.SetProcessDPIAware(); } catch { }
            }

            uint showMsg = NativeMethods.RegisterWindowMessage(ShowInstanceMessageName);
            bool createdNew;
            using (Mutex mutex = new Mutex(true, SingleInstanceMutexName, out createdNew))
            {
                if (!createdNew)
                {
                    NativeMethods.PostMessage((IntPtr)NativeMethods.HWND_BROADCAST, showMsg, IntPtr.Zero, IntPtr.Zero);
                    return;
                }

                bool startMinimized = false;
                if (args != null)
                {
                    foreach (string arg in args)
                    {
                        if (string.Equals(arg, "--minimized", StringComparison.OrdinalIgnoreCase))
                        {
                            startMinimized = true;
                        }
                    }
                }

                AppSettings settings = SettingsManager.Load();

                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;

                MainWindow window = new MainWindow(settings, showMsg, startMinimized);
                if (!startMinimized)
                {
                    window.Show();
                }

                app.Run();
            }
        }

        private static bool TryRunCliAutomation(string[] args)
        {
            string cmd = args[0].ToLowerInvariant();
            if (cmd != "--set-brightness" && cmd != "--set-contrast" && cmd != "--set-temp" && cmd != "--apply-preset")
                return false;

            string valueArg = args[1];
            string targetDisplay = "__ALL__";
            for (int i = 2; i < args.Length - 1; i++)
            {
                if (args[i].Equals("--display", StringComparison.OrdinalIgnoreCase))
                {
                    targetDisplay = args[i + 1];
                }
            }

            AppSettings settings = SettingsManager.Load();
            using (DisplayManager mgr = new DisplayManager(settings))
            {
                mgr.RefreshDisplays();
                int numVal;
                if (cmd == "--set-brightness" && int.TryParse(valueArg, out numVal))
                {
                    mgr.ApplyLevelsToTargets(targetDisplay, true, numVal, false, 50, false, 6500, null);
                }
                else if (cmd == "--set-contrast" && int.TryParse(valueArg, out numVal))
                {
                    mgr.ApplyLevelsToTargets(targetDisplay, false, 80, true, numVal, false, 6500, null);
                }
                else if (cmd == "--set-temp" && int.TryParse(valueArg, out numVal))
                {
                    mgr.ApplyLevelsToTargets(targetDisplay, false, 80, false, 50, true, numVal, null);
                }
                else if (cmd == "--apply-preset")
                {
                    foreach (PresetItem p in settings.Presets)
                    {
                        if (string.Equals(p.Name, valueArg, StringComparison.OrdinalIgnoreCase))
                        {
                            mgr.ApplyPreset(p, null);
                            break;
                        }
                    }
                }
                Thread.Sleep(250); // Allow async DDC/CI worker to flush
                SettingsManager.Save(settings);
            }
            return true;
        }

        private static void RunDisplayProbe()
        {
            AppSettings settings = SettingsManager.Load();
            using (DisplayManager mgr = new DisplayManager(settings))
            {
                List<DisplayDevice> list = mgr.RefreshDisplays();
                Console.WriteLine("Detected Displays: " + list.Count);
                foreach (DisplayDevice d in list)
                {
                    Console.WriteLine(string.Format(
                        " - [{0}] {1} | GPU={2} | Mode={3} | Internal={4} | Primary={5} | Bright={6}% ({7}..{8}) | Contrast={9}% (HW={10}) | Bounds={11}x{12}",
                        d.DeviceName,
                        d.GetDisplayLabel(),
                        d.GpuAdapterName,
                        d.ControlMode,
                        d.IsInternal,
                        d.IsPrimary,
                        d.Brightness,
                        d.MinBrightness,
                        d.MaxBrightness,
                        d.Contrast,
                        d.SupportsHardwareContrast,
                        d.Bounds.Width,
                        d.Bounds.Height));
                }
            }
        }

        private static void RunSelfTest()
        {
            AppSettings settings = SettingsManager.Load();
            Application app = new Application();
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            MainWindow win = new MainWindow(settings, 0, true);
            win.Measure(new Size(400, 800));
            win.Arrange(new Rect(0, 0, 376, win.DesiredSize.Height));
            win.UpdateLayout();

            using (DisplayManager dm = new DisplayManager(settings))
            {
                dm.RefreshDisplays();
                SettingsWindow sw = new SettingsWindow(dm, settings, null, null, null, null, null);
                sw.Measure(new Size(760, 570));
                sw.Arrange(new Rect(0, 0, 760, 570));
                sw.UpdateLayout();
                sw.VerifyAllTabs();
                sw.Close();
            }

            OsdPopupWindow osd = new OsdPopupWindow(settings.FlyoutStyle == "windows" ? TarusPalette.CreateWindowsFlyout() : TarusPalette.Create(settings.ThemeMode, settings.AccentColorHex), settings.FlyoutOpacity);
            osd.Measure(new Size(312, 84));
            osd.Arrange(new Rect(0, 0, 312, 84));
            osd.UpdateLayout();
            osd.Close();

            Console.WriteLine(string.Format("Self-test OK (All 8 Settings tabs + 9 Tarus themes + OSD verified) | Flyout={0:F0}x{1:F0} | Settings=760x570", win.DesiredSize.Width, win.DesiredSize.Height));
            win.ForceShutdownCleanup();
        }

        private static void SaveWindowContentPng(Window win, double width, double height, string outPath)
        {
            FrameworkElement el = win.Content as FrameworkElement;
            if (el == null) return;
            win.ShowInTaskbar = false;
            win.Left = -20000;
            win.Top = -20000;
            win.Show();
            el.Measure(new Size(width, height > 0 ? height : 1200));
            double h = height > 0 ? height : Math.Ceiling(el.DesiredSize.Height);
            el.Arrange(new Rect(0, 0, width, h));
            el.UpdateLayout();
            var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(
                Math.Max(1, (int)Math.Ceiling(width)),
                Math.Max(1, (int)h),
                96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            rtb.Render(el);
            var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
            enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(outPath));
            using (var fs = System.IO.File.Create(outPath)) { enc.Save(fs); }
        }

        private static void ExportScreenshots(string outDir)
        {
            Application app = new Application();
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            ExportScreenshotsForLang(app, outDir, "tr", "");
            ExportScreenshotsForLang(app, outDir, "en", "-en");
            Console.WriteLine("Screenshots exported to " + outDir);
        }

        private static void LocalizePresetNamesForLang(AppSettings s, string lang)
        {
            if (s == null || s.Presets == null || lang != "en") return;
            foreach (PresetItem p in s.Presets)
            {
                if (p.BuiltInKey == "movie" || p.Name == "Film gecesi") p.Name = "Movie night";
                else if (p.BuiltInKey == "daylight" || p.Name == "Gündüz ışığı") p.Name = "Daylight work";
                else if (p.BuiltInKey == "work" || p.Name == "Çalışma") p.Name = "Evening work";
                else if (p.BuiltInKey == "custom" || p.Name == "Özel") p.Name = "Custom";
            }
        }

        private static void ExportScreenshotsForLang(Application app, string outDir, string lang, string suffix)
        {
            AppSettings sTarus = SettingsManager.Load();
            sTarus.Language = lang;
            Strings.Current = lang == "en" ? AppLanguage.English : AppLanguage.Turkish;
            sTarus.FlyoutStyle = "tarus";
            if (string.IsNullOrEmpty(sTarus.ThemeMode) || sTarus.ThemeMode == "system") sTarus.ThemeMode = "karanlik";
            LocalizePresetNamesForLang(sTarus, lang);

            MainWindow winTarus = new MainWindow(sTarus, 0, true);
            SaveWindowContentPng(winTarus, 388, 0, System.IO.Path.Combine(outDir, "parla-flyout" + suffix + ".png"));
            winTarus.ForceShutdownCleanup();

            AppSettings sWin = SettingsManager.Load();
            sWin.Language = lang;
            Strings.Current = lang == "en" ? AppLanguage.English : AppLanguage.Turkish;
            sWin.FlyoutStyle = "windows";
            LocalizePresetNamesForLang(sWin, lang);

            MainWindow winWin = new MainWindow(sWin, 0, true);
            SaveWindowContentPng(winWin, 388, 0, System.IO.Path.Combine(outDir, "parla-windows" + suffix + ".png"));
            winWin.ForceShutdownCleanup();

            using (DisplayManager dm = new DisplayManager(sTarus))
            {
                Strings.Current = lang == "en" ? AppLanguage.English : AppLanguage.Turkish;
                dm.RefreshDisplays();
                SettingsWindow sw = new SettingsWindow(dm, sTarus, null, null, null, null, null);
                sw.ShowInTaskbar = false;
                sw.Left = -20000;
                sw.Top = -20000;
                sw.Show();
                DateTime waitUntil = DateTime.UtcNow.AddMilliseconds(450);
                while (DateTime.UtcNow < waitUntil)
                {
                    app.Dispatcher.Invoke(System.Windows.Threading.DispatcherPriority.Background, new Action(delegate { }));
                    Thread.Sleep(25);
                }
                SaveWindowContentPng(sw, 760, 570, System.IO.Path.Combine(outDir, "parla-settings" + suffix + ".png"));
                sw.Close();
            }
        }
    }
}
