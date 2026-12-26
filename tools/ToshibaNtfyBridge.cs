using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ToshibaNtfyBridge
{
    internal enum OsdKind
    {
        TouchpadOn,
        TouchpadOff,
        AirplaneOn,
        AirplaneOff
    }

    internal sealed class Logger : IDisposable
    {
        private readonly object gate = new object();
        private readonly StreamWriter writer;

        public Logger(string path)
        {
            if (!string.IsNullOrEmpty(path))
            {
                string full = Path.GetFullPath(path);
                string dir = Path.GetDirectoryName(full);
                if (!string.IsNullOrEmpty(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                FileStream fs = new FileStream(full, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
                writer = new StreamWriter(fs, new UTF8Encoding(false));
                writer.AutoFlush = true;
            }
        }

        public void Log(string message)
        {
            lock (gate)
            {
                if (writer != null)
                {
                    try
                    {
                        writer.WriteLine(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " " + message);
                    }
                    catch (IOException)
                    {
                    }
                    catch (ObjectDisposedException)
                    {
                    }
                }
            }
        }

        public void Dispose()
        {
            lock (gate)
            {
                if (writer != null)
                {
                    writer.Dispose();
                }
            }
        }
    }

    internal static class NativeMethods
    {
        public const int WM_INPUT = 0x00FF;
        public const uint RID_INPUT = 0x10000003u;
        public const uint RIDI_DEVICENAME = 0x20000007u;
        public const uint RIDEV_INPUTSINK = 0x00000100u;
        public const uint RIM_TYPEKEYBOARD = 1u;
        public const ushort RI_KEY_BREAK = 0x0001;
        public const int SW_HIDE = 0;
        public const int SW_SHOWNOACTIVATE = 4;
        public const int WS_EX_TRANSPARENT = 0x00000020;
        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const int WS_EX_TOPMOST = 0x00000008;
        public const int WS_EX_LAYERED = 0x00080000;
        public const int WS_EX_NOACTIVATE = 0x08000000;
        public const int ULW_ALPHA = 2;
        public const byte AC_SRC_OVER = 0;
        public const byte AC_SRC_ALPHA = 1;
        public static readonly IntPtr InvalidHandleValue = new IntPtr(-1);

        [StructLayout(LayoutKind.Sequential)]
        public struct RAWINPUTDEVICE
        {
            public ushort usUsagePage;
            public ushort usUsage;
            public uint dwFlags;
            public IntPtr hwndTarget;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct RAWINPUTHEADER
        {
            public uint dwType;
            public uint dwSize;
            public IntPtr hDevice;
            public IntPtr wParam;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct RAWKEYBOARD
        {
            public ushort MakeCode;
            public ushort Flags;
            public ushort Reserved;
            public ushort VKey;
            public uint Message;
            public uint ExtraInformation;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int X;
            public int Y;

            public POINT(int x, int y)
            {
                X = x;
                Y = y;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct SIZE
        {
            public int cx;
            public int cy;

            public SIZE(int cx, int cy)
            {
                this.cx = cx;
                this.cy = cy;
            }
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public struct BLENDFUNCTION
        {
            public byte BlendOp;
            public byte BlendFlags;
            public byte SourceConstantAlpha;
            public byte AlphaFormat;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MOUSEINPUT
        {
            public int dx;
            public int dy;
            public uint mouseData;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct KEYBDINPUT
        {
            public ushort wVk;
            public ushort wScan;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Explicit)]
        public struct INPUTUNION
        {
            [FieldOffset(0)] public MOUSEINPUT mi;
            [FieldOffset(0)] public KEYBDINPUT ki;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct INPUT
        {
            public uint type;
            public INPUTUNION u;
        }

        public const uint INPUT_KEYBOARD = 1u;
        public const uint KEYEVENTF_EXTENDEDKEY = 0x0001u;
        public const uint KEYEVENTF_KEYUP = 0x0002u;
        public const ushort VK_LWIN = 0x5B;
        public const ushort VK_P = 0x50;

        [DllImport("user32.dll", SetLastError = true)]
        public static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr CreateFileW(
            string lpFileName,
            uint dwDesiredAccess,
            uint dwShareMode,
            IntPtr lpSecurityAttributes,
            uint dwCreationDisposition,
            uint dwFlagsAndAttributes,
            IntPtr hTemplateFile);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool CloseHandle(IntPtr hObject);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool DeviceIoControl(
            IntPtr hDevice,
            uint dwIoControlCode,
            byte[] lpInBuffer,
            uint nInBufferSize,
            [Out] byte[] lpOutBuffer,
            uint nOutBufferSize,
            out uint lpBytesReturned,
            IntPtr lpOverlapped);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool RegisterRawInputDevices(
            RAWINPUTDEVICE[] pRawInputDevices,
            uint uiNumDevices,
            uint cbSize);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern uint GetRawInputData(
            IntPtr hRawInput,
            uint uiCommand,
            IntPtr pData,
            ref uint pcbSize,
            uint cbSizeHeader);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern uint GetRawInputDeviceInfoW(
            IntPtr hDevice,
            uint uiCommand,
            IntPtr pData,
            ref uint pcbSize);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool SetProcessDPIAware();

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool UpdateLayeredWindow(
            IntPtr hwnd,
            IntPtr hdcDst,
            ref POINT pptDst,
            ref SIZE psize,
            IntPtr hdcSrc,
            ref POINT pptSrc,
            int crKey,
            ref BLENDFUNCTION pblend,
            int dwFlags);

        [DllImport("user32.dll")]
        public static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll", SetLastError = true)]
        public static extern IntPtr CreateCompatibleDC(IntPtr hdc);

        [DllImport("gdi32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll", SetLastError = true)]
        public static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdiobj);

        [DllImport("gdi32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool DeleteObject(IntPtr hObject);
    }

    internal sealed class LpcAcpiBridge : IDisposable
    {
        private const uint GENERIC_READ_WRITE = 0xC0000000u;
        private const uint FILE_SHARE_READ_WRITE = 3u;
        private const uint OPEN_EXISTING = 3u;
        private const uint IOCTL_PEEK_HOTKEY = 0x22E0B0u;
        private const uint IOCTL_EC_NTFY = 0x22E090u;

        private readonly object gate = new object();
        private readonly Logger logger;
        private IntPtr handle = IntPtr.Zero;
        private bool disposed;

        public LpcAcpiBridge(Logger logger)
        {
            this.logger = logger;
        }

        private bool EnsureOpen()
        {
            if (handle != IntPtr.Zero && handle != NativeMethods.InvalidHandleValue)
            {
                return true;
            }
            handle = NativeMethods.CreateFileW(
                @"\\.\LPCFilter",
                GENERIC_READ_WRITE,
                FILE_SHARE_READ_WRITE,
                IntPtr.Zero,
                OPEN_EXISTING,
                0,
                IntPtr.Zero);
            if (handle == NativeMethods.InvalidHandleValue)
            {
                int err = Marshal.GetLastWin32Error();
                handle = IntPtr.Zero;
                logger.Log("CreateFile(\\\\.\\LPCFilter) failed: " + err);
                return false;
            }
            return true;
        }

        private void CloseInternal()
        {
            if (handle != IntPtr.Zero && handle != NativeMethods.InvalidHandleValue)
            {
                NativeMethods.CloseHandle(handle);
            }
            handle = IntPtr.Zero;
        }

        private bool Ioctl(uint ioctl, byte[] inBuf, byte[] outBuf, out uint ret)
        {
            lock (gate)
            {
                ret = 0;
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    if (!EnsureOpen())
                    {
                        return false;
                    }
                    uint bytesReturned;
                    bool ok = NativeMethods.DeviceIoControl(
                        handle,
                        ioctl,
                        inBuf,
                        (uint)inBuf.Length,
                        outBuf,
                        (uint)outBuf.Length,
                        out bytesReturned,
                        IntPtr.Zero);
                    if (ok)
                    {
                        ret = bytesReturned;
                        return true;
                    }
                    int err = Marshal.GetLastWin32Error();
                    logger.Log("DeviceIoControl(0x" + ioctl.ToString("X8") + ") failed: " + err + (attempt == 0 ? " (reopening)" : ""));
                    CloseInternal();
                }
                return false;
            }
        }

        public uint PeekHotkeyCode()
        {
            byte[] inBuf = new byte[0x124];
            byte[] outBuf = new byte[0x40];

            inBuf[0] = (byte)'A';
            inBuf[1] = (byte)'e';
            inBuf[2] = (byte)'i';
            inBuf[3] = (byte)'F';
            byte[] method = Encoding.ASCII.GetBytes("EIOR");
            Buffer.BlockCopy(method, 0, inBuf, 4, method.Length);
            WriteUInt(inBuf, 0x104, 24u);
            WriteUInt(inBuf, 0x108, 3u);
            WriteArg(inBuf, 0x10C, 0xFFFFu);
            WriteArg(inBuf, 0x114, 0u);
            WriteArg(inBuf, 0x11C, 0x3EF4u);

            uint ret;
            if (!Ioctl(IOCTL_PEEK_HOTKEY, inBuf, outBuf, out ret))
            {
                return 0;
            }
            if (ret < 20)
            {
                logger.Log("EIOR short output: " + ret);
                return 0;
            }
            if (outBuf[0] != (byte)'A' || outBuf[1] != (byte)'e' || outBuf[2] != (byte)'o' || outBuf[3] != (byte)'B')
            {
                logger.Log("EIOR bad output signature");
                return 0;
            }
            return BitConverter.ToUInt32(outBuf, 16);
        }

        public bool ClearHotkeyCode()
        {
            byte[] inBuf = new byte[0x12C];
            byte[] outBuf = new byte[0x40];

            inBuf[0] = (byte)'A';
            inBuf[1] = (byte)'e';
            inBuf[2] = (byte)'i';
            inBuf[3] = (byte)'F';
            byte[] method = Encoding.ASCII.GetBytes("EIOW");
            Buffer.BlockCopy(method, 0, inBuf, 4, method.Length);
            WriteUInt(inBuf, 0x104, 32u);
            WriteUInt(inBuf, 0x108, 4u);
            WriteArg(inBuf, 0x10C, 0u);
            WriteArg(inBuf, 0x114, 0xFFFFu);
            WriteArg(inBuf, 0x11C, 0u);
            WriteArg(inBuf, 0x124, 0x3EF4u);

            uint ret;
            return Ioctl(IOCTL_PEEK_HOTKEY, inBuf, outBuf, out ret);
        }

        public bool CallEcNtfy()
        {
            byte[] inBuf = new byte[0x104];
            byte[] outBuf = new byte[0x104];

            inBuf[0] = (byte)'A';
            inBuf[1] = (byte)'e';
            inBuf[2] = (byte)'i';
            inBuf[3] = (byte)'A';
            byte[] method = Encoding.ASCII.GetBytes("EC0.NTFY");
            Buffer.BlockCopy(method, 0, inBuf, 4, method.Length);

            uint ret;
            if (!Ioctl(IOCTL_EC_NTFY, inBuf, outBuf, out ret))
            {
                return false;
            }
            if (ret < 20)
            {
                logger.Log("EC0.NTFY short output: " + ret);
                return false;
            }
            uint status = BitConverter.ToUInt32(outBuf, 16);
            if (status != 0xAAu)
            {
                logger.Log("EC0.NTFY status=0x" + status.ToString("X8"));
                return false;
            }
            return true;
        }

        private static void WriteUInt(byte[] buf, int offset, uint value)
        {
            byte[] b = BitConverter.GetBytes(value);
            Buffer.BlockCopy(b, 0, buf, offset, 4);
        }

        private static void WriteArg(byte[] buf, int offset, uint value)
        {
            buf[offset] = 0;
            buf[offset + 1] = 0;
            buf[offset + 2] = 4;
            buf[offset + 3] = 0;
            WriteUInt(buf, offset + 4, value);
        }

        public void Dispose()
        {
            lock (gate)
            {
                if (!disposed)
                {
                    disposed = true;
                    CloseInternal();
                }
            }
        }
    }

    [ComImport, Guid("db3afbfb-08e6-46c6-aa70-bf9a34c30ab7"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IRadioManager
    {
        [PreserveSig] int IsRMSupported(out uint pdwState);
        [PreserveSig] int GetUIRadioInstances(out IntPtr ppInstances);
        [PreserveSig] int GetSystemRadioState(out int pbEnabled, out int param2, out int param3);
        [PreserveSig] int SetSystemRadioState(int bEnabled);
    }

    [ComImport, Guid("581333f6-28db-41be-bc7a-ff201f12f3f6")]
    internal class RadioManagerClass
    {
    }

    internal static class RadioController
    {
        public static bool ToggleAirplaneMode(Logger logger, out int newAirplaneState)
        {
            newAirplaneState = -1;
            IRadioManager rm = null;
            try
            {
                rm = (IRadioManager)(new RadioManagerClass());
                int enabled;
                int p2;
                int p3;
                int hr = rm.GetSystemRadioState(out enabled, out p2, out p3);
                if (hr != 0)
                {
                    logger.Log("IRadioManager.GetSystemRadioState failed hr=0x" + hr.ToString("X8"));
                    return false;
                }
                int targetEnabled = (enabled == 0) ? 1 : 0;
                hr = rm.SetSystemRadioState(targetEnabled);
                if (hr != 0)
                {
                    logger.Log("IRadioManager.SetSystemRadioState(" + targetEnabled + ") failed hr=0x" + hr.ToString("X8"));
                    return false;
                }
                newAirplaneState = (targetEnabled == 0) ? 1 : 0;
                logger.Log("IRadioManager toggled radios " + enabled + " -> " + targetEnabled + " (airplane=" + newAirplaneState + ")");
                return true;
            }
            catch (Exception ex)
            {
                logger.Log("RadioController error: " + ex.Message);
                return false;
            }
            finally
            {
                if (rm != null && Marshal.IsComObject(rm))
                {
                    try
                    {
                        Marshal.ReleaseComObject(rm);
                    }
                    catch (Exception)
                    {
                    }
                }
            }
        }
    }

    internal static class StateReader
    {
        internal const int SP_DISABLE_STATE = 0x10000171;

        public static int GetTouchpadDisabled()
        {
            object api = null;
            object dev = null;
            try
            {
                Type apiType = Type.GetTypeFromProgID("SynCtrl.SynAPICtrl");
                if (apiType == null)
                {
                    return -1;
                }
                api = Activator.CreateInstance(apiType);
                apiType.InvokeMember("Initialize", BindingFlags.InvokeMethod, null, api, null);
                object hObj = apiType.InvokeMember("FindDevice", BindingFlags.InvokeMethod, null, api, new object[] { 0, 2, -1 });
                int h = Convert.ToInt32(hObj);
                if (h < 0)
                {
                    return -1;
                }
                Type devType = Type.GetTypeFromProgID("SynCtrl.SynDeviceCtrl");
                if (devType == null)
                {
                    return -1;
                }
                dev = Activator.CreateInstance(devType);
                devType.InvokeMember("Select", BindingFlags.InvokeMethod, null, dev, new object[] { h });
                object disObj = devType.InvokeMember("GetLongProperty", BindingFlags.InvokeMethod, null, dev, new object[] { SP_DISABLE_STATE });
                int dis = Convert.ToInt32(disObj);
                return dis != 0 ? 1 : 0;
            }
            catch (Exception)
            {
                return -1;
            }
            finally
            {
                ReleaseCom(dev);
                ReleaseCom(api);
            }
        }

        public static int GetAirplaneMode()
        {
            try
            {
                object value = null;
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\RadioManagement", false))
                {
                    if (key != null)
                    {
                        value = key.GetValue("SystemRadioState", null);
                    }
                }
                if (value == null)
                {
                    using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\RadioManagement\SystemRadioState", false))
                    {
                        if (key != null)
                        {
                            value = key.GetValue("", null);
                        }
                    }
                }
                if (value == null)
                {
                    return -1;
                }
                int state = Convert.ToInt32(value);
                return state != 0 ? 1 : 0;
            }
            catch (Exception)
            {
                return -1;
            }
        }

        private static void ReleaseCom(object obj)
        {
            if (obj != null && Marshal.IsComObject(obj))
            {
                try
                {
                    Marshal.ReleaseComObject(obj);
                }
                catch (Exception)
                {
                }
            }
        }
    }

    internal static class TouchpadController
    {
        public static bool TryToggleDirect(Logger logger, out int newDisabledState)
        {
            newDisabledState = -1;
            object api = null;
            object dev = null;
            try
            {
                Type apiType = Type.GetTypeFromProgID("SynCtrl.SynAPICtrl");
                if (apiType == null)
                {
                    logger.Log("SynCtrl.SynAPICtrl ProgID unavailable");
                    return false;
                }
                api = Activator.CreateInstance(apiType);
                apiType.InvokeMember("Initialize", BindingFlags.InvokeMethod, null, api, null);
                object hObj = apiType.InvokeMember("FindDevice", BindingFlags.InvokeMethod, null, api, new object[] { 0, 2, -1 });
                int h = Convert.ToInt32(hObj);
                if (h < 0)
                {
                    logger.Log("SynAPICtrl.FindDevice failed h=" + h);
                    return false;
                }
                Type devType = Type.GetTypeFromProgID("SynCtrl.SynDeviceCtrl");
                if (devType == null)
                {
                    logger.Log("SynCtrl.SynDeviceCtrl ProgID unavailable");
                    return false;
                }
                dev = Activator.CreateInstance(devType);
                devType.InvokeMember("Select", BindingFlags.InvokeMethod, null, dev, new object[] { h });
                object origObj = devType.InvokeMember("GetLongProperty", BindingFlags.InvokeMethod, null, dev, new object[] { StateReader.SP_DISABLE_STATE });
                int orig = Convert.ToInt32(origObj);
                int target = (orig != 0) ? 0 : 1;
                devType.InvokeMember("SetLongProperty", BindingFlags.InvokeMethod, null, dev, new object[] { StateReader.SP_DISABLE_STATE, target });
                int after = Convert.ToInt32(devType.InvokeMember("GetLongProperty", BindingFlags.InvokeMethod, null, dev, new object[] { StateReader.SP_DISABLE_STATE }));
                if ((after != 0) != (target != 0))
                {
                    logger.Log("SynCOM readback mismatch orig=" + orig + " target=" + target + " after=" + after);
                    return false;
                }
                newDisabledState = (after != 0) ? 1 : 0;
                logger.Log("SynCOM toggled touchpad " + (orig != 0 ? 1 : 0) + " -> " + newDisabledState);
                return true;
            }
            catch (Exception ex)
            {
                logger.Log("TouchpadController error: " + ex.Message);
                return false;
            }
            finally
            {
                ReleaseCom(dev);
                ReleaseCom(api);
            }
        }

        private static void ReleaseCom(object obj)
        {
            if (obj != null && Marshal.IsComObject(obj))
            {
                try
                {
                    Marshal.ReleaseComObject(obj);
                }
                catch (Exception)
                {
                }
            }
        }
    }

    internal sealed class BridgeForm : Form
    {
        private const uint HOTKEY_F4_DISPLAY = 0x13Eu;
        private const uint HOTKEY_F4_DISPLAY_UP = 0x1BEu;
        private const uint HOTKEY_F5_TOUCHPAD = 0x13Fu;
        private const uint HOTKEY_F5_TOUCHPAD_UP = 0x1BFu;
        private const uint HOTKEY_F12_AIRPLANE = 0x158u;
        private const uint HOTKEY_F12_AIRPLANE_UP = 0x1D8u;
        private const int POLL_INTERVAL_MS = 40;
        private const int F5_MAX_TICKS = 15;
        private const int F12_MAX_TICKS = 25;

        private readonly LpcAcpiBridge bridge;
        private readonly Logger logger;
        private readonly bool noOsd;
        private readonly bool noF12Osd;
        private readonly bool showLabel;
        private readonly System.Windows.Forms.Timer pollTimer;
        private readonly Dictionary<IntPtr, bool> deviceCache = new Dictionary<IntPtr, bool>();
        private LinuxOsdWindow osd;
        private uint pendingCode;
        private int beforeState = -1;
        private int pollTicks;
        private int maxTicks;
        private int radioToggleBusy;
        private bool lastF5HandledDirect;

        public BridgeForm(LpcAcpiBridge bridge, Logger logger, bool noOsd, bool noF12Osd, bool showLabel)
        {
            this.bridge = bridge;
            this.logger = logger;
            this.noOsd = noOsd;
            this.noF12Osd = noF12Osd;
            this.showLabel = showLabel;
            ShowInTaskbar = false;
            WindowState = FormWindowState.Minimized;
            FormBorderStyle = FormBorderStyle.None;
            Opacity = 0;
            Text = "ToshibaNtfyBridge";
            pollTimer = new System.Windows.Forms.Timer();
            pollTimer.Interval = POLL_INTERVAL_MS;
            pollTimer.Tick += PollTimer_Tick;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            NativeMethods.RAWINPUTDEVICE[] devices = new NativeMethods.RAWINPUTDEVICE[1];
            devices[0].usUsagePage = 1;
            devices[0].usUsage = 6;
            devices[0].dwFlags = NativeMethods.RIDEV_INPUTSINK;
            devices[0].hwndTarget = Handle;
            uint size = (uint)Marshal.SizeOf(typeof(NativeMethods.RAWINPUTDEVICE));
            if (!NativeMethods.RegisterRawInputDevices(devices, 1, size))
            {
                int err = Marshal.GetLastWin32Error();
                logger.Log("RegisterRawInputDevices failed: " + err);
                throw new System.ComponentModel.Win32Exception(err, "RegisterRawInputDevices failed");
            }
            logger.Log("RawInput registered for TOS1106 keyboard break events");
            LogEnvironmentWarnings();
        }

        private void LogEnvironmentWarnings()
        {
            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4D36E96B-E325-11CE-BFC1-08002BE10318}", false))
                {
                    if (key != null)
                    {
                        string[] filters = key.GetValue("UpperFilters") as string[];
                        if (filters != null)
                        {
                            for (int i = 0; i < filters.Length; i++)
                            {
                                if (filters[i] != null && string.Equals(filters[i], "CeKbFilter", StringComparison.OrdinalIgnoreCase))
                                {
                                    logger.Log("WARNING: CeKbFilter is present in keyboard UpperFilters; running alongside ToshibaNtfyBridge may cause double-triggered hotkeys.");
                                    break;
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                logger.Log("Environment warning check failed: " + ex.Message);
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_INPUT)
            {
                try
                {
                    HandleRawInput(m.LParam);
                }
                catch (Exception ex)
                {
                    logger.Log("WM_INPUT error: " + ex);
                }
                return;
            }
            base.WndProc(ref m);
        }

        private void HandleRawInput(IntPtr hRawInput)
        {
            uint size = 0;
            uint hdrSize = (uint)Marshal.SizeOf(typeof(NativeMethods.RAWINPUTHEADER));
            uint res = NativeMethods.GetRawInputData(hRawInput, NativeMethods.RID_INPUT, IntPtr.Zero, ref size, hdrSize);
            if (res == uint.MaxValue || size == 0)
            {
                return;
            }
            IntPtr buf = Marshal.AllocHGlobal((int)size);
            try
            {
                uint got = NativeMethods.GetRawInputData(hRawInput, NativeMethods.RID_INPUT, buf, ref size, hdrSize);
                uint minSize = hdrSize + (uint)Marshal.SizeOf(typeof(NativeMethods.RAWKEYBOARD));
                if (got == uint.MaxValue || got < minSize)
                {
                    return;
                }
                NativeMethods.RAWINPUTHEADER hdr = (NativeMethods.RAWINPUTHEADER)Marshal.PtrToStructure(buf, typeof(NativeMethods.RAWINPUTHEADER));
                if (hdr.dwType != NativeMethods.RIM_TYPEKEYBOARD)
                {
                    return;
                }
                NativeMethods.RAWKEYBOARD kb = (NativeMethods.RAWKEYBOARD)Marshal.PtrToStructure(
                    IntPtr.Add(buf, (int)hdrSize),
                    typeof(NativeMethods.RAWKEYBOARD));
                if (kb.MakeCode != 0x6E)
                {
                    return;
                }
                if ((kb.Flags & NativeMethods.RI_KEY_BREAK) == 0)
                {
                    return;
                }
                if (!IsToshibaKeyboard(hdr.hDevice))
                {
                    return;
                }
                ProcessHotkeyBreak();
            }
            finally
            {
                Marshal.FreeHGlobal(buf);
            }
        }

        private bool IsToshibaKeyboard(IntPtr hDevice)
        {
            bool cached;
            if (deviceCache.TryGetValue(hDevice, out cached))
            {
                return cached;
            }
            bool match = false;
            try
            {
                uint chars = 0;
                uint res = NativeMethods.GetRawInputDeviceInfoW(hDevice, NativeMethods.RIDI_DEVICENAME, IntPtr.Zero, ref chars);
                if (res != uint.MaxValue && chars > 0)
                {
                    IntPtr nameBuf = Marshal.AllocHGlobal((int)chars * 2);
                    try
                    {
                        uint got = NativeMethods.GetRawInputDeviceInfoW(hDevice, NativeMethods.RIDI_DEVICENAME, nameBuf, ref chars);
                        if (got != uint.MaxValue)
                        {
                            string name = Marshal.PtrToStringUni(nameBuf);
                            if (name != null && name.IndexOf("TOS1106", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                match = true;
                            }
                        }
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(nameBuf);
                    }
                }
            }
            catch (Exception ex)
            {
                logger.Log("GetRawInputDeviceInfo error: " + ex.Message);
            }
            deviceCache[hDevice] = match;
            return match;
        }

        private void ProcessHotkeyBreak()
        {
            uint code = bridge.PeekHotkeyCode();
            logger.Log("Hotkey break code=0x" + code.ToString("X"));

            if (code == HOTKEY_F4_DISPLAY)
            {
                HandleF4Direct();
                return;
            }
            if (code == HOTKEY_F4_DISPLAY_UP)
            {
                bridge.ClearHotkeyCode();
                return;
            }
            if (code == HOTKEY_F12_AIRPLANE)
            {
                HandleF12Direct();
                return;
            }
            if (code == HOTKEY_F12_AIRPLANE_UP)
            {
                bridge.ClearHotkeyCode();
                return;
            }

            if (code == HOTKEY_F5_TOUCHPAD)
            {
                HandleF5();
                return;
            }
            if (code == HOTKEY_F5_TOUCHPAD_UP)
            {
                if (lastF5HandledDirect)
                {
                    bridge.ClearHotkeyCode();
                    return;
                }
            }

            bool ok = bridge.CallEcNtfy();
            logger.Log("EC0.NTFY ok=" + ok + " code=0x" + code.ToString("X"));
        }

        private void HandleF5()
        {
            int newDisabled;
            if (TouchpadController.TryToggleDirect(logger, out newDisabled))
            {
                lastF5HandledDirect = true;
                if (!bridge.ClearHotkeyCode())
                {
                    logger.Log("F5 ClearHotkeyCode failed after direct toggle");
                }
                if (!noOsd)
                {
                    ShowStateOsd(HOTKEY_F5_TOUCHPAD, newDisabled);
                }
                return;
            }
            lastF5HandledDirect = false;
            int before = StateReader.GetTouchpadDisabled();
            bool ok = bridge.CallEcNtfy();
            logger.Log("F5 fallback EC0.NTFY ok=" + ok + " before=" + before);
            if (!noOsd)
            {
                StartPoll(HOTKEY_F5_TOUCHPAD, before);
            }
        }

        private void HandleF4Direct()
        {
            if (!bridge.ClearHotkeyCode())
            {
                bridge.CallEcNtfy();
                return;
            }
            try
            {
                NativeMethods.INPUT[] inputs = new NativeMethods.INPUT[4];
                inputs[0].type = NativeMethods.INPUT_KEYBOARD;
                inputs[0].u.ki.wVk = NativeMethods.VK_LWIN;
                inputs[0].u.ki.wScan = 0x5B;
                inputs[0].u.ki.dwFlags = NativeMethods.KEYEVENTF_EXTENDEDKEY;

                inputs[1].type = NativeMethods.INPUT_KEYBOARD;
                inputs[1].u.ki.wVk = NativeMethods.VK_P;
                inputs[1].u.ki.wScan = 0x19;
                inputs[1].u.ki.dwFlags = 0u;

                inputs[2].type = NativeMethods.INPUT_KEYBOARD;
                inputs[2].u.ki.wVk = NativeMethods.VK_P;
                inputs[2].u.ki.wScan = 0x19;
                inputs[2].u.ki.dwFlags = NativeMethods.KEYEVENTF_KEYUP;

                inputs[3].type = NativeMethods.INPUT_KEYBOARD;
                inputs[3].u.ki.wVk = NativeMethods.VK_LWIN;
                inputs[3].u.ki.wScan = 0x5B;
                inputs[3].u.ki.dwFlags = NativeMethods.KEYEVENTF_EXTENDEDKEY | NativeMethods.KEYEVENTF_KEYUP;

                uint sent = NativeMethods.SendInput(4u, inputs, Marshal.SizeOf(typeof(NativeMethods.INPUT)));
                logger.Log("F4 SendInput(Win+P) sent=" + sent + " cbSize=" + Marshal.SizeOf(typeof(NativeMethods.INPUT)));
            }
            catch (Exception ex)
            {
                logger.Log("HandleF4Direct error: " + ex.Message);
            }
        }

        private void HandleF12Direct()
        {
            if (System.Threading.Interlocked.CompareExchange(ref radioToggleBusy, 1, 0) != 0)
            {
                bridge.ClearHotkeyCode();
                logger.Log("F12 toggle already in progress; ignored");
                return;
            }

            bool cleared = bridge.ClearHotkeyCode();
            if (!cleared)
            {
                System.Threading.Interlocked.Exchange(ref radioToggleBusy, 0);
                int before = StateReader.GetAirplaneMode();
                bridge.CallEcNtfy();
                if (!noOsd && !noF12Osd)
                {
                    StartPoll(HOTKEY_F12_AIRPLANE, before);
                }
                return;
            }

            System.Threading.Thread worker = new System.Threading.Thread(delegate()
            {
                try
                {
                    int newAirplane;
                    bool ok = RadioController.ToggleAirplaneMode(logger, out newAirplane);
                    if (ok)
                    {
                        if (!noOsd && !noF12Osd && !IsDisposed && IsHandleCreated)
                        {
                            int stateCopy = newAirplane;
                            BeginInvoke(new Action(delegate()
                            {
                                if (!IsDisposed)
                                {
                                    ShowStateOsd(HOTKEY_F12_AIRPLANE, stateCopy);
                                }
                            }));
                        }
                    }
                    else
                    {
                        logger.Log("Direct IRadioManager toggle failed; no fallback available after clear");
                    }
                }
                finally
                {
                    System.Threading.Interlocked.Exchange(ref radioToggleBusy, 0);
                }
            });
            worker.IsBackground = true;
            worker.SetApartmentState(System.Threading.ApartmentState.MTA);
            worker.Start();
        }

        private void StartPoll(uint code, int before)
        {
            pendingCode = code;
            beforeState = before;
            pollTicks = 0;
            maxTicks = code == HOTKEY_F5_TOUCHPAD ? F5_MAX_TICKS : F12_MAX_TICKS;
            pollTimer.Stop();
            pollTimer.Start();
        }

        private void PollTimer_Tick(object sender, EventArgs e)
        {
            pollTicks++;
            int current = pendingCode == HOTKEY_F5_TOUCHPAD
                ? StateReader.GetTouchpadDisabled()
                : StateReader.GetAirplaneMode();
            bool changed = beforeState >= 0 && current >= 0 && current != beforeState;
            bool unknownBefore = beforeState < 0 && current >= 0;
            bool last = pollTicks >= maxTicks;
            if (changed || (last && unknownBefore))
            {
                pollTimer.Stop();
                ShowStateOsd(pendingCode, current);
            }
            else if (last)
            {
                pollTimer.Stop();
                logger.Log("State poll unchanged/timed out code=0x" + pendingCode.ToString("X") + " before=" + beforeState + " last=" + current);
            }
        }

        private void ShowStateOsd(uint code, int state)
        {
            OsdKind kind;
            if (code == HOTKEY_F5_TOUCHPAD)
            {
                kind = state == 1 ? OsdKind.TouchpadOff : OsdKind.TouchpadOn;
            }
            else
            {
                kind = state == 1 ? OsdKind.AirplaneOn : OsdKind.AirplaneOff;
            }
            if (osd == null || osd.IsDisposed)
            {
                osd = new LinuxOsdWindow(logger, showLabel);
            }
            logger.Log("Showing OSD " + LinuxOsdWindow.LabelFor(kind));
            osd.ShowOsd(kind);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (pollTimer != null)
                {
                    pollTimer.Stop();
                    pollTimer.Dispose();
                }
                if (osd != null)
                {
                    osd.Dispose();
                    osd = null;
                }
            }
            base.Dispose(disposing);
        }
    }

    internal sealed class LinuxOsdWindow : Form
    {
        private const float LogicalCapsuleHeight = 52f;
        private const float LogicalSquircleSize = 74f;
        private const float LogicalSquircleRadius = 20f;
        private const float LogicalSquircleIconSize = 34f;
        private const float LogicalPaddingX = 22f;
        private const float LogicalIconSize = 24f;
        private const float LogicalIconGap = 10f;
        private const float LogicalShadowMargin = 18f;
        private const int FadeInMs = 110;
        private const int HoldMs = 1350;
        private const int FadeOutMs = 240;
        private const int AnimIntervalMs = 16;

        private enum AnimPhase
        {
            Hidden,
            FadeIn,
            Hold,
            FadeOut
        }

        private readonly Logger logger;
        private readonly bool showLabel;
        private readonly System.Windows.Forms.Timer animTimer;
        private readonly Stopwatch phaseWatch = new Stopwatch();
        private AnimPhase phase = AnimPhase.Hidden;
        private OsdKind currentKind;
        private string currentLabel = "";
        private Bitmap cachedBmp;
        private int cachedLeft;
        private int cachedTop;
        private int cachedW;
        private int cachedH;
        private bool loggedUpdateFailure;

        public LinuxOsdWindow(Logger logger, bool showLabel)
        {
            this.logger = logger;
            this.showLabel = showLabel;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            Text = "ToshibaNtfyBridge OSD";
            animTimer = new System.Windows.Forms.Timer();
            animTimer.Interval = AnimIntervalMs;
            animTimer.Tick += AnimTimer_Tick;
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= NativeMethods.WS_EX_LAYERED
                    | NativeMethods.WS_EX_TRANSPARENT
                    | NativeMethods.WS_EX_TOPMOST
                    | NativeMethods.WS_EX_TOOLWINDOW
                    | NativeMethods.WS_EX_NOACTIVATE;
                return cp;
            }
        }

        public static string LabelFor(OsdKind kind)
        {
            switch (kind)
            {
                case OsdKind.TouchpadOn:
                    return "Touchpad On";
                case OsdKind.TouchpadOff:
                    return "Touchpad Off";
                case OsdKind.AirplaneOn:
                    return "Airplane Mode On";
                case OsdKind.AirplaneOff:
                    return "Airplane Mode Off";
                default:
                    return "";
            }
        }

        public void ShowOsd(OsdKind kind)
        {
            if (IsDisposed)
            {
                return;
            }
            currentKind = kind;
            currentLabel = LabelFor(kind);
            RebuildSurface();
            if (phase == AnimPhase.Hidden)
            {
                UpdateLayer(0f);
                NativeMethods.ShowWindow(Handle, NativeMethods.SW_SHOWNOACTIVATE);
                phase = AnimPhase.FadeIn;
                phaseWatch.Restart();
                animTimer.Start();
            }
            else
            {
                UpdateLayer(1f);
                phase = AnimPhase.Hold;
                phaseWatch.Restart();
                if (!animTimer.Enabled)
                {
                    animTimer.Start();
                }
            }
        }

        private void AnimTimer_Tick(object sender, EventArgs e)
        {
            double ms = phaseWatch.Elapsed.TotalMilliseconds;
            if (phase == AnimPhase.FadeIn)
            {
                double p = ms / FadeInMs;
                if (p >= 1.0)
                {
                    UpdateLayer(1f);
                    phase = AnimPhase.Hold;
                    phaseWatch.Restart();
                }
                else
                {
                    UpdateLayer((float)p);
                }
            }
            else if (phase == AnimPhase.Hold)
            {
                if (ms >= HoldMs)
                {
                    phase = AnimPhase.FadeOut;
                    phaseWatch.Restart();
                }
            }
            else if (phase == AnimPhase.FadeOut)
            {
                double p = ms / FadeOutMs;
                if (p >= 1.0)
                {
                    animTimer.Stop();
                    phase = AnimPhase.Hidden;
                    NativeMethods.ShowWindow(Handle, NativeMethods.SW_HIDE);
                }
                else
                {
                    UpdateLayer((float)(1.0 - p));
                }
            }
            else
            {
                animTimer.Stop();
            }
        }

        private void UpdateLayer(float opacity)
        {
            try
            {
                UpdateLayerCore(opacity);
            }
            catch (Exception ex)
            {
                if (!loggedUpdateFailure)
                {
                    loggedUpdateFailure = true;
                    logger.Log("OSD render failed: " + ex);
                }
            }
        }

        private void RebuildSurface()
        {
            if (cachedBmp != null)
            {
                cachedBmp.Dispose();
                cachedBmp = null;
            }
            float dpi;
            using (Graphics screen = Graphics.FromHwnd(IntPtr.Zero))
            {
                dpi = screen.DpiX;
            }
            if (dpi <= 0f)
            {
                dpi = 96f;
            }
            float s = dpi / 96f;

            float labelLogicalW = 0f;
            int capsuleW;
            int capsuleH;
            float cornerRadius;
            if (showLabel)
            {
                using (Font measureFont = CreateLabelFont())
                using (Bitmap tmp = new Bitmap(1, 1))
                {
                    tmp.SetResolution(96f, 96f);
                    using (Graphics mg = Graphics.FromImage(tmp))
                    using (StringFormat msf = CreateTextFormat())
                    {
                        mg.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                        SizeF sz = mg.MeasureString(currentLabel, measureFont, new PointF(0f, 0f), msf);
                        labelLogicalW = sz.Width + 2f;
                    }
                }
                float capsuleLogicalW = LogicalPaddingX + LogicalIconSize + LogicalIconGap + labelLogicalW + LogicalPaddingX;
                capsuleW = (int)Math.Round(capsuleLogicalW * s);
                capsuleH = (int)Math.Round(LogicalCapsuleHeight * s);
                cornerRadius = capsuleH / 2f;
            }
            else
            {
                capsuleW = (int)Math.Round(LogicalSquircleSize * s);
                capsuleH = capsuleW;
                cornerRadius = LogicalSquircleRadius * s;
            }

            int margin = (int)Math.Round(LogicalShadowMargin * s);
            cachedW = Math.Max(1, capsuleW + margin * 2);
            cachedH = Math.Max(1, capsuleH + margin * 2);

            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            int capsuleCenterX = wa.Left + wa.Width / 2;
            cachedLeft = capsuleCenterX - cachedW / 2;
            int capsuleBottom = wa.Bottom - (int)Math.Round(wa.Height * 0.12);
            cachedTop = capsuleBottom - capsuleH - margin;
            Rectangle capRect = new Rectangle(margin, margin, capsuleW, capsuleH);

            Bitmap bmp = new Bitmap(cachedW, cachedH, PixelFormat.Format32bppPArgb);
            bmp.SetResolution(dpi, dpi);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.CompositingQuality = CompositingQuality.HighQuality;
                DrawShadow(g, capRect, cornerRadius, s, 1f);
                DrawCapsule(g, capRect, cornerRadius, s, 1f);
                DrawIcon(g, currentKind, capRect, s, showLabel, 1f);
                if (showLabel)
                {
                    DrawLabel(g, capRect, s, labelLogicalW, 1f);
                }
            }
            cachedBmp = bmp;
        }

        private void UpdateLayerCore(float opacity)
        {
            if (cachedBmp == null)
            {
                RebuildSurface();
            }
            byte alpha = (byte)ClampByte(opacity * 255f);
            IntPtr hBitmap = cachedBmp.GetHbitmap(Color.FromArgb(0));
            IntPtr screenDc = IntPtr.Zero;
            IntPtr memDc = IntPtr.Zero;
            IntPtr oldBitmap = IntPtr.Zero;
            bool selected = false;
            try
            {
                screenDc = NativeMethods.GetDC(IntPtr.Zero);
                if (screenDc == IntPtr.Zero)
                {
                    throw new InvalidOperationException("GetDC failed");
                }
                memDc = NativeMethods.CreateCompatibleDC(screenDc);
                if (memDc == IntPtr.Zero)
                {
                    throw new InvalidOperationException("CreateCompatibleDC failed");
                }
                oldBitmap = NativeMethods.SelectObject(memDc, hBitmap);
                selected = true;

                NativeMethods.POINT pptDst = new NativeMethods.POINT(cachedLeft, cachedTop);
                NativeMethods.SIZE size = new NativeMethods.SIZE(cachedW, cachedH);
                NativeMethods.POINT pptSrc = new NativeMethods.POINT(0, 0);
                NativeMethods.BLENDFUNCTION blend = new NativeMethods.BLENDFUNCTION();
                blend.BlendOp = NativeMethods.AC_SRC_OVER;
                blend.BlendFlags = 0;
                blend.SourceConstantAlpha = alpha;
                blend.AlphaFormat = NativeMethods.AC_SRC_ALPHA;

                bool ok = NativeMethods.UpdateLayeredWindow(
                    Handle,
                    screenDc,
                    ref pptDst,
                    ref size,
                    memDc,
                    ref pptSrc,
                    0,
                    ref blend,
                    NativeMethods.ULW_ALPHA);
                if (!ok && !loggedUpdateFailure)
                {
                    loggedUpdateFailure = true;
                    logger.Log("UpdateLayeredWindow failed: " + Marshal.GetLastWin32Error());
                }
            }
            finally
            {
                if (memDc != IntPtr.Zero)
                {
                    if (selected)
                    {
                        NativeMethods.SelectObject(memDc, oldBitmap);
                    }
                    NativeMethods.DeleteDC(memDc);
                }
                if (screenDc != IntPtr.Zero)
                {
                    NativeMethods.ReleaseDC(IntPtr.Zero, screenDc);
                }
                if (hBitmap != IntPtr.Zero)
                {
                    NativeMethods.DeleteObject(hBitmap);
                }
            }
        }

        private static Font CreateLabelFont()
        {
            return new Font("Segoe UI Semibold", 11f, FontStyle.Regular, GraphicsUnit.Point);
        }

        private static StringFormat CreateTextFormat()
        {
            StringFormat sf = new StringFormat(StringFormat.GenericTypographic);
            sf.FormatFlags |= StringFormatFlags.NoWrap | StringFormatFlags.NoClip;
            sf.Alignment = StringAlignment.Near;
            sf.LineAlignment = StringAlignment.Center;
            sf.Trimming = StringTrimming.None;
            return sf;
        }

        private static Color ScaleAlpha(Color color, float opacity)
        {
            return Color.FromArgb(ClampByte(color.A * opacity), color.R, color.G, color.B);
        }

        private static int ClampByte(float value)
        {
            int v = (int)Math.Round(value);
            if (v < 0)
            {
                return 0;
            }
            if (v > 255)
            {
                return 255;
            }
            return v;
        }

        private static GraphicsPath CreateRoundedRect(RectangleF rect, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float max = Math.Min(rect.Width, rect.Height) / 2f;
            if (radius > max)
            {
                radius = max;
            }
            if (radius < 0f)
            {
                radius = 0f;
            }
            if (radius <= 0.01f)
            {
                path.AddRectangle(rect);
                path.CloseFigure();
                return path;
            }
            float d = radius * 2f;
            path.AddArc(rect.X, rect.Y, d, d, 180f, 90f);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270f, 90f);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0f, 90f);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90f, 90f);
            path.CloseFigure();
            return path;
        }

        private static void DrawShadow(Graphics g, Rectangle cap, float radius, float s, float opacity)
        {
            RectangleF outer = new RectangleF(
                cap.X - 9f * s,
                cap.Y - 5f * s,
                cap.Width + 18f * s,
                cap.Height + 10f * s);
            outer.Offset(0f, 4f * s);
            FillSoftShadow(g, outer, radius + 9f * s, 95f * opacity);

            RectangleF inner = new RectangleF(
                cap.X - 4f * s,
                cap.Y - 1f * s,
                cap.Width + 8f * s,
                cap.Height + 2f * s);
            inner.Offset(0f, 2.5f * s);
            FillSoftShadow(g, inner, radius + 4f * s, 85f * opacity);
        }

        private static void FillSoftShadow(Graphics g, RectangleF rect, float radius, float centerAlpha)
        {
            if (centerAlpha <= 0f)
            {
                return;
            }
            using (GraphicsPath path = CreateRoundedRect(rect, radius))
            using (PathGradientBrush brush = new PathGradientBrush(path))
            {
                Color center = Color.FromArgb(ClampByte(centerAlpha), 0, 0, 0);
                Color edge = Color.FromArgb(0, 0, 0, 0);
                brush.CenterPoint = new PointF(rect.X + rect.Width / 2f, rect.Y + rect.Height / 2f);
                brush.CenterColor = center;
                brush.SurroundColors = new Color[] { edge };
                ColorBlend blend = new ColorBlend(3);
                blend.Positions = new float[] { 0f, 0.45f, 1f };
                blend.Colors = new Color[] { edge, center, center };
                brush.InterpolationColors = blend;
                g.FillPath(brush, path);
            }
        }

        private static void DrawCapsule(Graphics g, Rectangle cap, float radius, float s, float opacity)
        {
            RectangleF rect = new RectangleF(cap.X, cap.Y, cap.Width, cap.Height);
            using (GraphicsPath path = CreateRoundedRect(rect, radius))
            using (SolidBrush fill = new SolidBrush(ScaleAlpha(Color.FromArgb(232, 28, 28, 30), opacity)))
            {
                g.FillPath(fill, path);
            }

            float bw = Math.Max(1f, s);
            RectangleF borderRect = new RectangleF(
                cap.X + bw / 2f,
                cap.Y + bw / 2f,
                cap.Width - bw,
                cap.Height - bw);
            using (GraphicsPath borderPath = CreateRoundedRect(borderRect, Math.Max(0f, radius - bw / 2f)))
            using (Pen pen = new Pen(ScaleAlpha(Color.FromArgb(48, 255, 255, 255), opacity), bw))
            {
                g.DrawPath(pen, borderPath);
            }
        }

        private static void DrawIcon(Graphics g, OsdKind kind, Rectangle cap, float s, bool showLabel, float opacity)
        {
            float iconPx = (showLabel ? LogicalIconSize : LogicalSquircleIconSize) * s;
            float iconX = showLabel
                ? cap.X + LogicalPaddingX * s
                : cap.X + (cap.Width - iconPx) / 2f;
            float iconY = cap.Y + (cap.Height - iconPx) / 2f;
            GraphicsState state = g.Save();
            try
            {
                g.TranslateTransform(iconX, iconY);
                g.ScaleTransform(iconPx / 24f, iconPx / 24f);
                Color primary = ScaleAlpha(Color.FromArgb(255, 243, 243, 245), opacity);
                Color dim = ScaleAlpha(Color.FromArgb(255, 158, 158, 166), opacity);
                switch (kind)
                {
                    case OsdKind.TouchpadOn:
                        DrawTouchpad(g, primary, primary, false, opacity);
                        break;
                    case OsdKind.TouchpadOff:
                        DrawTouchpad(g, dim, primary, true, opacity);
                        break;
                    case OsdKind.AirplaneOn:
                        DrawAirplane(g, primary);
                        break;
                    case OsdKind.AirplaneOff:
                        DrawWireless(g, primary);
                        break;
                }
            }
            finally
            {
                g.Restore(state);
            }
        }

        private static void DrawTouchpad(Graphics g, Color outline, Color accent, bool slashed, float opacity)
        {
            using (Pen pen = new Pen(outline, 1.7f))
            {
                pen.LineJoin = LineJoin.Round;
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                RectangleF pad = new RectangleF(2.5f, 4.5f, 19.0f, 15.0f);
                using (GraphicsPath path = CreateRoundedRect(pad, 3.0f))
                {
                    g.DrawPath(pen, path);
                }
                g.DrawLine(pen, 2.5f, 14.8f, 21.5f, 14.8f);
                g.DrawLine(pen, 12.0f, 14.8f, 12.0f, 19.5f);
            }
            if (slashed)
            {
                using (Pen knock = new Pen(Color.FromArgb(ClampByte(232f * opacity), 28, 28, 30), 4.8f))
                {
                    knock.StartCap = LineCap.Round;
                    knock.EndCap = LineCap.Round;
                    g.DrawLine(knock, 4.0f, 4.0f, 20.0f, 20.0f);
                }
                using (Pen slash = new Pen(accent, 2.1f))
                {
                    slash.StartCap = LineCap.Round;
                    slash.EndCap = LineCap.Round;
                    g.DrawLine(slash, 4.0f, 4.0f, 20.0f, 20.0f);
                }
            }
        }

        private static void DrawAirplane(Graphics g, Color color)
        {
            // GNOME Adwaita style commercial airliner (facing up, rounded nose & smooth wingtips)
            using (SolidBrush brush = new SolidBrush(color))
            using (Pen roundPen = new Pen(color, 1.1f))
            {
                roundPen.LineJoin = LineJoin.Round;
                roundPen.StartCap = LineCap.Round;
                roundPen.EndCap = LineCap.Round;

                // Rounded-nose fuselage (capsule top, gentle taper to tail)
                using (GraphicsPath body = new GraphicsPath())
                {
                    body.AddArc(10.35f, 2.0f, 3.3f, 3.6f, 180f, 180f);
                    body.AddLine(13.65f, 3.8f, 13.15f, 19.8f);
                    body.AddArc(10.85f, 18.8f, 2.3f, 2.2f, 0f, 180f);
                    body.AddLine(10.85f, 19.8f, 10.35f, 3.8f);
                    body.CloseFigure();
                    g.FillPath(brush, body);
                }

                // Swept commercial wings with soft rounded tips
                PointF[] wings = new PointF[]
                {
                    new PointF(10.7f, 8.2f),
                    new PointF(2.8f, 13.1f),
                    new PointF(2.8f, 15.0f),
                    new PointF(10.9f, 12.6f),
                    new PointF(13.1f, 12.6f),
                    new PointF(21.2f, 15.0f),
                    new PointF(21.2f, 13.1f),
                    new PointF(13.3f, 8.2f)
                };
                g.FillPolygon(brush, wings);
                g.DrawPolygon(roundPen, wings);

                // Horizontal tail stabilizer with soft rounded tips
                PointF[] tail = new PointF[]
                {
                    new PointF(11.1f, 17.8f),
                    new PointF(7.5f, 20.0f),
                    new PointF(7.5f, 21.4f),
                    new PointF(12.0f, 20.3f),
                    new PointF(16.5f, 21.4f),
                    new PointF(16.5f, 20.0f),
                    new PointF(12.9f, 17.8f)
                };
                g.FillPolygon(brush, tail);
                g.DrawPolygon(roundPen, tail);
            }
        }

        private static void DrawWireless(Graphics g, Color color)
        {
            using (Pen pen = new Pen(color, 2.0f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                float cx = 12f;
                float cy = 18.6f;
                float[] radii = new float[] { 4.2f, 8.4f, 12.6f };
                for (int i = 0; i < radii.Length; i++)
                {
                    float r = radii[i];
                    g.DrawArc(pen, cx - r, cy - r, r * 2f, r * 2f, 225f, 90f);
                }
            }
            using (SolidBrush dot = new SolidBrush(color))
            {
                g.FillEllipse(dot, 10.3f, 16.9f, 3.4f, 3.4f);
            }
        }

        private void DrawLabel(Graphics g, Rectangle cap, float s, float labelLogicalW, float opacity)
        {
            float textX = cap.X + (LogicalPaddingX + LogicalIconSize + LogicalIconGap) * s;
            float textW = (labelLogicalW + 2f) * s;
            using (Font font = CreateLabelFont())
            using (SolidBrush brush = new SolidBrush(ScaleAlpha(Color.FromArgb(255, 243, 243, 245), opacity)))
            using (StringFormat sf = CreateTextFormat())
            {
                RectangleF layout = new RectangleF(textX, cap.Y, textW, cap.Height);
                g.DrawString(currentLabel, font, brush, layout, sf);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (animTimer != null)
                {
                    animTimer.Stop();
                    animTimer.Dispose();
                }
                if (cachedBmp != null)
                {
                    cachedBmp.Dispose();
                    cachedBmp = null;
                }
            }
            base.Dispose(disposing);
        }
    }

    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            try
            {
                NativeMethods.SetProcessDPIAware();
            }
            catch (Exception)
            {
            }

            bool testOsd = false;
            bool noOsd = false;
            bool noF12Osd = false;
            bool showLabel = false;
            string logPath = null;
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (a == "--test-osd")
                {
                    testOsd = true;
                }
                else if (a == "--no-osd")
                {
                    noOsd = true;
                }
                else if (a == "--no-f12-osd")
                {
                    noF12Osd = true;
                }
                else if (a == "--show-label")
                {
                    showLabel = true;
                }
                else if (a == "--log")
                {
                    if (i + 1 >= args.Length)
                    {
                        MessageBox.Show("--log requires a file path.", "ToshibaNtfyBridge", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return 2;
                    }
                    logPath = args[++i];
                }
            }

            Logger logger = null;
            try
            {
                logger = new Logger(logPath);
                logger.Log("Starting ToshibaNtfyBridge (testOsd=" + testOsd + ", noOsd=" + noOsd + ", noF12Osd=" + noF12Osd + ", showLabel=" + showLabel + ")");
                if (testOsd)
                {
                    return RunTestOsd(logger, showLabel);
                }

                bool createdNew;
                using (System.Threading.Mutex mutex = new System.Threading.Mutex(true, @"Local\ToshibaNtfyBridge_ZSWAA", out createdNew))
                {
                    if (!createdNew)
                    {
                        logger.Log("Another instance is already running; exiting");
                        return 0;
                    }
                    using (LpcAcpiBridge bridge = new LpcAcpiBridge(logger))
                    using (BridgeForm form = new BridgeForm(bridge, logger, noOsd, noF12Osd, showLabel))
                    {
                        Application.Run(form);
                    }
                    GC.KeepAlive(mutex);
                }
                return 0;
            }
            catch (Exception ex)
            {
                if (logger != null)
                {
                    logger.Log("FATAL: " + ex);
                }
                MessageBox.Show(ex.ToString(), "ToshibaNtfyBridge", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
            finally
            {
                if (logger != null)
                {
                    logger.Dispose();
                }
            }
        }

        private static int RunTestOsd(Logger logger, bool showLabel)
        {
            using (LinuxOsdWindow osd = new LinuxOsdWindow(logger, showLabel))
            {
                OsdKind[] sequence = new OsdKind[]
                {
                    OsdKind.TouchpadOff,
                    OsdKind.TouchpadOn,
                    OsdKind.AirplaneOn,
                    OsdKind.AirplaneOff
                };
                int index = 0;
                System.Windows.Forms.Timer seq = new System.Windows.Forms.Timer();
                seq.Interval = 1700;
                seq.Tick += delegate(object sender, EventArgs e)
                {
                    if (index >= sequence.Length)
                    {
                        seq.Stop();
                        Application.ExitThread();
                        return;
                    }
                    osd.ShowOsd(sequence[index]);
                    index++;
                };
                osd.ShowOsd(sequence[0]);
                index = 1;
                seq.Start();
                Application.Run();
                seq.Stop();
                seq.Dispose();
            }
            return 0;
        }
    }
}
