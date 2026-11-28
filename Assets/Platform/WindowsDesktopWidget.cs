#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Game.Platform
{
    static class WindowsDesktopWidget
    {
        const int WidgetWidth = 640;
        const int WidgetHeight = 480;
        const int WidgetMargin = 16;
        const int IconSize = 32;
        const uint TrayCallbackMessage = 0x8000;
        const uint TrayId = 1;
        const uint CmdShow = 1;
        const uint CmdExit = 2;

        const int GwlStyle = -16;
        const int GwlExStyle = -20;
        const int GwlpWndProc = -4;

        const uint WsPopup = 0x80000000;
        const uint WsVisible = 0x10000000;
        const uint WsCaption = 0x00C00000;
        const uint WsThickFrame = 0x00040000;
        const uint WsMinimizeBox = 0x00020000;
        const uint WsMaximizeBox = 0x00010000;
        const uint WsSysMenu = 0x00080000;
        const uint WsExTopMost = 0x00000008;
        const uint WsExToolWindow = 0x00000080;
        const uint WsExAppWindow = 0x00040000;

        const uint SwpNoSize = 0x0001;
        const uint SwpNoMove = 0x0002;
        const uint SwpFrameChanged = 0x0020;
        const uint SwpShowWindow = 0x0040;
        static readonly IntPtr HwndTopMost = new IntPtr(-1);
        const int SwHide = 0;
        const int SwShow = 5;

        const uint WmClose = 0x0010;
        const uint WmNull = 0x0000;
        const uint WmCommand = 0x0111;
        const uint WmSysCommand = 0x0112;
        const uint WmLButtonUp = 0x0202;
        const uint WmRButtonUp = 0x0205;
        const uint WmContextMenu = 0x007B;
        const int ScClose = 0xF060;
        const uint NinSelect = 0x0400;

        const uint NimAdd = 0x00000000;
        const uint NimDelete = 0x00000002;
        const uint NifMessage = 0x00000001;
        const uint NifIcon = 0x00000002;
        const uint NifTip = 0x00000004;

        const uint MfString = 0x00000000;
        const uint TpmRightButton = 0x0002;
        const uint TpmRightAlign = 0x0008;
        const uint TpmBottomAlign = 0x0020;
        const uint TpmReturnCmd = 0x0100;
        const uint SpiGetWorkArea = 0x0030;

        static IntPtr _unityWindow;
        static IntPtr _previousWndProc;
        static WndProc _wndProc;
        static IntPtr _icon;
        static bool _started;
        static bool _shutdown;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            Application.runInBackground = true;
            Screen.fullScreenMode = FullScreenMode.Windowed;
            var root = new GameObject(nameof(WindowsDesktopWidget));
            root.hideFlags = HideFlags.HideAndDontSave;
            UnityEngine.Object.DontDestroyOnLoad(root);
            root.AddComponent<Starter>();
        }

        static bool TryStart()
        {
            if (_started)
                return true;

            _unityWindow = FindUnityWindow();
            if (_unityWindow == IntPtr.Zero)
                return false;

            _started = true;
            Application.quitting += Shutdown;
            ApplyWidgetFrame(_unityWindow);
            _wndProc = WindowProc;
            _previousWndProc = SetWindowLongPtr(_unityWindow, GwlpWndProc, Marshal.GetFunctionPointerForDelegate(_wndProc));
            _icon = CreateWhiteIcon(IconSize);
            AddTrayIcon(_unityWindow, _icon);
            return true;
        }

        static void Shutdown()
        {
            if (_shutdown)
                return;

            _shutdown = true;
            RemoveTrayIcon(_unityWindow);

            if (_previousWndProc != IntPtr.Zero && _unityWindow != IntPtr.Zero)
                SetWindowLongPtr(_unityWindow, GwlpWndProc, _previousWndProc);

            if (_icon != IntPtr.Zero)
            {
                DestroyIcon(_icon);
                _icon = IntPtr.Zero;
            }
        }

        static void ApplyWidgetFrame(IntPtr hwnd)
        {
            Screen.SetResolution(WidgetWidth, WidgetHeight, FullScreenMode.Windowed);

            var style = (uint)GetWindowLongPtr(hwnd, GwlStyle).ToInt64();
            style &= ~(WsCaption | WsThickFrame | WsMinimizeBox | WsMaximizeBox | WsSysMenu);
            style |= WsPopup | WsVisible;
            SetWindowLongPtr(hwnd, GwlStyle, new IntPtr((long)style));

            var exStyle = (uint)GetWindowLongPtr(hwnd, GwlExStyle).ToInt64();
            exStyle |= WsExToolWindow | WsExTopMost;
            exStyle &= ~WsExAppWindow;
            SetWindowLongPtr(hwnd, GwlExStyle, new IntPtr((long)exStyle));

            var workArea = new NativeRect();
            var hasWorkArea = SystemParametersInfo(SpiGetWorkArea, 0, ref workArea, 0);
            var x = hasWorkArea ? workArea.Right - WidgetWidth - WidgetMargin : WidgetMargin;
            var y = hasWorkArea ? workArea.Bottom - WidgetHeight - WidgetMargin : WidgetMargin;
            SetWindowPos(hwnd, HwndTopMost, x, y, WidgetWidth, WidgetHeight, SwpFrameChanged | SwpShowWindow);
        }

        static void AddTrayIcon(IntPtr hwnd, IntPtr icon)
        {
            var data = CreateNotifyData(hwnd, icon);
            Shell_NotifyIcon(NimAdd, ref data);
        }

        static void RemoveTrayIcon(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero)
                return;

            var data = CreateNotifyData(hwnd, IntPtr.Zero);
            Shell_NotifyIcon(NimDelete, ref data);
        }

        static NotifyIconData CreateNotifyData(IntPtr hwnd, IntPtr icon)
        {
            var data = new NotifyIconData
            {
                hwnd = hwnd,
                uID = TrayId,
                uFlags = NifMessage | NifTip,
                uCallbackMessage = TrayCallbackMessage,
                hIcon = icon,
                szTip = Application.productName
            };

            if (icon != IntPtr.Zero)
                data.uFlags |= NifIcon;

            data.cbSize = Marshal.SizeOf(data);
            return data;
        }

        static void ToggleWindow()
        {
            if (IsWindowVisible(_unityWindow))
                ShowWindow(_unityWindow, SwHide);
            else
                ShowWindow();
        }

        static void ShowWindow()
        {
            ShowWindow(_unityWindow, SwShow);
            SetWindowPos(_unityWindow, HwndTopMost, 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpShowWindow);
            SetForegroundWindow(_unityWindow);
        }

        static void ShowTrayMenu()
        {
            var menu = CreatePopupMenu();
            AppendMenu(menu, MfString, CmdShow, "Show");
            AppendMenu(menu, MfString, CmdExit, "Exit");

            var cursor = new NativePoint();
            GetCursorPos(ref cursor);
            SetForegroundWindow(_unityWindow);
            var command = TrackPopupMenu(
                menu,
                TpmRightButton | TpmRightAlign | TpmBottomAlign | TpmReturnCmd,
                cursor.X,
                cursor.Y,
                0,
                _unityWindow,
                IntPtr.Zero);
            PostMessage(_unityWindow, WmNull, IntPtr.Zero, IntPtr.Zero);
            DestroyMenu(menu);

            if (command == CmdShow)
                ShowWindow();
            else if (command == CmdExit)
            {
                Shutdown();
                Application.Quit();
            }
        }

        static IntPtr WindowProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            if (msg == WmClose || (msg == WmSysCommand && (wParam.ToInt32() & 0xFFF0) == ScClose))
            {
                ShowWindow(hwnd, SwHide);
                return IntPtr.Zero;
            }

            if (msg == TrayCallbackMessage)
            {
                var trayMessage = (uint)(lParam.ToInt32() & 0xFFFF);
                if (trayMessage == WmLButtonUp || trayMessage == NinSelect)
                    ToggleWindow();
                else if (trayMessage == WmRButtonUp || trayMessage == WmContextMenu)
                    ShowTrayMenu();

                return IntPtr.Zero;
            }

            if (msg == WmCommand)
                return IntPtr.Zero;

            return CallWindowProc(_previousWndProc, hwnd, msg, wParam, lParam);
        }

        static IntPtr FindUnityWindow()
        {
            var hwnd = FindWindow("UnityWndClass", null);
            if (hwnd != IntPtr.Zero)
                return hwnd;

            return Process.GetCurrentProcess().MainWindowHandle;
        }

        static IntPtr CreateWhiteIcon(int size)
        {
            var header = new BitmapInfoHeader
            {
                biSize = Marshal.SizeOf(typeof(BitmapInfoHeader)),
                biWidth = size,
                biHeight = size,
                biPlanes = 1,
                biBitCount = 32
            };
            var info = new BitmapInfo { bmiHeader = header };
            var screen = GetDC(IntPtr.Zero);
            var color = CreateDIBSection(screen, ref info, 0, out var bits, IntPtr.Zero, 0);
            ReleaseDC(IntPtr.Zero, screen);
            if (color == IntPtr.Zero)
                return IntPtr.Zero;

            var pixelCount = size * size;
            var pixels = new byte[pixelCount * 4];
            for (var i = 0; i < pixels.Length; i += 4)
            {
                pixels[i] = 255;
                pixels[i + 1] = 255;
                pixels[i + 2] = 255;
                pixels[i + 3] = 255;
            }

            Marshal.Copy(pixels, 0, bits, pixels.Length);
            var mask = CreateBitmap(size, size, 1, 1, new byte[size * size / 8]);
            var iconInfo = new IconInfo
            {
                fIcon = 1,
                hbmColor = color,
                hbmMask = mask
            };
            var icon = CreateIconIndirect(ref iconInfo);
            DeleteObject(color);
            DeleteObject(mask);
            return icon;
        }

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate IntPtr WndProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

        sealed class Starter : MonoBehaviour
        {
            void Update()
            {
                if (!TryStart())
                    return;

                Destroy(gameObject);
            }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct NotifyIconData
        {
            public int cbSize;
            public IntPtr hwnd;
            public uint uID;
            public uint uFlags;
            public uint uCallbackMessage;
            public IntPtr hIcon;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string szTip;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct NativeRect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct NativePoint
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct BitmapInfoHeader
        {
            public int biSize;
            public int biWidth;
            public int biHeight;
            public short biPlanes;
            public short biBitCount;
            public int biCompression;
            public int biSizeImage;
            public int biXPelsPerMeter;
            public int biYPelsPerMeter;
            public int biClrUsed;
            public int biClrImportant;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct BitmapInfo
        {
            public BitmapInfoHeader bmiHeader;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct IconInfo
        {
            public int fIcon;
            public int xHotspot;
            public int yHotspot;
            public IntPtr hbmMask;
            public IntPtr hbmColor;
        }

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
        static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
        static extern IntPtr SetWindowLongPtr(IntPtr hwnd, int index, IntPtr value);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr FindWindow(string className, string windowName);

        [DllImport("user32.dll")]
        static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

        [DllImport("user32.dll")]
        static extern bool ShowWindow(IntPtr hwnd, int command);

        [DllImport("user32.dll")]
        static extern bool IsWindowVisible(IntPtr hwnd);

        [DllImport("user32.dll")]
        static extern bool SetForegroundWindow(IntPtr hwnd);

        [DllImport("user32.dll")]
        static extern IntPtr CallWindowProc(IntPtr previous, IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        static extern bool GetCursorPos(ref NativePoint point);

        [DllImport("user32.dll")]
        static extern bool PostMessage(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        static extern bool SystemParametersInfo(uint action, uint param, ref NativeRect rect, uint winIni);

        [DllImport("user32.dll")]
        static extern IntPtr CreatePopupMenu();

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern bool AppendMenu(IntPtr menu, uint flags, uint id, string text);

        [DllImport("user32.dll")]
        static extern uint TrackPopupMenu(IntPtr menu, uint flags, int x, int y, int reserved, IntPtr hwnd, IntPtr rect);

        [DllImport("user32.dll")]
        static extern bool DestroyMenu(IntPtr menu);

        [DllImport("user32.dll")]
        static extern IntPtr GetDC(IntPtr hwnd);

        [DllImport("user32.dll")]
        static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);

        [DllImport("user32.dll")]
        static extern IntPtr CreateIconIndirect(ref IconInfo iconInfo);

        [DllImport("user32.dll")]
        static extern bool DestroyIcon(IntPtr icon);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern bool Shell_NotifyIcon(uint message, ref NotifyIconData data);

        [DllImport("gdi32.dll")]
        static extern IntPtr CreateDIBSection(IntPtr hdc, ref BitmapInfo bmi, uint usage, out IntPtr bits, IntPtr section, uint offset);

        [DllImport("gdi32.dll")]
        static extern IntPtr CreateBitmap(int width, int height, uint planes, uint bitCount, byte[] bits);

        [DllImport("gdi32.dll")]
        static extern bool DeleteObject(IntPtr obj);
    }
}
#endif
