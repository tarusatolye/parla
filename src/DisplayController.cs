using System;
using System.Collections.Generic;
using System.Management;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;

namespace DisplayDimmer
{
    internal enum DisplayControlMode
    {
        DdcCi,
        Wmi,
        Software
    }

    internal class DisplayDevice : IDisposable
    {
        public readonly object HandleLock = new object();
        private bool _handleDisposed = false;

        public string DeviceName { get; set; } // e.g. \\.\DISPLAY4
        public string PnpHardwareId { get; set; } // e.g. BOE08BE or PHLC347
        public int DisplayNumber { get; set; } // e.g. 4
        public string FriendlyName { get; set; } // e.g. 34M2C3500L
        public string CustomName { get; set; }
        public string GpuAdapterName { get; set; } // e.g. NVIDIA GeForce GTX 1650 Ti
        public bool IsPrimary { get; set; }
        public bool IsInternal { get; set; }
        public bool IsEnabled { get; set; }
        public NativeMethods.RECT Bounds { get; set; }

        public DisplayControlMode ControlMode { get; set; }
        public bool HardwareDdcSupported { get; set; }
        public IntPtr PhysicalMonitorHandle { get; set; }

        public bool SupportsHardwareBrightness { get; set; }
        public bool UseVcpBrightness { get; set; }
        public uint MinBrightness { get; set; }
        public uint MaxBrightness { get; set; }

        public bool SupportsHardwareContrast { get; set; }
        public bool UseVcpContrast { get; set; }
        public uint MinContrast { get; set; }
        public uint MaxContrast { get; set; }

        public bool SupportsInputSwitching { get; set; }
        public uint CurrentInputCode { get; set; }
        public uint PreviousInputCode { get; set; }
        public List<uint> SupportedInputCodes { get; set; }

        public int Brightness { get; set; } // 0..100
        public int InitialBrightness { get; set; }
        public int Contrast { get; set; } // 0..100
        public int InitialContrast { get; set; }
        public int Temperature { get; set; } // 2700..10300 (6500 = Neutral, exact 50% midpoint)

        // Pending values for coalesced async hardware writes (accessed via Interlocked)
        public int PendingBrightness = -1;
        public int PendingContrast = -1;
        public int PendingTemperature = -1;
        public bool WasSubDimmed { get; set; }

        public DisplayDevice()
        {
            IsEnabled = true;
            Brightness = 80;
            InitialBrightness = 80;
            Contrast = 50;
            InitialContrast = 50;
            Temperature = 6500;
            MaxBrightness = 100;
            MaxContrast = 100;
            GpuAdapterName = "";
            CustomName = "";
            PnpHardwareId = "";
            SupportedInputCodes = new List<uint>();
        }

        public string GetDisplayLabel()
        {
            if (!string.IsNullOrEmpty(CustomName))
            {
                return CustomName;
            }
            string prefix = Strings.Get("DisplayPrefix");
            string name = FriendlyName;
            if (string.IsNullOrEmpty(name))
            {
                name = IsInternal ? Strings.Get("InternalDisplay") : Strings.Get("ExternalDisplay");
            }
            return string.Format("{0} {1} ({2})", prefix, DisplayNumber, name);
        }

        public string GetModeBadge()
        {
            switch (ControlMode)
            {
                case DisplayControlMode.DdcCi: return Strings.Get("BadgeDdc");
                case DisplayControlMode.Wmi: return Strings.Get("BadgeWmi");
                default: return Strings.Get("BadgeSoftware");
            }
        }

        public string GetModeDescription()
        {
            switch (ControlMode)
            {
                case DisplayControlMode.DdcCi: return Strings.Get("ModeDdc");
                case DisplayControlMode.Wmi: return Strings.Get("ModeWmi");
                default: return Strings.Get("ModeSoftware");
            }
        }

        public bool IsHandleDisposed
        {
            get
            {
                lock (HandleLock) { return _handleDisposed; }
            }
        }

        public void Dispose()
        {
            lock (HandleLock)
            {
                _handleDisposed = true;
                if (PhysicalMonitorHandle != IntPtr.Zero)
                {
                    try
                    {
                        NativeMethods.DestroyPhysicalMonitor(PhysicalMonitorHandle);
                    }
                    catch
                    {
                    }
                    PhysicalMonitorHandle = IntPtr.Zero;
                }
            }
        }
    }

    internal class DisplayManager : IDisposable
    {
        private readonly object _lock = new object();
        private readonly List<DisplayDevice> _displays = new List<DisplayDevice>();
        private readonly GammaOverlayManager _gammaManager = new GammaOverlayManager();
        private readonly AutoResetEvent _workSignal = new AutoResetEvent(false);
        private readonly Thread _workerThread;
        private volatile bool _disposed = false;
        private AppSettings _settings;

        public DisplayManager(AppSettings settings)
        {
            _settings = settings ?? new AppSettings();
            _workerThread = new Thread(WorkerLoop);
            _workerThread.IsBackground = true;
            _workerThread.Name = "Parla-HardwareWorker";
            _workerThread.Start();
        }

        public void UpdateSettings(AppSettings settings)
        {
            _settings = settings ?? new AppSettings();
        }

        public List<DisplayDevice> GetDisplaysSnapshot()
        {
            lock (_lock)
            {
                return new List<DisplayDevice>(_displays);
            }
        }

        public List<DisplayDevice> GetEnabledDisplaysSnapshot()
        {
            List<DisplayDevice> result = new List<DisplayDevice>();
            lock (_lock)
            {
                foreach (DisplayDevice d in _displays)
                {
                    if (d.IsEnabled) result.Add(d);
                }
            }
            return result;
        }

        public bool SyncExternalBrightnessChanges()
        {
            List<WmiBrightnessEntry> wmiEntries = QueryWmiBrightnessEntries();
            if (wmiEntries == null || wmiEntries.Count == 0) return false;

            bool changed = false;
            lock (_lock)
            {
                foreach (DisplayDevice d in _displays)
                {
                    if (!d.IsEnabled || d.ControlMode != DisplayControlMode.Wmi) continue;
                    if (Interlocked.CompareExchange(ref d.PendingBrightness, -1, -1) >= 0) continue;

                    WmiBrightnessEntry matched = null;
                    foreach (WmiBrightnessEntry e in wmiEntries)
                    {
                        if (!e.Active) continue;
                        if (!string.IsNullOrEmpty(d.PnpHardwareId) &&
                            string.Equals(e.PnpHardwareId, d.PnpHardwareId, StringComparison.OrdinalIgnoreCase))
                        {
                            matched = e;
                            break;
                        }
                        if (matched == null && d.IsInternal) matched = e;
                    }

                    if (matched != null)
                    {
                        int clamped = Math.Max(0, Math.Min(100, matched.CurrentBrightness));
                        if (d.Brightness != clamped)
                        {
                            d.Brightness = clamped;
                            changed = true;
                        }
                    }
                }
            }
            return changed;
        }

