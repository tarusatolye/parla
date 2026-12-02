using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace DisplayDimmer
{
    /// <summary>
    /// Runs Schedules, Foreground App Rules, and System Triggers (Idle, Lock, Battery, Low Battery)
    /// cleanly on a lightweight DispatcherTimer with automatic level restoration.
    /// </summary>
    internal class AutomationEngine : IDisposable
    {
        private readonly DisplayManager _displayManager;
        private AppSettings _settings;
        private readonly DispatcherTimer _tickTimer;

        private string _lastScheduleMinuteKey = "";
        private string _activeAppRuleId = null;
        private readonly Dictionary<string, int[]> _savedBeforeAppRule = new Dictionary<string, int[]>(StringComparer.OrdinalIgnoreCase);

        private bool _sessionLocked = false;
        private bool _triggerActive = false;
        private int _activeTriggerTarget = -1;
        private readonly Dictionary<string, int> _savedBeforeTrigger = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        public event Action LevelsChangedByAutomation;

        public AutomationEngine(DisplayManager displayManager, AppSettings settings)
        {
            _displayManager = displayManager;
            _settings = settings;

            SystemEvents.SessionSwitch += OnSessionSwitch;

            _tickTimer = new DispatcherTimer();
            _tickTimer.Interval = TimeSpan.FromSeconds(1.5);
            _tickTimer.Tick += OnTick;
            _tickTimer.Start();
        }

        public void UpdateSettings(AppSettings settings)
        {
            _settings = settings;
            if (!_settings.EnableAppRules && _activeAppRuleId != null)
            {
                RestoreBeforeAppRule();
            }
            if (!_settings.EnableTriggers && _triggerActive)
            {
                RestoreBeforeTrigger();
            }
        }

        private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            if (e.Reason == SessionSwitchReason.SessionLock)
            {
                _sessionLocked = true;
                EvaluateTriggers();
            }
            else if (e.Reason == SessionSwitchReason.SessionUnlock)
            {
                _sessionLocked = false;
                EvaluateTriggers();
            }
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (_settings == null) return;
            EvaluateSchedules();
            EvaluateAppRules();
            EvaluateTriggers();
        }

        private void EvaluateSchedules()
        {
            if (!_settings.EnableSchedules || _settings.Schedules == null || _settings.Schedules.Count == 0)
                return;

            DateTime now = DateTime.Now;
            string currentHHmm = now.ToString("HH:mm");
            string minuteKey = now.ToString("yyyyMMddHHmm");
            if (minuteKey == _lastScheduleMinuteKey) return;

            bool firedAny = false;
            foreach (ScheduleItem sch in _settings.Schedules)
            {
                if (!sch.Enabled) continue;
                if (string.Equals((sch.Time ?? "").Trim(), currentHHmm, StringComparison.Ordinal))
                {
                    _displayManager.ApplyLevelsToTargets(
                        sch.TargetDisplay,
                        sch.ApplyBrightness, sch.Brightness,
                        sch.ApplyContrast, sch.Contrast,
                        sch.ApplyTemperature, sch.Temperature,
                        null);
                    firedAny = true;
                }
            }

            if (firedAny)
            {
                _lastScheduleMinuteKey = minuteKey;
                RaiseChanged();
            }
        }

        private void EvaluateAppRules()
        {
            if (!_settings.EnableAppRules || _settings.AppRules == null || _settings.AppRules.Count == 0)
            {
                if (_activeAppRuleId != null) RestoreBeforeAppRule();
                return;
            }

            string fgProc = GetForegroundProcessName();
            if (string.IsNullOrEmpty(fgProc)) return;

            // Don't react when focusing Parla itself so user can edit rules cleanly
            if (fgProc.Equals("Parla", StringComparison.OrdinalIgnoreCase) ||
                fgProc.Equals("Monitarus", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            AppRuleItem matched = null;
            foreach (AppRuleItem rule in _settings.AppRules)
            {
                if (!rule.Enabled || string.IsNullOrWhiteSpace(rule.ProcessName)) continue;
                string normalized = rule.ProcessName.Trim();
                if (normalized.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                {
                    normalized = normalized.Substring(0, normalized.Length - 4);
                }
                if (string.Equals(normalized, fgProc, StringComparison.OrdinalIgnoreCase))
                {
                    matched = rule;
                    break;
                }
            }

            if (matched != null)
            {
                if (_activeAppRuleId == matched.Id) return;

                if (_activeAppRuleId == null)
                {
                    // Snapshot current levels before applying app rule
                    _savedBeforeAppRule.Clear();
                    foreach (DisplayDevice d in _displayManager.GetEnabledDisplaysSnapshot())
                    {
                        _savedBeforeAppRule[d.DeviceName] = new int[] { d.Brightness, d.Contrast, d.Temperature };
                    }
                }

                _activeAppRuleId = matched.Id;
                _displayManager.ApplyLevelsToTargets(
                    matched.TargetDisplay,
                    matched.ApplyBrightness, matched.Brightness,
                    matched.ApplyContrast, matched.Contrast,
                    matched.ApplyTemperature, matched.Temperature,
                    null);
                RaiseChanged();
            }
            else if (_activeAppRuleId != null)
            {
                RestoreBeforeAppRule();
            }
        }

        private void RestoreBeforeAppRule()
        {
            _activeAppRuleId = null;
            foreach (DisplayDevice d in _displayManager.GetEnabledDisplaysSnapshot())
            {
                int[] saved;
                if (_savedBeforeAppRule.TryGetValue(d.DeviceName, out saved) && saved.Length == 3)
                {
                    _displayManager.SetBrightness(d, saved[0]);
                    _displayManager.SetContrast(d, saved[1]);
                    _displayManager.SetTemperature(d, saved[2]);
                }
            }
            _savedBeforeAppRule.Clear();
            RaiseChanged();
        }

        private void EvaluateTriggers()
        {
            if (!_settings.EnableTriggers || _settings.Triggers == null)
            {
                if (_triggerActive) RestoreBeforeTrigger();
                return;
            }

            TriggerSettings t = _settings.Triggers;
            int desiredCap = -1;

            // 1. Windows Lock trigger
            if (t.LockEnabled && _sessionLocked)
            {
                desiredCap = MinCap(desiredCap, t.LockBrightness);
            }

            // 2. Idle trigger
            if (t.IdleEnabled)
            {
                double idleSec = GetIdleSeconds();
                if (idleSec >= Math.Max(1, t.IdleMinutes) * 60.0)
                {
                    desiredCap = MinCap(desiredCap, t.IdleBrightness);
                }
            }

            // 3. Battery triggers
            if (t.LowBatteryEnabled || t.BatteryPowerEnabled)
            {
                try
                {
                    Forms.PowerStatus ps = Forms.SystemInformation.PowerStatus;
                    bool onBattery = ps.PowerLineStatus == Forms.PowerLineStatus.Offline;
                    int batteryPercent = (int)Math.Round(ps.BatteryLifePercent * 100.0);

                    if (t.BatteryPowerEnabled && onBattery)
                    {
                        desiredCap = MinCap(desiredCap, t.BatteryPowerBrightness);
                    }
                    if (t.LowBatteryEnabled && ps.BatteryChargeStatus != Forms.BatteryChargeStatus.NoSystemBattery && batteryPercent <= t.LowBatteryThreshold)
                    {
                        desiredCap = MinCap(desiredCap, t.LowBatteryBrightness);
                    }
                }
                catch { }
            }

            if (desiredCap >= 0)
            {
                if (!_triggerActive)
                {
                    _savedBeforeTrigger.Clear();
                    foreach (DisplayDevice d in _displayManager.GetEnabledDisplaysSnapshot())
                    {
                        _savedBeforeTrigger[d.DeviceName] = d.Brightness;
                    }
                    _triggerActive = true;
                }

                if (_activeTriggerTarget != desiredCap)
                {
                    _activeTriggerTarget = desiredCap;
                    foreach (DisplayDevice d in _displayManager.GetEnabledDisplaysSnapshot())
                    {
                        int baseBright = _savedBeforeTrigger.ContainsKey(d.DeviceName) ? _savedBeforeTrigger[d.DeviceName] : d.Brightness;
                        int dimmed = Math.Min(baseBright, desiredCap);
                        _displayManager.SetBrightness(d, dimmed);
                    }
                    RaiseChanged();
                }
            }
            else if (_triggerActive)
            {
                RestoreBeforeTrigger();
            }
        }

        private void RestoreBeforeTrigger()
        {
            _triggerActive = false;
            _activeTriggerTarget = -1;
            foreach (DisplayDevice d in _displayManager.GetEnabledDisplaysSnapshot())
            {
                int saved;
                if (_savedBeforeTrigger.TryGetValue(d.DeviceName, out saved))
                {
                    _displayManager.SetBrightness(d, saved);
                }
            }
            _savedBeforeTrigger.Clear();
            RaiseChanged();
        }

        private static int MinCap(int existing, int candidate)
        {
            if (existing < 0) return candidate;
            return Math.Min(existing, candidate);
        }

        private static string GetForegroundProcessName()
        {
            try
            {
                IntPtr hwnd = NativeMethods.GetForegroundWindow();
                if (hwnd == IntPtr.Zero) return "";
                uint pid;
                NativeMethods.GetWindowThreadProcessId(hwnd, out pid);
                if (pid == 0) return "";
                using (Process proc = Process.GetProcessById((int)pid))
                {
                    return proc.ProcessName ?? "";
                }
            }
            catch
            {
                return "";
            }
        }

        private static double GetIdleSeconds()
        {
            try
            {
                NativeMethods.LASTINPUTINFO lii = new NativeMethods.LASTINPUTINFO();
                lii.cbSize = (uint)Marshal.SizeOf(typeof(NativeMethods.LASTINPUTINFO));
                if (NativeMethods.GetLastInputInfo(ref lii))
                {
                    uint elapsedMs = unchecked((uint)Environment.TickCount - lii.dwTime);
                    return elapsedMs / 1000.0;
                }
            }
            catch { }
            return 0.0;
        }

        private void RaiseChanged()
        {
            Action handler = LevelsChangedByAutomation;
            if (handler != null)
            {
                handler();
            }
        }

        public void Dispose()
        {
            SystemEvents.SessionSwitch -= OnSessionSwitch;
            if (_tickTimer != null)
            {
                _tickTimer.Stop();
            }
        }
    }
}
