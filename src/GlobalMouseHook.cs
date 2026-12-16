using System;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using Forms = System.Windows.Forms;

namespace DisplayDimmer
{
    internal enum MouseInputKind
    {
        None,
        WheelUp,
        WheelDown,
        MiddleClick,
        XButton1,
        XButton2
    }

    internal class GlobalMouseEventArgs
    {
        public MouseInputKind Kind { get; set; }
        public bool Ctrl { get; set; }
        public bool Alt { get; set; }
        public bool Shift { get; set; }
        public bool IsOverTrayIcon { get; set; }
        public bool Handled { get; set; }
    }

    /// <summary>
    /// WH_MOUSE_LL hook that lives on its OWN dedicated thread with its own message loop.
    /// Parla's UI thread regularly blocks on DDC/CI + WMI calls; if the hook lived on the UI thread,
    /// Windows would exceed LowLevelHooksTimeout and silently remove the hook (tray scroll stops working).
    /// A watchdog also re-installs the hook periodically, since Windows gives no notification when it drops a hook.
    /// </summary>
    internal class GlobalMouseHook : IDisposable
    {
        private sealed class TrayRectBox
        {
            public NativeMethods.RECT Rect;
        }

        private readonly NativeMethods.LowLevelMouseProc _hookProc;
        private IntPtr _hookId = IntPtr.Zero;
        private Forms.NotifyIcon _trayIcon;
        private IntPtr _trayHwnd = IntPtr.Zero;
        private uint _trayUid = 0;
        private volatile TrayRectBox _rectBox;
        private long _lastTrayHoverTicks;
        private int _lastTrayHoverX;
        private int _lastTrayHoverY;

        private Thread _thread;
        private Forms.Control _marshal;
        private Forms.Timer _watchdog;
        private int _watchdogTick;
        private readonly ManualResetEvent _ready = new ManualResetEvent(false);
        private volatile bool _disposed;

        public Func<GlobalMouseEventArgs, bool> MouseInputHandler;

        public GlobalMouseHook()
        {
            _hookProc = HookCallback;
        }

        public void AttachTrayIcon(Forms.NotifyIcon trayIcon)
        {
            _trayIcon = trayIcon;
            if (_trayIcon != null)
            {
                _trayIcon.MouseMove += delegate
                {
                    Interlocked.Exchange(ref _lastTrayHoverTicks, DateTime.UtcNow.Ticks);
                    try
                    {
                        System.Drawing.Point p = Forms.Cursor.Position;
                        _lastTrayHoverX = p.X;
                        _lastTrayHoverY = p.Y;
                    }
                    catch { }
                };
            }
            ResolveTrayIdentifier();
            RefreshTrayRect();
        }

        /// <summary>Thread-safe. Never call this from inside the hook callback.</summary>
        public void RefreshTrayRect()
        {
            Forms.NotifyIcon icon = _trayIcon;
            if (icon == null || !icon.Visible)
            {
                _rectBox = null;
                return;
            }
            if (_trayHwnd == IntPtr.Zero) ResolveTrayIdentifier();
            if (_trayHwnd == IntPtr.Zero)
            {
                _rectBox = null;
                return;
            }

            try
            {
                NativeMethods.NOTIFYICONIDENTIFIER id = new NativeMethods.NOTIFYICONIDENTIFIER();
                id.cbSize = (uint)Marshal.SizeOf(typeof(NativeMethods.NOTIFYICONIDENTIFIER));
                id.hWnd = _trayHwnd;
                id.uID = _trayUid;
                id.guidItem = Guid.Empty;

                NativeMethods.RECT rect;
                int hr = NativeMethods.Shell_NotifyIconGetRect(ref id, out rect);
                if (hr != 0)
                {
                    ResolveTrayIdentifier();
                    id.hWnd = _trayHwnd;
                    id.uID = _trayUid;
                    hr = NativeMethods.Shell_NotifyIconGetRect(ref id, out rect);
                }
                if (hr == 0 && rect.Width > 0 && rect.Height > 0)
                {
                    _rectBox = new TrayRectBox { Rect = rect };
                    return;
                }
            }
            catch { }
            _rectBox = null;
        }