        public List<DisplayDevice> ResolveTargets(string targetDisplay, DisplayDevice selectedFallback)
        {
            List<DisplayDevice> targets = new List<DisplayDevice>();
            if (string.IsNullOrEmpty(targetDisplay) || targetDisplay == "__ALL__")
            {
                return GetEnabledDisplaysSnapshot();
            }
            if (targetDisplay == "__SELECTED__")
            {
                if (selectedFallback != null && selectedFallback.IsEnabled)
                {
                    targets.Add(selectedFallback);
                    return targets;
                }
                return GetEnabledDisplaysSnapshot();
            }

            foreach (DisplayDevice d in GetEnabledDisplaysSnapshot())
            {
                if (string.Equals(d.DeviceName, targetDisplay, StringComparison.OrdinalIgnoreCase))
                {
                    targets.Add(d);
                    break;
                }
            }
            return targets;
        }

        public List<DisplayDevice> RefreshDisplays()
        {
            Dictionary<string, EdidTargetInfo> edidMap = QueryEdidInfo();
            Dictionary<string, string> gpuMap = QueryGpuAdapterNames();
            Dictionary<string, string> pnpMap = QueryMonitorHardwareIds();
            HashSet<string> wmiInternalTokens = QueryWmiInternalPnpTokens();
            List<WmiBrightnessEntry> wmiEntries = QueryWmiBrightnessEntries();

            List<DisplayDevice> discovered = new List<DisplayDevice>();

            NativeMethods.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero,
                delegate(IntPtr hMonitor, IntPtr hdcMonitor, ref NativeMethods.RECT lprcMonitor, IntPtr dwData)
                {
                    NativeMethods.MONITORINFOEX mi = new NativeMethods.MONITORINFOEX();
                    mi.cbSize = Marshal.SizeOf(typeof(NativeMethods.MONITORINFOEX));
                    if (!NativeMethods.GetMonitorInfo(hMonitor, ref mi))
                    {
                        return true;
                    }

                    DisplayDevice dev = new DisplayDevice();
                    dev.DeviceName = mi.szDevice;
                    dev.DisplayNumber = ExtractDisplayNumber(mi.szDevice, discovered.Count + 1);
                    dev.IsPrimary = (mi.dwFlags & NativeMethods.MONITORINFOF_PRIMARY) != 0;
                    dev.Bounds = mi.rcMonitor;

                    string gpuName;
                    if (gpuMap.TryGetValue(mi.szDevice, out gpuName))
                    {
                        dev.GpuAdapterName = gpuName;
                    }

                    string fallbackPnp;
                    if (pnpMap.TryGetValue(mi.szDevice, out fallbackPnp))
                    {
                        dev.PnpHardwareId = fallbackPnp;
                    }

                    EdidTargetInfo edid;
                    if (edidMap.TryGetValue(mi.szDevice, out edid))
                    {
                        dev.FriendlyName = edid.FriendlyName;
                        dev.IsInternal = edid.IsInternal;
                        if (!string.IsNullOrEmpty(edid.PnpHardwareId))
                        {
                            dev.PnpHardwareId = edid.PnpHardwareId;
                        }
                    }
                    else
                    {
                        dev.FriendlyName = TryGetDeviceStringFallback(mi.szDevice);
                        if (!string.IsNullOrEmpty(dev.PnpHardwareId) && wmiInternalTokens.Contains(dev.PnpHardwareId))
                        {
                            dev.IsInternal = true;
                        }
                    }

                    int? wmiBrightness = FindWmiBrightnessForDevice(dev, wmiEntries, wmiInternalTokens);

                    DisplayProfileConfig profile = _settings != null
                        ? _settings.GetOrCreateDisplayProfile(mi.szDevice)
                        : new DisplayProfileConfig { DeviceName = mi.szDevice };

                    dev.IsEnabled = profile.Enabled;
                    dev.CustomName = profile.CustomName ?? "";

                    DisplayDevice existing = FindExistingByDeviceName(mi.szDevice);
                    if (existing != null)
                    {
                        dev.Temperature = existing.Temperature;
                    }

                    InitializeControlMode(dev, hMonitor, wmiBrightness, existing, profile);
                    _gammaManager.CaptureOriginalRamp(dev.DeviceName);

                    discovered.Add(dev);
                    return true;
                }, IntPtr.Zero);

            discovered.Sort(delegate(DisplayDevice a, DisplayDevice b)
            {
                return a.DisplayNumber.CompareTo(b.DisplayNumber);
            });

            lock (_lock)
            {
                foreach (DisplayDevice old in _displays)
                {
                    old.Dispose();
                }
                _displays.Clear();
                _displays.AddRange(discovered);
            }

            return new List<DisplayDevice>(discovered);
        }

        private DisplayDevice FindExistingByDeviceName(string deviceName)
        {
            lock (_lock)
            {
                foreach (DisplayDevice d in _displays)
                {
                    if (string.Equals(d.DeviceName, deviceName, StringComparison.OrdinalIgnoreCase))
                    {
                        return d;
                    }
                }
            }
            return null;
        }

