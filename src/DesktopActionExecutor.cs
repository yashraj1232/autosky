using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading;

namespace FreefallWin
{
    internal static class DesktopActionExecutor
    {
        private const uint InputMouse = 0;
        private const uint InputKeyboard = 1;
        private const uint MouseMove = 0x0001;
        private const uint MouseLeftDown = 0x0002;
        private const uint MouseLeftUp = 0x0004;
        private const uint MouseWheel = 0x0800;
        private const uint MouseAbsolute = 0x8000;
        private const uint KeyUp = 0x0002;
        private const uint KeyUnicode = 0x0004;

        public static void Execute(DesktopAction action, IntPtr targetWindow, uint targetProcessId)
        {
            if (action == null)
            {
                throw new ArgumentNullException("action");
            }

            FocusTarget(targetWindow, targetProcessId);
            switch (action.Type)
            {
                case "click":
                    Click(action);
                    return;
                case "type_text":
                    TypeText(action.Text);
                    return;
                case "key":
                    PressKey(action.Key);
                    return;
                case "scroll":
                    Scroll(action);
                    return;
                default:
                    throw new InvalidOperationException("This action type is not supported.");
            }
        }

        private static void FocusTarget(IntPtr targetWindow, uint targetProcessId)
        {
            if (targetWindow == IntPtr.Zero || !IsWindow(targetWindow) || !IsWindowVisible(targetWindow))
            {
                throw new InvalidOperationException("The captured target window is no longer available. Capture a new screen.");
            }

            uint currentProcessId;
            if (targetProcessId == 0 ||
                GetWindowThreadProcessId(targetWindow, out currentProcessId) == 0 ||
                currentProcessId != targetProcessId)
            {
                throw new InvalidOperationException("The captured target window changed. Capture a new screen before acting.");
            }

            if (!SetForegroundWindow(targetWindow))
            {
                throw new InvalidOperationException("Windows did not allow the captured target window to be focused. No input was sent.");
            }

            Thread.Sleep(120);
            if (GetForegroundWindow() != targetWindow)
            {
                throw new InvalidOperationException("The captured target window is no longer in front. No input was sent.");
            }
        }

        private static void Click(DesktopAction action)
        {
            var point = NormalizePoint(action);
            Send(
                MouseInput(point.X, point.Y, 0, MouseMove | MouseAbsolute),
                MouseInput(point.X, point.Y, 0, MouseLeftDown | MouseAbsolute),
                MouseInput(point.X, point.Y, 0, MouseLeftUp | MouseAbsolute));
        }

        private static void Scroll(DesktopAction action)
        {
            var point = NormalizePoint(action);
            Send(
                MouseInput(point.X, point.Y, 0, MouseMove | MouseAbsolute),
                MouseInput(point.X, point.Y, unchecked((uint)action.Delta), MouseWheel));
        }

        private static void TypeText(string text)
        {
            if (string.IsNullOrEmpty(text) || text.Length > 500)
            {
                throw new InvalidOperationException("Typed text must be between 1 and 500 characters.");
            }

            var inputs = new List<Input>(text.Length * 2);
            foreach (var character in text)
            {
                inputs.Add(KeyboardInput(0, character, KeyUnicode));
                inputs.Add(KeyboardInput(0, character, KeyUnicode | KeyUp));
            }

            Send(inputs.ToArray());
        }

        private static void PressKey(string key)
        {
            if (!PlanParser.IsAllowedKey(key))
            {
                throw new InvalidOperationException("This key is not on the approved key list.");
            }

            var inputs = new List<Input>(4);
            if (key.StartsWith("CTRL+", StringComparison.OrdinalIgnoreCase))
            {
                var letter = key.Substring(5);
                if (letter.Length != 1 || letter[0] < 'A' || letter[0] > 'Z')
                {
                    throw new InvalidOperationException("This key combination is not supported.");
                }

                inputs.Add(KeyboardInput(0x11, (char)0, 0));
                inputs.Add(KeyboardInput(letter[0], (char)0, 0));
                inputs.Add(KeyboardInput(letter[0], (char)0, KeyUp));
                inputs.Add(KeyboardInput(0x11, (char)0, KeyUp));
            }
            else
            {
                var virtualKey = GetVirtualKey(key);
                inputs.Add(KeyboardInput(virtualKey, (char)0, 0));
                inputs.Add(KeyboardInput(virtualKey, (char)0, KeyUp));
            }

            Send(inputs.ToArray());
        }

