using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace Translumo.HotKeys
{
    /// <summary>
    /// Notices Esc pressed in any app. Unlike a hotkey, it doesn't take the key away from that app
    /// </summary>
    internal sealed class EscapeKeyListener : IDisposable
    {
        private const int WM_INPUT = 0x00FF;
        private const uint RID_INPUT = 0x10000003;
        private const uint RIDEV_REMOVE = 0x00000001;
        private const uint RIDEV_INPUTSINK = 0x00000100;
        private const uint RIM_TYPEKEYBOARD = 1;
        private const ushort RI_KEY_BREAK = 1;
        private const ushort VK_ESCAPE = 0x1B;
        private const int VK_SHIFT = 0x10;
        private const int VK_CONTROL = 0x11;
        private const int VK_MENU = 0x12;

        [StructLayout(LayoutKind.Sequential)]
        private struct RawInputDevice
        {
            public ushort UsagePage;
            public ushort Usage;
            public uint Flags;
            public IntPtr Target;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RawInputHeader
        {
            public uint Type;
            public uint Size;
            public IntPtr Device;
            public IntPtr WParam;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RawKeyboardInput
        {
            public RawInputHeader Header;
            public ushort MakeCode;
            public ushort Flags;
            public ushort Reserved;
            public ushort VirtualKey;
            public uint Message;
            public uint ExtraInformation;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterRawInputDevices(RawInputDevice[] devices, uint count, uint size);

        [DllImport("user32.dll")]
        private static extern uint GetRawInputData(IntPtr rawInput, uint command, out RawKeyboardInput data, ref uint size, uint headerSize);

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int virtualKey);

        private readonly HwndSource _source;
        private readonly Action _onPressed;

        /// <param name="source">Window that receives the input, it doesn't need the focus</param>
        public EscapeKeyListener(HwndSource source, Action onPressed)
        {
            _source = source;
            _onPressed = onPressed;

            Register(RIDEV_INPUTSINK, source.Handle);
            source.AddHook(WndProc);
        }

        public void Dispose()
        {
            _source.RemoveHook(WndProc);
            Register(RIDEV_REMOVE, IntPtr.Zero);
        }

        private static void Register(uint flags, IntPtr target)
        {
            var keyboard = new RawInputDevice() { UsagePage = 1, Usage = 6, Flags = flags, Target = target };
            if (!RegisterRawInputDevices(new[] { keyboard }, 1, (uint)Marshal.SizeOf<RawInputDevice>()))
            {
                throw new Win32Exception();
            }
        }

        private IntPtr WndProc(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (message == WM_INPUT)
            {
                var size = (uint)Marshal.SizeOf<RawKeyboardInput>();
                var readSize = GetRawInputData(lParam, RID_INPUT, out var input, ref size, (uint)Marshal.SizeOf<RawInputHeader>());
                if (readSize != uint.MaxValue && IsEscapePressed(input))
                {
                    _onPressed();
                }
            }

            return IntPtr.Zero;
        }

        private static bool IsEscapePressed(RawKeyboardInput input)
        {
            // Combinations such as Ctrl+Shift+Esc belong to Windows
            return input.Header.Type == RIM_TYPEKEYBOARD && input.VirtualKey == VK_ESCAPE && (input.Flags & RI_KEY_BREAK) == 0
                && !IsDown(VK_SHIFT) && !IsDown(VK_CONTROL) && !IsDown(VK_MENU);
        }

        private static bool IsDown(int virtualKey) => GetAsyncKeyState(virtualKey) < 0;
    }
}