        private void InitializeControlMode(
            DisplayDevice dev,
            IntPtr hMonitor,
            int? wmiBrightness,
            DisplayDevice previous,
            DisplayProfileConfig profile)
        {
            bool allowHardware = profile == null || profile.UseHardwareDdcCi;

            // Probe internal WMI capability
            if (dev.IsInternal && wmiBrightness.HasValue)
            {
                dev.HardwareDdcSupported = true;
                if (allowHardware)
                {
                    dev.ControlMode = DisplayControlMode.Wmi;
                    dev.SupportsHardwareBrightness = true;
                    dev.Brightness = wmiBrightness.Value;
                    dev.InitialBrightness = wmiBrightness.Value;
                    dev.Contrast = previous != null ? previous.Contrast : 50;
                    dev.InitialContrast = 50;
                    return;
                }
            }

            // Probe DDC/CI via dxva2.dll (with one short retry if external monitor I2C bus is busy)
            int maxAttempts = dev.IsInternal ? 1 : 2;
            for (int attempt = 0; attempt < maxAttempts; attempt++)
            {
                if (attempt > 0) Thread.Sleep(55);

                uint count = 0;
                if (NativeMethods.GetNumberOfPhysicalMonitorsFromHMONITOR(hMonitor, out count) && count > 0)
                {
                    NativeMethods.PHYSICAL_MONITOR[] physMonitors = new NativeMethods.PHYSICAL_MONITOR[count];
                    if (NativeMethods.GetPhysicalMonitorsFromHMONITOR(hMonitor, count, physMonitors))
                    {
                        IntPtr hPhys = physMonitors[0].hPhysicalMonitor;
                        for (int i = 1; i < physMonitors.Length; i++)
                        {
                            NativeMethods.DestroyPhysicalMonitor(physMonitors[i].hPhysicalMonitor);
                        }

                        if (string.IsNullOrEmpty(dev.FriendlyName) && !string.IsNullOrEmpty(physMonitors[0].szPhysicalMonitorDescription))
                        {
                            string desc = physMonitors[0].szPhysicalMonitorDescription.Trim();
                            if (!desc.Equals("Generic PnP Monitor", StringComparison.OrdinalIgnoreCase))
                            {
                                dev.FriendlyName = desc;
                            }
                        }

                        uint minB, curB, maxB;
                        bool hasBright = false;
                        if (NativeMethods.GetMonitorBrightness(hPhys, out minB, out curB, out maxB) && maxB > minB)
                        {
                            dev.HardwareDdcSupported = true;
                            dev.SupportsHardwareBrightness = true;
                            dev.UseVcpBrightness = false;
                            dev.MinBrightness = minB;
                            dev.MaxBrightness = maxB;
                            dev.Brightness = ToPercent(curB, minB, maxB);
                            dev.InitialBrightness = dev.Brightness;
                            hasBright = true;
                        }
                        else
                        {
                            uint pvct, curVcp, maxVcp;
                            if (NativeMethods.GetVCPFeatureAndVCPFeatureReply(hPhys, NativeMethods.VCP_BRIGHTNESS, out pvct, out curVcp, out maxVcp) && maxVcp > 0)
                            {
                                dev.HardwareDdcSupported = true;
                                dev.SupportsHardwareBrightness = true;
                                dev.UseVcpBrightness = true;
                                dev.MinBrightness = 0;
                                dev.MaxBrightness = maxVcp;
                                dev.Brightness = ToPercent(curVcp, 0, maxVcp);
                                dev.InitialBrightness = dev.Brightness;
                                hasBright = true;
                            }
                        }

                        // Keep Contrast in symmetric S-curve Gamma Ramp mode (50% = Neutral) so it adjusts
                        // true visual contrast instead of monitor hardware gain/luminance (DDC/CI 0x12).
                        dev.SupportsHardwareContrast = false;
                        dev.Contrast = previous != null ? previous.Contrast : 50;
                        dev.InitialContrast = 50;

                        ProbeInputCapabilities(dev, hPhys, previous);

                        if (hasBright && allowHardware)
                        {
                            dev.ControlMode = DisplayControlMode.DdcCi;
                            dev.PhysicalMonitorHandle = hPhys;
                            return;
                        }
                        else
                        {
                            NativeMethods.DestroyPhysicalMonitor(hPhys);
                            if (hasBright)
                            {
                                // Hardware DDC/CI is supported, user chose Software mode explicitly
                                break;
                            }
                        }
                    }
                }
            }

            // External displays must NEVER fall back to WMI (WMI only controls internal laptop panels).
            dev.ControlMode = DisplayControlMode.Software;
            dev.SupportsHardwareBrightness = false;
            dev.SupportsHardwareContrast = false;
            dev.Brightness = previous != null ? previous.Brightness : 100;
            dev.InitialBrightness = 100;
            dev.Contrast = previous != null ? previous.Contrast : 50;
            dev.InitialContrast = 50;
        }

        public void SetBrightness(DisplayDevice dev, int percent)
        {
            if (dev == null || !dev.IsEnabled) return;
            int minAllowed = (dev.ControlMode == DisplayControlMode.Software && _settings != null && _settings.ExtraSoftwareDimmingProtection)
                ? 15 : 0;
            percent = Math.Max(minAllowed, Math.Min(100, percent));
            dev.Brightness = percent;
            Interlocked.Exchange(ref dev.PendingBrightness, percent);
            if (_settings != null)
            {
                DisplayProfileConfig p = _settings.GetOrCreateDisplayProfile(dev.DeviceName);
                if (p != null) p.SavedBrightness = percent;
            }
            _workSignal.Set();
        }

        public void SetContrast(DisplayDevice dev, int percent)
        {
            if (dev == null || !dev.IsEnabled) return;
            percent = Math.Max(0, Math.Min(100, percent));
            dev.Contrast = percent;
            Interlocked.Exchange(ref dev.PendingContrast, percent);
            if (_settings != null)
            {
                DisplayProfileConfig p = _settings.GetOrCreateDisplayProfile(dev.DeviceName);
                if (p != null) p.SavedContrast = percent;
            }
            _workSignal.Set();
        }

        public void SetTemperature(DisplayDevice dev, int kelvin)
        {
            if (dev == null || !dev.IsEnabled) return;
            kelvin = Math.Max(2700, Math.Min(10300, kelvin));
            dev.Temperature = kelvin;
            Interlocked.Exchange(ref dev.PendingTemperature, kelvin);
            if (_settings != null)
            {
                DisplayProfileConfig p = _settings.GetOrCreateDisplayProfile(dev.DeviceName);
                if (p != null) p.SavedTemperature = kelvin;
            }
            _workSignal.Set();
        }

        public void ApplyLevelsToTargets(
            string targetDisplay,
            bool applyBrightness, int brightness,
            bool applyContrast, int contrast,
            bool applyTemp, int temperature,
            DisplayDevice selectedFallback)
        {
            List<DisplayDevice> targets = ResolveTargets(targetDisplay, selectedFallback);
            foreach (DisplayDevice d in targets)
            {
                if (applyBrightness) SetBrightness(d, brightness);
                if (applyContrast) SetContrast(d, contrast);
                if (applyTemp) SetTemperature(d, temperature);
            }
        }

        public void ApplyPreset(PresetItem preset, DisplayDevice selectedFallback)
        {
            if (preset == null) return;
            ApplyLevelsToTargets(
                preset.TargetDisplay,
                preset.ApplyBrightness, preset.Brightness,
                preset.ApplyContrast, preset.Contrast,
                preset.ApplyTemperature, preset.Temperature,
                selectedFallback);
        }

        public void ReapplySavedLevels()
        {
            ReapplySavedLevels(false);
        }

        public void EnsureVisualAdjustmentsIntact()
        {
            _gammaManager.EnsureGammaRampsIntact();
        }

