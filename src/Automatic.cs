#if AUTOMATIC
using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Pond
{
    internal sealed class Automatic
    {
        // Win64 INPUT begins its union at byte 8. The union must have space
        // for the larger MOUSEINPUT even for keyboard-only requests.
        [StructLayout(LayoutKind.Explicit,Size=40)]
        struct Input
        {
            [FieldOffset(0)] public uint type;
            [FieldOffset(10)] public ushort scan;
            [FieldOffset(12)] public uint flags;
        }
        [DllImport("user32.dll")] static extern uint SendInput(uint count,ref Input input,int size);
        bool held;
        public bool Held { get { return held; } }
        readonly Func<bool,bool> send;
        public Automatic() : this(SendKey) {}
        internal Automatic(Func<bool,bool> sender) { send=sender; }
        public void Set(IntPtr window,bool press)
        {
            if(press==held) return;
            if(press && (!Capture.Foreground(window) ||
                Capture.Down(Keys.C) || Capture.Down(Keys.ControlKey) ||
                Capture.Down(Keys.Menu) || Capture.Down(Keys.LWin) || Capture.Down(Keys.RWin))) return;
            if(!send(press))
                throw new InvalidOperationException("无法发送按键，请按一次 C 并关闭辅助。");
            held=press;
        }
        static bool SendKey(bool press)
        {
            Input input=new Input { type=1, scan=0x2e, flags=press?8u:10u };
            return SendInput(1,ref input,Marshal.SizeOf(typeof(Input)))==1;
        }
        public void Release() { Set(IntPtr.Zero,false); }
    }
}
#endif
