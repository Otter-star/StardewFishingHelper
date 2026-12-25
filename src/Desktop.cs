using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Pond
{
    internal sealed class Capture : IDisposable
    {
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out int id);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr hwnd,out Rectangle bounds);
        [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr hwnd,ref Point pt);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr context);
        public static void SetDpi()
        {
            try { if(SetProcessDpiAwarenessContext(new IntPtr(-4))) return; }
            catch(EntryPointNotFoundException) {}
            SetProcessDPIAware();
        }
        public static bool Down(Keys key) { return GetAsyncKeyState((int)key)<0; }
        public static bool Foreground(IntPtr handle)
        {
            return handle!=IntPtr.Zero && GetForegroundWindow()==handle;
        }
        Process foreground;
        public bool Game(out IntPtr window, out Rectangle bounds)
        {
            window=GetForegroundWindow(); bounds=Rectangle.Empty;
            int pid;
            if(window==IntPtr.Zero || GetWindowThreadProcessId(window,out pid)==0) return false;
            try
            {
                if(foreground==null || foreground.Id!=pid || foreground.HasExited)
                {
                    if(foreground!=null) foreground.Dispose();
                    foreground=null;
                    foreground=Process.GetProcessById(pid);
                }
                string name=foreground.ProcessName;
                if(!string.Equals(name,"Stardew Valley",StringComparison.OrdinalIgnoreCase)
                     && !string.Equals(name,"StardewModdingAPI",StringComparison.OrdinalIgnoreCase)) return false;
            }
            catch(ArgumentException) { return false; }
            catch(InvalidOperationException) { return false; }
            catch(System.ComponentModel.Win32Exception) { return false; }
            Point pt=Point.Empty;
            if(!GetClientRect(window,out bounds) || !ClientToScreen(window,ref pt)) return false;
            bounds.Location=pt;
            return bounds.Width>=600 && bounds.Height>=430 && bounds.Width<=8192 && bounds.Height<=4320;
        }
        Bitmap bmp;
        Graphics graphics;
        Vision pixels;
        WindowFrames frames;
        public string LastIssue { get; private set; }
        public int SourceWidth { get { return frames==null?client.Width:frames.SourceWidth; } }
        public int SourceHeight { get { return frames==null?client.Height:frames.SourceHeight; } }
        public bool LastDirect { get { return frames!=null && frames.LastDirect; } }
        Rectangle client;
        public bool Start(IntPtr window,Rectangle bounds)
        {
            Stop();
            FreeBitmap();
            client=bounds;
            try { frames=new WindowFrames(window); return true; }
            catch { return false; }
        }
        public void Stop()
        {
            if(frames!=null) frames.Dispose();
            frames=null;
        }
        public Vision Grab(Rectangle region)
        {
            LastIssue=null;
            if(frames!=null)
            {
                if(pixels==null || pixels.W!=region.Width || pixels.H!=region.Height)
                    pixels=new Vision(region.Width,region.Height);
                try
                {
                    if(frames.Copy(client,region,pixels)) return pixels;
                    LastIssue=frames.LastIssue;
                }
                catch(COMException) { LastIssue="com"; }
                catch(InvalidOperationException) { LastIssue="surface"; }
                return null;
            }
            if(bmp==null || bmp.Size!=region.Size)
            {
                FreeBitmap();
                bmp=new Bitmap(region.Width,region.Height,PixelFormat.Format32bppRgb);
                graphics=Graphics.FromImage(bmp);
                pixels=new Vision(region.Width,region.Height);
            }
            graphics.CopyFromScreen(region.Location,Point.Empty,region.Size,CopyPixelOperation.SourceCopy);
            BitmapData bits=bmp.LockBits(new Rectangle(Point.Empty,region.Size),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
            try { Marshal.Copy(bits.Scan0,pixels.Pixels,0,pixels.Pixels.Length); }
            finally { bmp.UnlockBits(bits); }
            return pixels;
        }
        public void Dispose()
        {
            if(foreground!=null) foreground.Dispose();
            foreground=null;
            Stop();
            FreeBitmap();
        }
        void FreeBitmap()
        {
            if(graphics!=null) graphics.Dispose();
            if(bmp!=null) bmp.Dispose();
            graphics=null; bmp=null; pixels=null;
        }
    }

    // A separate non-activating click-through window outside the gauge.
    internal sealed class Hint : Form
    {
        public Hint()
        {
            FormBorderStyle=FormBorderStyle.None;
            StartPosition=FormStartPosition.Manual;
            ShowInTaskbar=false; TopMost=true; DoubleBuffered=true;
            Opacity=0.96;
            BackColor=Color.FromArgb(22,46,53);
            ClientSize=new Size(124,52);
            Font=new Font("Microsoft YaHei UI",16,FontStyle.Bold);
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams p=base.CreateParams;
                p.ExStyle|=0x080800A0;
                return p;
            }
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            TextRenderer.DrawText(e.Graphics,Text,Font,ClientRectangle,ForeColor,
                TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
        }
        public void Display(Rectangle game,int x,int y,string label,Color color,int clearance=0)
        {
            int dx=x+Math.Max(76,clearance);
            if(dx+Width>game.Width) dx=x-Width-88;
            Location=new Point(game.Left+Math.Max(0,dx),game.Top+Math.Max(0,Math.Min(y,game.Height-Height)));
            if(Text!=label) { Text=label; ForeColor=color; Invalidate(); }
            if(!Visible) Show();
        }
    }
}