        public void ReapplySavedLevels(bool forceOnTopologyChange)
        {
            if (_settings == null) return;
            if (!forceOnTopologyChange && !_settings.ReapplySavedBrightnessOnLaunch) return;

            foreach (DisplayDevice d in GetEnabledDisplaysSnapshot())
            {
                DisplayProfileConfig p = _settings.GetOrCreateDisplayProfile(d.DeviceName);
                if (p == null) continue;
                if (p.SavedBrightness >= 0 && p.SavedBrightness <= 100 &&
                    (p.SavedBrightness != d.Brightness || (forceOnTopologyChange && d.ControlMode == DisplayControlMode.Software)))
                {
                    SetBrightness(d, p.SavedBrightness);
                }
                if (p.SavedContrast >= 0 && p.SavedContrast <= 100 &&
                    (forceOnTopologyChange || p.SavedContrast != d.Contrast))
                {
                    SetContrast(d, p.SavedContrast);
                }
                if (p.SavedTemperature >= 2700 && p.SavedTemperature <= 10300 &&
                    (forceOnTopologyChange || p.SavedTemperature != 6500))
                {
                    SetTemperature(d, p.SavedTemperature);
                }
            }
        }

        public void ResetDisplay(DisplayDevice dev)
        {
            if (dev == null) return;
            int targetBright = dev.ControlMode == DisplayControlMode.Software ? 100 : 80;
            int targetContrast = 50;
            int targetTemp = 6500;

            dev.Brightness = targetBright;
            dev.Contrast = targetContrast;
            dev.Temperature = targetTemp;

            Interlocked.Exchange(ref dev.PendingBrightness, targetBright);
            Interlocked.Exchange(ref dev.PendingContrast, targetContrast);
            Interlocked.Exchange(ref dev.PendingTemperature, targetTemp);

            if (dev.ControlMode == DisplayControlMode.Software)
            {
                _gammaManager.ResetDisplay(dev.DeviceName, dev.Bounds);
            }
            _workSignal.Set();
        }

        public void ResetAllDisplays()
        {
            foreach (DisplayDevice d in GetDisplaysSnapshot())
            {
                ResetDisplay(d);
            }
        }

        private void WorkerLoop()
        {
            while (!_disposed)
            {
                _workSignal.WaitOne(250);
                if (_disposed) break;

                List<DisplayDevice> snapshot = GetDisplaysSnapshot();
                bool anyHardwareWrite = false;

                foreach (DisplayDevice dev in snapshot)
                {
                    int b = Interlocked.Exchange(ref dev.PendingBrightness, -1);
                    int c = Interlocked.Exchange(ref dev.PendingContrast, -1);
                    int t = Interlocked.Exchange(ref dev.PendingTemperature, -1);

                    bool needsGammaUpdate = false;

                    if (b >= 0)
                    {
                        bool allowSubDim = _settings == null || _settings.UseEnhancedSoftwareDimming;
                        if (dev.ControlMode == DisplayControlMode.DdcCi)
                        {
                            if (WriteDdcBrightness(dev, b))
                            {
                                anyHardwareWrite = true;
                                if (allowSubDim && (b < 15 || dev.WasSubDimmed))
                                {
                                    needsGammaUpdate = true;
                                }
                            }
                            else
                            {
                                // Hardware DDC/CI write failed even after handle re-acquisition -> fall back visibly to software dimming
                                dev.ControlMode = DisplayControlMode.Software;
                                dev.SupportsHardwareBrightness = false;
                                needsGammaUpdate = true;
                            }
                        }
                        else if (dev.ControlMode == DisplayControlMode.Wmi)
                        {
                            TrySetWmiBrightness(dev.PnpHardwareId, b);
                            anyHardwareWrite = true;
                            if (allowSubDim && (b < 15 || dev.WasSubDimmed))
                            {
                                needsGammaUpdate = true;
                            }
                        }
                        else
                        {
                            needsGammaUpdate = true;
                        }
                    }

                    if (c >= 0)
                    {
                        // Always apply true S-curve contrast via Gamma LUT (avoids DDC/CI 0x12 acting as brightness gain)
                        needsGammaUpdate = true;
                    }

                    if (t >= 0)
                    {
                        needsGammaUpdate = true;
                    }

                    if (needsGammaUpdate)
                    {
                        bool enhanced = _settings == null || _settings.UseEnhancedSoftwareDimming;
                        bool swBright = (dev.ControlMode == DisplayControlMode.Software);
                        int effectiveBright = dev.Brightness;

                        // Below 15% on hardware DDC/CI or WMI displays, smoothly deepen gamma dimming down to 48% at 0%
                        // so 0% is noticeably darker than the monitor's own hardware minimum backlight.
                        if (!swBright && enhanced && dev.Brightness < 15)
                        {
                            swBright = true;
                            effectiveBright = 48 + (int)Math.Round((Math.Max(0, dev.Brightness) / 15.0) * 52.0);
                            dev.WasSubDimmed = true;
                        }
                        else
                        {
                            dev.WasSubDimmed = false;
                        }

                        bool swContrast = true;

                        bool useOverlayTemp = _settings != null && _settings.UseOverlayForTemperature;

                        _gammaManager.ApplyVisualAdjustment(
                            dev.DeviceName,
                            dev.Bounds,
                            dev.Temperature,
                            swBright,
                            effectiveBright,
                            swContrast,
                            dev.Contrast,
                            enhanced,
                            useOverlayTemp);
                    }
                }

                if (anyHardwareWrite)
                {
                    Thread.Sleep(35);
                }
            }
        }

