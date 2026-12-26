using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace DisplayDimmer
{
    /// <summary>
    /// Click-through, non-activating topmost dimming overlay for a single monitor.
    /// Used as a reliable fallback when SetDeviceGammaRamp is rejected or when deep software dimming is needed.
    /// </summary>
    internal class DimmerOverlayWindow : Window
    {
        private NativeMethods.RECT _bounds;

        public DimmerOverlayWindow(NativeMethods.RECT bounds)
        {
            _bounds = bounds;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = new SolidColorBrush(Colors.Black);
            Opacity = 0.0;
            ShowInTaskbar = false;
            Topmost = true;
            IsHitTestVisible = false;
            Focusable = false;
            ShowActivated = false;
            ResizeMode = ResizeMode.NoResize;
            Left = -10000;
            Top = -10000;
            Width = 10;
            Height = 10;
        }

        public void UpdateBounds(NativeMethods.RECT bounds)
        {
            _bounds = bounds;
            if (IsVisible)
            {
                PositionWindow();
            }
        }

        public void SetDimming(double alpha, Color tint)
        {
            alpha = Math.Max(0.0, Math.Min(0.85, alpha));
            if (alpha <= 0.005)
            {
                if (IsVisible)
                {
                    Hide();
                }
                return;
            }

            SolidColorBrush brush = Background as SolidColorBrush;
            if (brush == null || brush.Color != tint)
            {
                Background = new SolidColorBrush(tint);
            }
            Opacity = alpha;

            if (!IsVisible)
            {
                Show();
                ApplyClickThroughStyle();
            }
            PositionWindow();
        }

        private void ApplyClickThroughStyle()
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero) return;
            int exStyle = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE);
            exStyle |= NativeMethods.WS_EX_TRANSPARENT
                     | NativeMethods.WS_EX_LAYERED
                     | NativeMethods.WS_EX_TOOLWINDOW
                     | NativeMethods.WS_EX_NOACTIVATE;
            NativeMethods.SetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE, exStyle);
        }

        private void PositionWindow()
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero) return;
            NativeMethods.SetWindowPos(
                hwnd,
                NativeMethods.HWND_TOPMOST,
                _bounds.Left,
                _bounds.Top,
                _bounds.Width,
                _bounds.Height,
                NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
        }
    }

    /// <summary>
    /// Manages per-monitor Gamma Ramp (for Color Temperature and Software Brightness/Contrast)
    /// plus click-through overlay fallback.
    /// </summary>
    internal class GammaOverlayManager : IDisposable
    {
        private readonly object _rampLock = new object();
        private readonly Dictionary<string, NativeMethods.RAMP> _originalRamps = new Dictionary<string, NativeMethods.RAMP>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, NativeMethods.RAMP> _appliedRamps = new Dictionary<string, NativeMethods.RAMP>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, DateTime> _lastRampReapplyUtc = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, DimmerOverlayWindow> _overlays = new Dictionary<string, DimmerOverlayWindow>(StringComparer.OrdinalIgnoreCase);

        public void CaptureOriginalRamp(string deviceName)
        {
            if (string.IsNullOrEmpty(deviceName) || _originalRamps.ContainsKey(deviceName))
                return;

            IntPtr hdc = NativeMethods.CreateDC("DISPLAY", deviceName, null, IntPtr.Zero);
            if (hdc == IntPtr.Zero) return;
            try
            {
                NativeMethods.RAMP ramp = CreateEmptyRamp();
                if (NativeMethods.GetDeviceGammaRamp(hdc, ref ramp))
                {
                    _originalRamps[deviceName] = ramp;
                }
            }
            finally
            {
                NativeMethods.DeleteDC(hdc);
            }
        }

        /// <summary>
        /// Applies color temperature (Kelvin 2700..9300, neutral 6500) and optional software brightness/contrast
        /// via SetDeviceGammaRamp, falling back to a click-through overlay if needed.
        /// </summary>
        public void ApplyVisualAdjustment(
            string deviceName,
            NativeMethods.RECT bounds,
            int temperatureKelvin,
            bool applySoftwareBrightness,
            int softwareBrightnessPercent,
            bool applySoftwareContrast,
            int softwareContrastPercent,
            bool useEnhancedOverlay)
        {
            ApplyVisualAdjustment(
                deviceName,
                bounds,
                temperatureKelvin,
                applySoftwareBrightness,
                softwareBrightnessPercent,
                applySoftwareContrast,
                softwareContrastPercent,
                useEnhancedOverlay,
                false);
        }

        public void ApplyVisualAdjustment(
            string deviceName,
            NativeMethods.RECT bounds,
            int temperatureKelvin,
            bool applySoftwareBrightness,
            int softwareBrightnessPercent,
            bool applySoftwareContrast,
            int softwareContrastPercent,
            bool useEnhancedOverlay,
            bool useOverlayForTemperature)
        {
            if (string.IsNullOrEmpty(deviceName)) return;

            CaptureOriginalRamp(deviceName);

            int lutTemp = useOverlayForTemperature ? 6500 : temperatureKelvin;
            double rMul, gMul, bMul;
            KelvinToRgbMultipliers(lutTemp, out rMul, out gMul, out bMul);

            double requestedBrightness = applySoftwareBrightness
                ? Math.Max(0.06, Math.Min(1.0, softwareBrightnessPercent / 100.0))
                : 1.0;

            double gammaBrightness = requestedBrightness;
            double overlayAlpha = 0.0;

            if (applySoftwareBrightness && useEnhancedOverlay && requestedBrightness < 0.45)
            {
                gammaBrightness = 0.45;
                overlayAlpha = 1.0 - (requestedBrightness / gammaBrightness);
            }
            else if (applySoftwareBrightness && !useEnhancedOverlay)
            {
                gammaBrightness = Math.Max(0.35, requestedBrightness);
                overlayAlpha = 0.0;
            }

            // Pass raw contrast percent (0..100, 50 = neutral) for true symmetric S-curve contrast around mid-gray (0.5)
            int effectiveContrast = applySoftwareContrast ? softwareContrastPercent : 50;

            bool isNeutral =
                Math.Abs(lutTemp - 6500) <= 50 &&
                !applySoftwareBrightness &&
                effectiveContrast == 50;

            bool gammaSucceeded = false;
            IntPtr hdc = NativeMethods.CreateDC("DISPLAY", deviceName, null, IntPtr.Zero);
            if (hdc != IntPtr.Zero)
            {
                try
                {
                    NativeMethods.RAMP ramp;
                    if (isNeutral && _originalRamps.ContainsKey(deviceName))
                    {
                        ramp = _originalRamps[deviceName];
                    }
                    else
                    {
                        ramp = BuildGammaRamp(rMul, gMul, bMul, gammaBrightness, effectiveContrast);
                    }
                    gammaSucceeded = NativeMethods.SetDeviceGammaRamp(hdc, ref ramp);
                    if (gammaSucceeded)
                    {
                        lock (_rampLock)
                        {
                            if (isNeutral)
                                _appliedRamps.Remove(deviceName);
                            else
                                _appliedRamps[deviceName] = ramp;
                        }
                    }
                }
                finally
                {
                    NativeMethods.DeleteDC(hdc);
                }
            }

            // If SetDeviceGammaRamp failed (or overlay temperature mode is enabled), apply tint via overlay
            Color overlayTint = Colors.Black;
            if ((!gammaSucceeded && useEnhancedOverlay) || (useOverlayForTemperature && Math.Abs(temperatureKelvin - 6500) > 150))
            {
                if (!gammaSucceeded && applySoftwareBrightness)
                {
                    overlayAlpha = 1.0 - requestedBrightness;
                }
                if (Math.Abs(temperatureKelvin - 6500) > 150)
                {
                    double strength = Math.Min(0.30, Math.Abs(temperatureKelvin - 6500) / 3800.0 * 0.28);
                    if (temperatureKelvin < 6500)
                    {
                        overlayTint = Color.FromRgb(255, 145, 35);
                    }
                    else
                    {
                        overlayTint = Color.FromRgb(80, 155, 255);
                    }
                    overlayAlpha = Math.Max(overlayAlpha, strength);
                }
            }

            UpdateOverlayOnUiThread(deviceName, bounds, overlayAlpha, overlayTint);
        }

        public void ResetDisplay(string deviceName, NativeMethods.RECT bounds)
        {
            if (string.IsNullOrEmpty(deviceName)) return;

            lock (_rampLock)
            {
                _appliedRamps.Remove(deviceName);
            }

            IntPtr hdc = NativeMethods.CreateDC("DISPLAY", deviceName, null, IntPtr.Zero);
            if (hdc != IntPtr.Zero)
            {
                try
                {
                    NativeMethods.RAMP ramp = _originalRamps.ContainsKey(deviceName)
                        ? _originalRamps[deviceName]
                        : BuildGammaRamp(1.0, 1.0, 1.0, 1.0, 50);
                    NativeMethods.SetDeviceGammaRamp(hdc, ref ramp);
                }
                finally
                {
                    NativeMethods.DeleteDC(hdc);
                }
            }

            UpdateOverlayOnUiThread(deviceName, bounds, 0.0, Colors.Black);
        }

        public void EnsureGammaRampsIntact()
        {
            List<KeyValuePair<string, NativeMethods.RAMP>> snapshot;
            lock (_rampLock)
            {
                if (_appliedRamps.Count == 0) return;
                snapshot = new List<KeyValuePair<string, NativeMethods.RAMP>>(_appliedRamps);
            }

            DateTime now = DateTime.UtcNow;
            foreach (KeyValuePair<string, NativeMethods.RAMP> kv in snapshot)
            {
                DateTime lastReapply;
                if (_lastRampReapplyUtc.TryGetValue(kv.Key, out lastReapply) &&
                    (now - lastReapply).TotalSeconds < 12.0)
                {
                    continue;
                }

                IntPtr hdc = NativeMethods.CreateDC("DISPLAY", kv.Key, null, IntPtr.Zero);
                if (hdc == IntPtr.Zero) continue;
                try
                {
                    NativeMethods.RAMP current = CreateEmptyRamp();
                    if (!NativeMethods.GetDeviceGammaRamp(hdc, ref current)) continue;
                    if (current.Red[255] == 0 && current.Green[255] == 0 && current.Blue[255] == 0) continue;

                    NativeMethods.RAMP expected = kv.Value;
                    // Only re-apply if Windows/DWM actually wiped the LUT by a large margin (>4096),
                    // preventing constant NVIDIA/DWM LUT reloads during toast notifications & MPO changes.
                    bool drifted =
                        Math.Abs(current.Red[128] - expected.Red[128]) > 3072 ||
                        Math.Abs(current.Green[128] - expected.Green[128]) > 3072 ||
                        Math.Abs(current.Blue[128] - expected.Blue[128]) > 3072 ||
                        Math.Abs(current.Red[255] - expected.Red[255]) > 3072 ||
                        Math.Abs(current.Blue[255] - expected.Blue[255]) > 3072;
                    if (drifted)
                    {
                        _lastRampReapplyUtc[kv.Key] = now;
                        // 1-LSB ping-pong forces Windows DWM to accept re-applying an identical LUT after Alt+Tab/toast resets.
                        if (expected.Red != null && expected.Red.Length > 255)
                        {
                            expected.Red[255] = (ushort)(expected.Red[255] ^ 1);
                            lock (_rampLock) { _appliedRamps[kv.Key] = expected; }
                        }
                        NativeMethods.SetDeviceGammaRamp(hdc, ref expected);
                    }
                }
                finally
                {
                    NativeMethods.DeleteDC(hdc);
                }
            }
        }

        private void UpdateOverlayOnUiThread(string deviceName, NativeMethods.RECT bounds, double alpha, Color tint)
        {
            Application app = Application.Current;
            if (app == null || app.Dispatcher == null) return;

            Action update = delegate
            {
                DimmerOverlayWindow overlay;
                if (!_overlays.TryGetValue(deviceName, out overlay))
                {
                    if (alpha <= 0.005) return;
                    overlay = new DimmerOverlayWindow(bounds);
                    _overlays[deviceName] = overlay;
                }
                overlay.UpdateBounds(bounds);
                overlay.SetDimming(alpha, tint);
            };

            if (app.Dispatcher.CheckAccess())
            {
                update();
            }
            else
            {
                app.Dispatcher.BeginInvoke(update);
            }
        }

        private static NativeMethods.RAMP CreateEmptyRamp()
        {
            NativeMethods.RAMP ramp = new NativeMethods.RAMP();
            ramp.Red = new ushort[256];
            ramp.Green = new ushort[256];
            ramp.Blue = new ushort[256];
            return ramp;
        }

        private static NativeMethods.RAMP BuildGammaRamp(
            double rMul,
            double gMul,
            double bMul,
            double brightness,
            int contrastPercent)
        {
            NativeMethods.RAMP ramp = CreateEmptyRamp();
            double t = Math.Max(-1.0, Math.Min(1.0, (contrastPercent - 50) / 50.0));

            for (int i = 0; i < 256; i++)
            {
                double x = i / 255.0;
                double contrasted;

                if (Math.Abs(t) < 0.001)
                {
                    contrasted = x;
                }
                else if (t > 0.0)
                {
                    // True S-curve contrast: deepens shadows and lifts highlights symmetrically around 0.5
                    // without shifting average luminance; strictly monotonic for GPU driver acceptance.
                    double k = 1.0 + (t * 2.2);
                    if (x < 0.5)
                    {
                        contrasted = 0.5 * Math.Pow(2.0 * x, k);
                    }
                    else
                    {
                        contrasted = 1.0 - (0.5 * Math.Pow(2.0 * (1.0 - x), k));
                    }
                }
                else
                {
                    // Reduced contrast: compresses shadows and highlights symmetrically toward mid-gray (0.5)
                    // while keeping >= 45% dynamic range so Windows SetDeviceGammaRamp always accepts it.
                    double slope = 1.0 + (t * 0.55);
                    contrasted = 0.5 + ((x - 0.5) * slope);
                }

                contrasted = Math.Max(0.0, Math.Min(1.0, contrasted));
                double val = contrasted * brightness;

                double r = Math.Max(0.0, Math.Min(1.0, val * rMul));
                double g = Math.Max(0.0, Math.Min(1.0, val * gMul));
                double b = Math.Max(0.0, Math.Min(1.0, val * bMul));

                ramp.Red[i] = (ushort)Math.Round(r * 65535.0);
                ramp.Green[i] = (ushort)Math.Round(g * 65535.0);
                ramp.Blue[i] = (ushort)Math.Round(b * 65535.0);
            }
            return ramp;
        }

        /// <summary>
        /// Computes perceptual RGB multipliers from color temperature in Kelvin (2700K - 9300K),
        /// normalized so 6500K returns exact (1.0, 1.0, 1.0).
        /// </summary>
        public static void KelvinToRgbMultipliers(int kelvin, out double r, out double g, out double b)
        {
            if (Math.Abs(kelvin - 6500) <= 50)
            {
                r = 1.0;
                g = 1.0;
                b = 1.0;
                return;
            }

            double temp = Math.Max(1500, Math.Min(12000, kelvin)) / 100.0;
            double red, green, blue;

            if (temp <= 66.0)
            {
                red = 255.0;
                green = 99.4708025861 * Math.Log(temp) - 161.1195681661;
                if (temp <= 19.0)
                {
                    blue = 0.0;
                }
                else
                {
                    blue = 138.5177312231 * Math.Log(temp - 10.0) - 305.0447927307;
                }
            }
            else
            {
                red = 329.698727446 * Math.Pow(temp - 60.0, -0.1332047592);
                green = 288.1221695283 * Math.Pow(temp - 60.0, -0.0755148492);
                blue = 255.0;
            }

            r = Math.Max(0.25, Math.Min(1.0, red / 255.0));
            g = Math.Max(0.25, Math.Min(1.0, green / 255.0));
            b = Math.Max(0.20, Math.Min(1.0, blue / 255.0));

            // Normalize relative to 6500K reference so 6500K is neutral (1,1,1)
            double maxChannel = Math.Max(r, Math.Max(g, b));
            if (maxChannel > 0.0)
            {
                r /= maxChannel;
                g /= maxChannel;
                b /= maxChannel;
            }
        }

        public void Dispose()
        {
            // Restore original gamma ramps on clean exit only if modified
            foreach (KeyValuePair<string, NativeMethods.RAMP> kv in _originalRamps)
            {
                IntPtr hdc = NativeMethods.CreateDC("DISPLAY", kv.Key, null, IntPtr.Zero);
                if (hdc != IntPtr.Zero)
                {
                    try
                    {
                        NativeMethods.RAMP r = kv.Value;
                        NativeMethods.SetDeviceGammaRamp(hdc, ref r);
                    }
                    finally
                    {
                        NativeMethods.DeleteDC(hdc);
                    }
                }
            }

            Application app = Application.Current;
            if (app != null && app.Dispatcher != null)
            {
                Action closeAll = delegate
                {
                    foreach (DimmerOverlayWindow w in _overlays.Values)
                    {
                        try { w.Close(); } catch { }
                    }
                    _overlays.Clear();
                };

                if (app.Dispatcher.CheckAccess()) closeAll();
                else app.Dispatcher.Invoke(closeAll);
            }
        }
    }
}