        private static ushort GetVirtualKey(string key)
        {
            switch (key.ToUpperInvariant())
            {
                case "ENTER": return 0x0D;
                case "TAB": return 0x09;
                case "ESC": return 0x1B;
                case "BACKSPACE": return 0x08;
                case "DELETE": return 0x2E;
                case "SPACE": return 0x20;
                case "UP": return 0x26;
                case "DOWN": return 0x28;
                case "LEFT": return 0x25;
                case "RIGHT": return 0x27;
                case "HOME": return 0x24;
                case "END": return 0x23;
                case "PAGEUP": return 0x21;
                case "PAGEDOWN": return 0x22;
                default: throw new InvalidOperationException("This key is not supported.");
            }
        }

        private static ScreenPoint NormalizePoint(DesktopAction action)
        {
            var screenWidth = GetSystemMetrics(0);
            var screenHeight = GetSystemMetrics(1);
            if (action.FrameWidth <= 0 || action.FrameHeight <= 0 ||
                action.X < 0 || action.Y < 0 ||
                action.X >= action.FrameWidth || action.Y >= action.FrameHeight ||
                screenWidth <= 0 || screenHeight <= 0)
            {
                throw new InvalidOperationException("The approved screen coordinate is no longer valid.");
            }

            return new ScreenPoint
            {
                X = (int)Math.Round((double)action.X * 65535 / Math.Max(1, action.FrameWidth - 1)),
                Y = (int)Math.Round((double)action.Y * 65535 / Math.Max(1, action.FrameHeight - 1))
            };
        }

        private static Input MouseInput(int x, int y, uint data, uint flags)
        {
            return new Input
            {
                Type = InputMouse,
                Data = new InputUnion
                {
                    Mouse = new MouseInputData
                    {
                        X = x,
                        Y = y,
                        MouseData = data,
                        Flags = flags
                    }
                }
            };
        }

        private static Input KeyboardInput(ushort virtualKey, char scanCode, uint flags)
        {
            return new Input
            {
                Type = InputKeyboard,
                Data = new InputUnion
                {
                    Keyboard = new KeyboardInputData
                    {
                        VirtualKey = virtualKey,
                        ScanCode = scanCode,
                        Flags = flags
                    }
                }
            };
        }

        private static void Send(params Input[] inputs)
        {
            var sent = SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(Input)));
            if (sent != inputs.Length)
            {
                throw new Win32Exception(
                    Marshal.GetLastWin32Error(),
                    "Windows did not accept the full input action. Check the target app's permissions.");
            }

            Thread.Sleep(120);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Input
        {
            public uint Type;
            public InputUnion Data;
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct InputUnion
        {
            [FieldOffset(0)]
            public MouseInputData Mouse;

            [FieldOffset(0)]
            public KeyboardInputData Keyboard;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MouseInputData
        {
            public int X;
            public int Y;
            public uint MouseData;
            public uint Flags;
            public uint Time;
            public UIntPtr ExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct KeyboardInputData
        {
            public ushort VirtualKey;
            public char ScanCode;
            public uint Flags;
            public uint Time;
            public UIntPtr ExtraInfo;
        }

        private struct ScreenPoint
        {
            public int X;
            public int Y;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint count, Input[] inputs, int inputSize);

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int index);

        [DllImport("user32.dll")]
        private static extern bool IsWindow(IntPtr handle);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr handle);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr handle);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr handle, out uint processId);
    }
}