        private static bool WriteDdcBrightness(DisplayDevice dev, int percent)
        {
            if (dev == null) return false;

            lock (dev.HandleLock)
            {
                if (dev.IsHandleDisposed) return true;

                uint raw = FromPercent(percent, dev.MinBrightness, dev.MaxBrightness);

                if (dev.PhysicalMonitorHandle == IntPtr.Zero && !ReacquirePhysicalMonitorHandleLocked(dev))
                {
                    return false;
                }

                if (TryWriteDdcSinglePassLocked(dev, raw))
                {
                    return true;
                }

                // Stale handle / transient DDC bus error -> re-acquire physical monitor handle and retry
                Thread.Sleep(45);
                if (ReacquirePhysicalMonitorHandleLocked(dev))
                {
                    raw = FromPercent(percent, dev.MinBrightness, dev.MaxBrightness);
                    if (TryWriteDdcSinglePassLocked(dev, raw))
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        private static bool TryWriteDdcSinglePassLocked(DisplayDevice dev, uint raw)
        {
            IntPtr hPhys = dev.PhysicalMonitorHandle;
            if (hPhys == IntPtr.Zero) return false;

            if (dev.UseVcpBrightness)
            {
                if (NativeMethods.SetVCPFeature(hPhys, NativeMethods.VCP_BRIGHTNESS, raw)) return true;
                if (NativeMethods.SetMonitorBrightness(hPhys, raw))
                {
                    dev.UseVcpBrightness = false;
                    return true;
                }
            }
            else
            {
                if (NativeMethods.SetMonitorBrightness(hPhys, raw)) return true;
                if (NativeMethods.SetVCPFeature(hPhys, NativeMethods.VCP_BRIGHTNESS, raw))
                {
                    dev.UseVcpBrightness = true;
                    return true;
                }
            }

            return false;
        }

        private void ProbeInputCapabilities(DisplayDevice dev, IntPtr hPhys, DisplayDevice previous)
        {
            if (dev == null || hPhys == IntPtr.Zero) return;
            try
            {
                DisplayProfileConfig profile = _settings != null ? _settings.GetOrCreateDisplayProfile(dev.DeviceName) : null;
                uint pvct = 0, curInput = 0, maxInput = 0;
                bool vcpOk = false;
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    if (attempt > 0) Thread.Sleep(25);
                    if (NativeMethods.GetVCPFeatureAndVCPFeatureReply(hPhys, NativeMethods.VCP_INPUT_SOURCE, out pvct, out curInput, out maxInput))
                    {
                        vcpOk = true;
                        break;
                    }
                }

                if (vcpOk)
                {
                    dev.SupportsInputSwitching = true;
                    uint cleanCur = curInput & 0xFF;
                    dev.CurrentInputCode = cleanCur;

                    uint prevCode = previous != null ? previous.PreviousInputCode : 0;
                    if (prevCode == 0 && profile != null)
                    {
                        prevCode = profile.PreviousInputCode;
                        if (prevCode == 0 && profile.LastInputCode != 0 && profile.LastInputCode != cleanCur)
                        {
                            prevCode = profile.LastInputCode;
                        }
                        profile.LastInputCode = cleanCur;
                    }
                    dev.PreviousInputCode = prevCode != cleanCur ? prevCode : 0;
                }
                else if (previous != null && previous.SupportsInputSwitching)
                {
                    dev.SupportsInputSwitching = true;
                    dev.CurrentInputCode = previous.CurrentInputCode;
                    dev.PreviousInputCode = previous.PreviousInputCode;
                }
                else if (profile != null && profile.LastInputCode != 0)
                {
                    dev.SupportsInputSwitching = true;
                    dev.CurrentInputCode = profile.LastInputCode;
                    dev.PreviousInputCode = profile.PreviousInputCode;
                }

                List<uint> parsed = new List<uint>();
                uint capLen = 0;
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    if (attempt > 0) Thread.Sleep(25);
                    if (NativeMethods.GetCapabilitiesStringLength(hPhys, out capLen) && capLen > 0 && capLen < 16384)
                    {
                        System.Text.StringBuilder sb = new System.Text.StringBuilder((int)capLen + 4);
                        if (NativeMethods.CapabilitiesRequestAndCapabilitiesReply(hPhys, sb, capLen))
                        {
                            parsed = ParseVcp60Inputs(sb.ToString(), dev.CurrentInputCode);
                            break;
                        }
                    }
                }

                if (parsed.Count > 0)
                {
                    dev.SupportsInputSwitching = true;
                    if (dev.CurrentInputCode != 0 && !parsed.Contains(dev.CurrentInputCode) && IsStandardVideoInputCode(dev.CurrentInputCode))
                    {
                        parsed.Insert(0, dev.CurrentInputCode);
                    }
                    dev.SupportedInputCodes = parsed;
                }
                else if (previous != null && previous.SupportedInputCodes != null && previous.SupportedInputCodes.Count > 0)
                {
                    dev.SupportsInputSwitching = true;
                    dev.SupportedInputCodes = new List<uint>(previous.SupportedInputCodes);
                }
                else if (dev.SupportsInputSwitching)
                {
                    List<uint> fallback = new List<uint>(DefaultCommonInputCodes);
                    if (dev.CurrentInputCode != 0 && !fallback.Contains(dev.CurrentInputCode) && IsStandardVideoInputCode(dev.CurrentInputCode))
                    {
                        fallback.Insert(0, dev.CurrentInputCode);
                    }
                    dev.SupportedInputCodes = fallback;
                }
            }
            catch
            {
            }
        }

        public static readonly uint[] DefaultCommonInputCodes = new uint[]
        {
            0x11, // HDMI 1
            0x12, // HDMI 2
            0x0F, // DisplayPort 1
            0x10, // DisplayPort 2
            0x1B  // USB-C
        };

        public static string GetStandardInputName(uint code)
        {
            switch (code & 0xFF)
            {
                case 0x01: return "VGA 1";
                case 0x02: return "VGA 2";
                case 0x03: return "DVI 1";
                case 0x04: return "DVI 2";
                case 0x05: return "Composite 1";
                case 0x06: return "Composite 2";
                case 0x0F: return "DisplayPort 1";
                case 0x10: return "DisplayPort 2";
                case 0x11: return "HDMI 1";
                case 0x12: return "HDMI 2";
                case 0x13: return "HDMI 3";
                case 0x14: return "HDMI 4";
                case 0x1B: return "USB-C";
                default: return string.Format("Giriş 0x{0:X2}", code & 0xFF);
            }
        }

        public string GetInputDisplayName(DisplayDevice dev, uint code)
        {
            uint clean = code & 0xFF;
            if (dev != null && _settings != null)
            {
                DisplayProfileConfig profile = _settings.GetOrCreateDisplayProfile(dev.DeviceName);
                if (profile != null && profile.InputAliases != null)
                {
                    foreach (InputAliasItem item in profile.InputAliases)
                    {
                        if ((item.Code & 0xFF) == clean && !string.IsNullOrWhiteSpace(item.CustomName))
                        {
                            return item.CustomName.Trim();
                        }
                    }
                }
            }
            return GetStandardInputName(clean);
        }

        public List<uint> GetAvailableInputCodes(DisplayDevice dev)
        {
            List<uint> list = new List<uint>();
            if (dev == null) return list;

            IEnumerable<uint> source = (dev.SupportedInputCodes != null && dev.SupportedInputCodes.Count > 0)
                ? (IEnumerable<uint>)dev.SupportedInputCodes
                : DefaultCommonInputCodes;

            DisplayProfileConfig profile = _settings != null ? _settings.GetOrCreateDisplayProfile(dev.DeviceName) : null;
            foreach (uint raw in source)
            {
                uint code = raw & 0xFF;
                if (list.Contains(code)) continue;
                bool enabled = true;
                if (profile != null && profile.InputAliases != null)
                {
                    foreach (InputAliasItem item in profile.InputAliases)
                    {
                        if ((item.Code & 0xFF) == code)
                        {
                            enabled = item.Enabled;
                            break;
                        }
                    }
                }
                if (enabled || code == dev.CurrentInputCode)
                {
                    list.Add(code);
                }
            }
            if (list.Count == 0)
            {
                list.AddRange(DefaultCommonInputCodes);
            }
            return list;
        }

        public bool SetInputSource(DisplayDevice dev, uint inputCode)
        {
            if (dev == null || dev.ControlMode != DisplayControlMode.DdcCi || !dev.HardwareDdcSupported) return false;
            uint clean = inputCode & 0xFF;
            if (clean == 0) return false;

            uint prev = dev.CurrentInputCode;
            if (prev != 0 && prev != clean)
            {
                dev.PreviousInputCode = prev;
            }
            dev.CurrentInputCode = clean;

            if (_settings != null)
            {
                DisplayProfileConfig profile = _settings.GetOrCreateDisplayProfile(dev.DeviceName);
                if (profile != null)
                {
                    if (prev != 0 && prev != clean) profile.PreviousInputCode = prev;
                    profile.LastInputCode = clean;
                }
            }

            lock (dev.HandleLock)
            {
                if (dev.IsHandleDisposed) return false;
                if (dev.PhysicalMonitorHandle == IntPtr.Zero)
                {
                    ReacquirePhysicalMonitorHandleLocked(dev);
                }
                if (dev.PhysicalMonitorHandle != IntPtr.Zero)
                {
                    if (NativeMethods.SetVCPFeature(dev.PhysicalMonitorHandle, NativeMethods.VCP_INPUT_SOURCE, clean))
                    {
                        return true;
                    }
                    if (ReacquirePhysicalMonitorHandleLocked(dev) && dev.PhysicalMonitorHandle != IntPtr.Zero)
                    {
                        return NativeMethods.SetVCPFeature(dev.PhysicalMonitorHandle, NativeMethods.VCP_INPUT_SOURCE, clean);
                    }
                }
            }
            return false;
        }

        public uint CycleInputSource(DisplayDevice dev, int direction = 1)
        {
            if (dev == null || !dev.SupportsInputSwitching) return 0;
            List<uint> codes = GetAvailableInputCodes(dev);
            if (codes.Count == 0) return 0;

            int idx = codes.IndexOf(dev.CurrentInputCode);
            int nextIdx = idx < 0 ? 0 : ((idx + direction + codes.Count) % codes.Count);
            uint target = codes[nextIdx];
            SetInputSource(dev, target);
            return target;
        }

        public uint SwitchToPreviousInput(DisplayDevice dev)
        {
            if (dev == null || !dev.SupportsInputSwitching) return 0;
            uint target = dev.PreviousInputCode;
            if (target == 0 || target == dev.CurrentInputCode)
            {
                // Fallback: if no previous recorded yet, switch to the next available input
                return CycleInputSource(dev, 1);
            }
            SetInputSource(dev, target);
            return target;
        }

        public static bool IsStandardVideoInputCode(uint code)
        {
            switch (code & 0xFF)
            {
                case 0x01:
                case 0x02:
                case 0x03:
                case 0x04:
                case 0x0F:
                case 0x10:
                case 0x11:
                case 0x12:
                case 0x13:
                case 0x14:
                case 0x1B:
                    return true;
                default:
                    return false;
            }
        }

        private static List<uint> ParseVcp60Inputs(string cap, uint activeCode)
        {
            List<uint> result = new List<uint>();
            if (string.IsNullOrEmpty(cap)) return result;

            Match m = Regex.Match(cap, @"(?<![0-9A-Fa-f])60\s*\(([^)]+)\)", RegexOptions.IgnoreCase);
            if (!m.Success) return result;

            string[] tokens = m.Groups[1].Value.Split(new char[] { ' ', '\t', '\r', '\n', ',' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string tok in tokens)
            {
                uint val;
                if (uint.TryParse(tok.Trim(), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out val))
                {
                    val &= 0xFF;
                    if (val != 0 && (IsStandardVideoInputCode(val) || val == (activeCode & 0xFF)) && !result.Contains(val))
                    {
                        result.Add(val);
                    }
                }
            }
            return result;
        }

        private static bool ReacquirePhysicalMonitorHandleLocked(DisplayDevice dev)
        {
            if (dev == null || string.IsNullOrEmpty(dev.DeviceName) || dev.IsHandleDisposed) return false;

            if (dev.PhysicalMonitorHandle != IntPtr.Zero)
            {
                try { NativeMethods.DestroyPhysicalMonitor(dev.PhysicalMonitorHandle); } catch { }
                dev.PhysicalMonitorHandle = IntPtr.Zero;
            }

            IntPtr foundHandle = IntPtr.Zero;
            NativeMethods.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero,
                delegate(IntPtr hMonitor, IntPtr hdcMonitor, ref NativeMethods.RECT lprcMonitor, IntPtr dwData)
                {
                    NativeMethods.MONITORINFOEX mi = new NativeMethods.MONITORINFOEX();
                    mi.cbSize = Marshal.SizeOf(typeof(NativeMethods.MONITORINFOEX));
                    if (!NativeMethods.GetMonitorInfo(hMonitor, ref mi)) return true;
                    if (!string.Equals(mi.szDevice, dev.DeviceName, StringComparison.OrdinalIgnoreCase)) return true;

                    uint count = 0;
                    if (NativeMethods.GetNumberOfPhysicalMonitorsFromHMONITOR(hMonitor, out count) && count > 0)
                    {
                        NativeMethods.PHYSICAL_MONITOR[] physMonitors = new NativeMethods.PHYSICAL_MONITOR[count];
                        if (NativeMethods.GetPhysicalMonitorsFromHMONITOR(hMonitor, count, physMonitors))
                        {
                            foundHandle = physMonitors[0].hPhysicalMonitor;
                            for (int i = 1; i < physMonitors.Length; i++)
                            {
                                NativeMethods.DestroyPhysicalMonitor(physMonitors[i].hPhysicalMonitor);
                            }
                        }
                    }
                    return false;
                }, IntPtr.Zero);

            if (foundHandle != IntPtr.Zero)
            {
                dev.PhysicalMonitorHandle = foundHandle;
                return true;
            }
            return false;
        }

        private static void WriteDdcContrast(DisplayDevice dev, int percent)
        {
            if (dev.PhysicalMonitorHandle == IntPtr.Zero) return;
            uint raw = FromPercent(percent, dev.MinContrast, dev.MaxContrast);

            bool ok = dev.UseVcpContrast
                ? NativeMethods.SetVCPFeature(dev.PhysicalMonitorHandle, NativeMethods.VCP_CONTRAST, raw)
                : NativeMethods.SetMonitorContrast(dev.PhysicalMonitorHandle, raw);

            if (!ok)
            {
                Thread.Sleep(45);
                if (dev.UseVcpContrast)
                {
                    NativeMethods.SetVCPFeature(dev.PhysicalMonitorHandle, NativeMethods.VCP_CONTRAST, raw);
                }
                else
                {
                    NativeMethods.SetMonitorContrast(dev.PhysicalMonitorHandle, raw);
                }
            }
        }

        private static int ToPercent(uint val, uint min, uint max)
        {
            if (max <= min) return 50;
            double ratio = (double)(val - min) / (double)(max - min);
            return Math.Max(0, Math.Min(100, (int)Math.Round(ratio * 100.0)));
        }

        private static uint FromPercent(int percent, uint min, uint max)
        {
            double ratio = Math.Max(0, Math.Min(100, percent)) / 100.0;
            return (uint)Math.Round(min + ratio * (max - min));
        }

        private class WmiBrightnessEntry
        {
            public string InstanceName;
            public string PnpHardwareId;
            public int CurrentBrightness;
            public bool Active;
        }

        private static string ExtractPnpCode(string rawId)
        {
            if (string.IsNullOrEmpty(rawId)) return "";
            string[] parts = rawId.Split(new char[] { '\\', '#', '/' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length - 1; i++)
            {
                if (string.Equals(parts[i], "DISPLAY", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(parts[i], "MONITOR", StringComparison.OrdinalIgnoreCase))
                {
                    string candidate = (parts[i + 1] ?? "").Trim();
                    if (!string.IsNullOrEmpty(candidate) && candidate != ".")
                    {
                        return candidate;
                    }
                }
            }
            return "";
        }

        private static List<WmiBrightnessEntry> QueryWmiBrightnessEntries()
        {
            List<WmiBrightnessEntry> list = new List<WmiBrightnessEntry>();
            try
            {
                ManagementScope scope = new ManagementScope(@"\\.\root\wmi");
                SelectQuery query = new SelectQuery("WmiMonitorBrightness");
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(scope, query))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject obj in results)
                    {
                        object val = obj["CurrentBrightness"];
                        if (val == null) continue;
                        string inst = obj["InstanceName"] != null ? obj["InstanceName"].ToString() : "";
                        bool active = obj["Active"] == null || Convert.ToBoolean(obj["Active"]);
                        list.Add(new WmiBrightnessEntry
                        {
                            InstanceName = inst,
                            PnpHardwareId = ExtractPnpCode(inst),
                            CurrentBrightness = Convert.ToInt32(val),
                            Active = active
                        });
                    }
                }
            }
            catch { }
            return list;
        }