        public void RestartHook()
        {
            Forms.Control m = _marshal;
            if (m != null && m.IsHandleCreated && !_disposed)
            {
                try
                {
                    m.BeginInvoke(new Action(delegate
                    {
                        ResolveTrayIdentifier();
                        RefreshTrayRect();
                        ReinstallHook();
                    }));
                    return;
                }
                catch { }
            }
            Start();
        }

        public void Start()
        {
            if (_thread != null || _disposed) return;
            _ready.Reset();
            _thread = new Thread(ThreadMain);
            _thread.IsBackground = true;
            _thread.Name = "ParlaMouseHook";
            _thread.SetApartmentState(ApartmentState.STA);
            _thread.Start();
            _ready.WaitOne(3000);
        }

        private void ThreadMain()
        {
            try
            {
                _marshal = new Forms.Control();
                IntPtr forceHandle = _marshal.Handle;

                InstallHook();

                _watchdog = new Forms.Timer();
                _watchdog.Interval = 1000;
                _watchdog.Tick += delegate
                {
                    RefreshTrayRect();
                    _watchdogTick++;
                    // Windows drops WH_MOUSE_LL silently after a timeout; re-arm every ~2s so scroll can never stay dead.
                    if ((_watchdogTick % 2) == 0) ReinstallHook();
                };
                _watchdog.Start();
            }
            catch { }
            finally
            {
                _ready.Set();
            }

            try { Forms.Application.Run(); }
            catch { }

            try
            {
                if (_watchdog != null) { _watchdog.Stop(); _watchdog.Dispose(); }
                RemoveHook();
                if (_marshal != null) _marshal.Dispose();
            }
            catch { }
        }

        private void InstallHook()
        {
            if (_hookId != IntPtr.Zero) return;
            try
            {
                using (Process curProcess = Process.GetCurrentProcess())
                using (ProcessModule curModule = curProcess.MainModule)
                {
                    IntPtr hMod = NativeMethods.GetModuleHandle(curModule != null ? curModule.ModuleName : null);
                    _hookId = NativeMethods.SetWindowsHookEx(NativeMethods.WH_MOUSE_LL, _hookProc, hMod, 0);
                }
            }
            catch
            {
                _hookId = IntPtr.Zero;
            }
        }

        private void RemoveHook()
        {
            if (_hookId != IntPtr.Zero)
            {
                try { NativeMethods.UnhookWindowsHookEx(_hookId); } catch { }
                _hookId = IntPtr.Zero;
            }
        }

        private void ReinstallHook()
        {
            if (_disposed) return;
            RemoveHook();
            InstallHook();
        }

        private void ResolveTrayIdentifier()
        {
            IntPtr hwnd = IntPtr.Zero;
            uint uid = 0;
            Forms.NotifyIcon icon = _trayIcon;
            if (icon != null)
            {
                try
                {
                    Type t = typeof(Forms.NotifyIcon);
                    FieldInfo winField = t.GetField("window", BindingFlags.NonPublic | BindingFlags.Instance);
                    FieldInfo idField = t.GetField("id", BindingFlags.NonPublic | BindingFlags.Instance);
                    if (winField != null)
                    {
                        Forms.NativeWindow nw = winField.GetValue(icon) as Forms.NativeWindow;
                        if (nw != null) hwnd = nw.Handle;
                    }
                    if (idField != null)
                    {
                        object val = idField.GetValue(icon);
                        if (val != null) uid = unchecked((uint)Convert.ToInt32(val));
                    }
                }
                catch { }
            }
            _trayHwnd = hwnd;
            _trayUid = uid;
        }