        private static HashSet<string> QueryWmiInternalPnpTokens()
        {
            HashSet<string> tokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                ManagementScope scope = new ManagementScope(@"\\.\root\wmi");
                SelectQuery query = new SelectQuery("WmiMonitorConnectionParams");
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(scope, query))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject obj in results)
                    {
                        bool active = obj["Active"] == null || Convert.ToBoolean(obj["Active"]);
                        if (!active) continue;
                        object techObj = obj["VideoOutputTechnology"];
                        if (techObj == null) continue;
                        uint tech = Convert.ToUInt32(techObj);
                        if (tech == (uint)NativeMethods.DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY.INTERNAL ||
                            tech == (uint)NativeMethods.DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY.LVDS ||
                            tech == (uint)NativeMethods.DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY.DISPLAYPORT_EMBEDDED ||
                            tech == (uint)NativeMethods.DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY.UDI_EMBEDDED)
                        {
                            string inst = obj["InstanceName"] != null ? obj["InstanceName"].ToString() : "";
                            string pnp = ExtractPnpCode(inst);
                            if (!string.IsNullOrEmpty(pnp)) tokens.Add(pnp);
                        }
                    }
                }
            }
            catch { }
            return tokens;
        }

        private static int? FindWmiBrightnessForDevice(
            DisplayDevice dev,
            List<WmiBrightnessEntry> entries,
            HashSet<string> wmiInternalTokens)
        {
            if (dev == null || entries == null || entries.Count == 0) return null;

            // 1) Exact PnP hardware ID match (e.g. BOE08BE)
            if (!string.IsNullOrEmpty(dev.PnpHardwareId))
            {
                foreach (WmiBrightnessEntry e in entries)
                {
                    if (!e.Active) continue;
                    if (string.Equals(e.PnpHardwareId, dev.PnpHardwareId, StringComparison.OrdinalIgnoreCase))
                    {
                        // Windows only exposes WmiMonitorBrightness for embedded/internal panels
                        dev.IsInternal = true;
                        return e.CurrentBrightness;
                    }
                }
            }

            // 2) Only fall back to unmatched active WMI entry if the display is ALREADY confirmed internal
            if (dev.IsInternal)
            {
                foreach (WmiBrightnessEntry e in entries)
                {
                    if (!e.Active) continue;
                    if (wmiInternalTokens.Count == 0 || wmiInternalTokens.Contains(e.PnpHardwareId))
                    {
                        return e.CurrentBrightness;
                    }
                }
            }

            return null;
        }

        private static void TrySetWmiBrightness(string pnpHardwareId, int percent)
        {
            try
            {
                byte level = (byte)Math.Max(0, Math.Min(100, percent));
                ManagementScope scope = new ManagementScope(@"\\.\root\wmi");
                SelectQuery query = new SelectQuery("WmiMonitorBrightnessMethods");
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(scope, query))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    ManagementObject fallbackObj = null;
                    foreach (ManagementObject obj in results)
                    {
                        bool active = obj["Active"] == null || Convert.ToBoolean(obj["Active"]);
                        if (!active) continue;
                        string inst = obj["InstanceName"] != null ? obj["InstanceName"].ToString() : "";
                        if (!string.IsNullOrEmpty(pnpHardwareId) &&
                            inst.IndexOf(pnpHardwareId, StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            obj.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, level });
                            return;
                        }
                        if (fallbackObj == null) fallbackObj = obj;
                    }
                    if (fallbackObj != null)
                    {
                        fallbackObj.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, level });
                    }
                }
            }
            catch { }
        }

        private static Dictionary<string, string> QueryMonitorHardwareIds()
        {
            Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                uint i = 0;
                while (true)
                {
                    NativeMethods.DISPLAY_DEVICE ad = new NativeMethods.DISPLAY_DEVICE();
                    ad.cb = Marshal.SizeOf(typeof(NativeMethods.DISPLAY_DEVICE));
                    if (!NativeMethods.EnumDisplayDevices(null, i, ref ad, 0)) break;

                    if ((ad.StateFlags & NativeMethods.DISPLAY_DEVICE_ACTIVE) != 0 && !string.IsNullOrEmpty(ad.DeviceName))
                    {
                        NativeMethods.DISPLAY_DEVICE mon = new NativeMethods.DISPLAY_DEVICE();
                        mon.cb = Marshal.SizeOf(typeof(NativeMethods.DISPLAY_DEVICE));
                        if (NativeMethods.EnumDisplayDevices(ad.DeviceName, 0, ref mon, 0) && !string.IsNullOrEmpty(mon.DeviceID))
                        {
                            string pnp = ExtractPnpCode(mon.DeviceID);
                            if (!string.IsNullOrEmpty(pnp))
                            {
                                map[ad.DeviceName] = pnp;
                            }
                        }
                    }
                    i++;
                }
            }
            catch { }
            return map;
        }

        private static Dictionary<string, string> QueryGpuAdapterNames()
        {
            Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                uint i = 0;
                while (true)
                {
                    NativeMethods.DISPLAY_DEVICE dd = new NativeMethods.DISPLAY_DEVICE();
                    dd.cb = Marshal.SizeOf(typeof(NativeMethods.DISPLAY_DEVICE));
                    if (!NativeMethods.EnumDisplayDevices(null, i, ref dd, 0))
                    {
                        break;
                    }
                    if (!string.IsNullOrEmpty(dd.DeviceName) && !string.IsNullOrEmpty(dd.DeviceString))
                    {
                        map[dd.DeviceName] = dd.DeviceString.Trim();
                    }
                    i++;
                }
            }
            catch { }
            return map;
        }

        private class EdidTargetInfo
        {
            public string FriendlyName;
            public bool IsInternal;
            public string PnpHardwareId;
        }

        private static Dictionary<string, EdidTargetInfo> QueryEdidInfo()
        {
            Dictionary<string, EdidTargetInfo> result = new Dictionary<string, EdidTargetInfo>(StringComparer.OrdinalIgnoreCase);
            try
            {
                uint pathCount, modeCount;
                int err = NativeMethods.GetDisplayConfigBufferSizes(NativeMethods.QDC_ONLY_ACTIVE_PATHS, out pathCount, out modeCount);
                if (err != NativeMethods.ERROR_SUCCESS || pathCount == 0) return result;

                NativeMethods.DISPLAYCONFIG_PATH_INFO[] paths = new NativeMethods.DISPLAYCONFIG_PATH_INFO[pathCount];
                NativeMethods.DISPLAYCONFIG_MODE_INFO[] modes = new NativeMethods.DISPLAYCONFIG_MODE_INFO[modeCount];

                err = NativeMethods.QueryDisplayConfig(
                    NativeMethods.QDC_ONLY_ACTIVE_PATHS,
                    ref pathCount, paths,
                    ref modeCount, modes,
                    IntPtr.Zero);

                if (err != NativeMethods.ERROR_SUCCESS) return result;

                for (int i = 0; i < pathCount; i++)
                {
                    NativeMethods.DISPLAYCONFIG_SOURCE_DEVICE_NAME sourceName = new NativeMethods.DISPLAYCONFIG_SOURCE_DEVICE_NAME();
                    sourceName.header.type = NativeMethods.DISPLAYCONFIG_DEVICE_INFO_TYPE.DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME;
                    sourceName.header.size = (uint)Marshal.SizeOf(typeof(NativeMethods.DISPLAYCONFIG_SOURCE_DEVICE_NAME));
                    sourceName.header.adapterId = paths[i].sourceInfo.adapterId;
                    sourceName.header.id = paths[i].sourceInfo.id;

                    if (NativeMethods.DisplayConfigGetDeviceInfo(ref sourceName) != NativeMethods.ERROR_SUCCESS)
                        continue;

                    NativeMethods.DISPLAYCONFIG_TARGET_DEVICE_NAME targetName = new NativeMethods.DISPLAYCONFIG_TARGET_DEVICE_NAME();
                    targetName.header.type = NativeMethods.DISPLAYCONFIG_DEVICE_INFO_TYPE.DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME;
                    targetName.header.size = (uint)Marshal.SizeOf(typeof(NativeMethods.DISPLAYCONFIG_TARGET_DEVICE_NAME));
                    targetName.header.adapterId = paths[i].targetInfo.adapterId;
                    targetName.header.id = paths[i].targetInfo.id;

                    if (NativeMethods.DisplayConfigGetDeviceInfo(ref targetName) != NativeMethods.ERROR_SUCCESS)
                        continue;

                    NativeMethods.DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY tech = targetName.outputTechnology;
                    bool isInternal =
                        tech == NativeMethods.DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY.INTERNAL ||
                        tech == NativeMethods.DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY.LVDS ||
                        tech == NativeMethods.DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY.DISPLAYPORT_EMBEDDED ||
                        tech == NativeMethods.DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY.UDI_EMBEDDED;

                    EdidTargetInfo info = new EdidTargetInfo();
                    info.FriendlyName = (targetName.monitorFriendlyDeviceName ?? "").Trim();
                    info.IsInternal = isInternal;
                    info.PnpHardwareId = ExtractPnpCode(targetName.monitorDevicePath);

                    if (!string.IsNullOrEmpty(sourceName.viewGdiDeviceName))
                    {
                        EdidTargetInfo prev;
                        if (!result.TryGetValue(sourceName.viewGdiDeviceName, out prev) || string.IsNullOrEmpty(prev.FriendlyName))
                        {
                            result[sourceName.viewGdiDeviceName] = info;
                        }
                    }
                }
            }
            catch { }
            return result;
        }

        private static string TryGetDeviceStringFallback(string gdiDeviceName)
        {
            try
            {
                NativeMethods.DISPLAY_DEVICE dd = new NativeMethods.DISPLAY_DEVICE();
                dd.cb = Marshal.SizeOf(typeof(NativeMethods.DISPLAY_DEVICE));
                if (NativeMethods.EnumDisplayDevices(gdiDeviceName, 0, ref dd, 0))
                {
                    string s = (dd.DeviceString ?? "").Trim();
                    if (!string.IsNullOrEmpty(s) && !s.Equals("Generic PnP Monitor", StringComparison.OrdinalIgnoreCase))
                    {
                        return s;
                    }
                }
            }
            catch { }
            return "";
        }

        private static int ExtractDisplayNumber(string deviceName, int fallback)
        {
            if (string.IsNullOrEmpty(deviceName)) return fallback;
            Match m = Regex.Match(deviceName, @"(\d+)$");
            int num;
            if (m.Success && int.TryParse(m.Groups[1].Value, out num))
            {
                return num;
            }
            return fallback;
        }

        public void Dispose()
        {
            if (_disposed) return;
            if (_settings != null && _settings.RestoreHardwareBrightnessOnExit)
            {
                foreach (DisplayDevice d in GetDisplaysSnapshot())
                {
                    if (d.ControlMode == DisplayControlMode.DdcCi)
                    {
                        WriteDdcBrightness(d, d.InitialBrightness);
                        if (d.SupportsHardwareContrast) WriteDdcContrast(d, d.InitialContrast);
                    }
                    else if (d.ControlMode == DisplayControlMode.Wmi)
                    {
                        TrySetWmiBrightness(d.PnpHardwareId, d.InitialBrightness);
                    }
                }
            }

            _disposed = true;
            _workSignal.Set();
            try { _workerThread.Join(500); } catch { }
            lock (_lock)
            {
                foreach (DisplayDevice d in _displays)
                {
                    d.Dispose();
                }
                _displays.Clear();
            }
            _gammaManager.Dispose();
            _workSignal.Dispose();
        }
    }
}