        private bool IsPointOverTrayIcon(NativeMethods.POINT pt)
        {
            Forms.NotifyIcon icon = _trayIcon;
            if (icon == null || !icon.Visible) return false;

            // Pure in-memory check (never block WH_MOUSE_LL with cross-process Shell_NotifyIconGetRect!)
            TrayRectBox box = _rectBox;
            if (box != null)
            {
                NativeMethods.RECT rect = box.Rect;
                return pt.x >= rect.Left &&
                       pt.x < rect.Right &&
                       pt.y >= rect.Top &&
                       pt.y < rect.Bottom;
            }

            // Tight fallback only if Shell_NotifyIconGetRect failed
            long hoverTicks = Interlocked.Read(ref _lastTrayHoverTicks);
            if (hoverTicks != 0 && (DateTime.UtcNow.Ticks - hoverTicks) <= TimeSpan.TicksPerMillisecond * 450)
            {
                if (Math.Abs(pt.x - _lastTrayHoverX) <= 10 &&
                    Math.Abs(pt.y - _lastTrayHoverY) <= 10)
                {
                    return true;
                }
            }
            return false;
        }

        private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                try
                {
                    int msg = wParam.ToInt32();
                    if (msg == NativeMethods.WM_MOUSEWHEEL ||
                        msg == NativeMethods.WM_MBUTTONDOWN ||
                        msg == NativeMethods.WM_XBUTTONDOWN)
                    {
                        Func<GlobalMouseEventArgs, bool> handler = MouseInputHandler;
                        if (handler != null)
                        {
                            NativeMethods.MSLLHOOKSTRUCT info = (NativeMethods.MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(NativeMethods.MSLLHOOKSTRUCT));
                            MouseInputKind kind = MouseInputKind.None;

                            if (msg == NativeMethods.WM_MOUSEWHEEL)
                            {
                                short delta = unchecked((short)((info.mouseData >> 16) & 0xFFFF));
                                if (delta > 0) kind = MouseInputKind.WheelUp;
                                else if (delta < 0) kind = MouseInputKind.WheelDown;
                            }
                            else if (msg == NativeMethods.WM_MBUTTONDOWN)
                            {
                                kind = MouseInputKind.MiddleClick;
                            }
                            else if (msg == NativeMethods.WM_XBUTTONDOWN)
                            {
                                ushort xbtn = (ushort)((info.mouseData >> 16) & 0xFFFF);
                                if (xbtn == 1) kind = MouseInputKind.XButton1;
                                else if (xbtn == 2) kind = MouseInputKind.XButton2;
                            }

                            if (kind != MouseInputKind.None)
                            {
                                bool ctrl = (NativeMethods.GetAsyncKeyState(NativeMethods.VK_CONTROL) & 0x8000) != 0;
                                bool alt = (NativeMethods.GetAsyncKeyState(NativeMethods.VK_MENU) & 0x8000) != 0;
                                bool shift = (NativeMethods.GetAsyncKeyState(NativeMethods.VK_SHIFT) & 0x8000) != 0;
                                bool overTray = (kind == MouseInputKind.WheelUp || kind == MouseInputKind.WheelDown) && IsPointOverTrayIcon(info.pt);

                                GlobalMouseEventArgs args = new GlobalMouseEventArgs
                                {
                                    Kind = kind,
                                    Ctrl = ctrl,
                                    Alt = alt,
                                    Shift = shift,
                                    IsOverTrayIcon = overTray,
                                    Handled = false
                                };

                                if (handler(args) || args.Handled)
                                {
                                    return (IntPtr)1;
                                }
                            }
                        }
                    }
                }
                catch
                {
                    // Never let an exception escape the hook callback.
                }
            }
            return NativeMethods.CallNextHookEx(_hookId, nCode, wParam, lParam);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            Forms.Control m = _marshal;
            if (m != null && m.IsHandleCreated)
            {
                try
                {
                    m.BeginInvoke(new Action(delegate { Forms.Application.ExitThread(); }));
                }
                catch { RemoveHook(); }
            }
            else
            {
                RemoveHook();
            }
        }
    }
}
