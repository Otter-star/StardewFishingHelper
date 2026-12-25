using System;
using System.Drawing;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.Graphics.Imaging;
using System.Runtime.InteropServices.WindowsRuntime;

namespace Pond
{
    // Windows Graphics Capture reads the game's own surface, including when
    // desktop blits return a frozen frame from a fullscreen swap chain.
    sealed class WindowFrames : IDisposable
    {
        [ComImport,Guid("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ItemInterop
        {
            void CreateForWindow(IntPtr hwnd,ref Guid iid,[MarshalAs(UnmanagedType.IInspectable)] out object item);
        }
        [ComImport,Guid("5B0D3235-4DBA-4D44-865E-8F1D0E4FD04D"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface BufferAccess
        {
            void GetBuffer(out IntPtr data,out uint capacity);
        }
        bool direct=true;
        public bool LastDirect { get; private set; }
        public string LastIssue { get; private set; }
        public int SourceWidth { get; private set; }
        public int SourceHeight { get; private set; }
        bool Miss(string reason) { LastIssue=reason; return false; }
        // Only map our own SoftwareBitmap, and only while its read lock is
        // alive. Source rows can be padded independently of the client size.
        internal static bool CopyRegion(SoftwareBitmap bitmap,int x,int y,Vision dest)
        {
            if(bitmap.BitmapPixelFormat!=BitmapPixelFormat.Bgra8 || x<0 || y<0 ||
               dest.W<=0 || dest.H<=0 || dest.W>bitmap.PixelWidth-x || dest.H>bitmap.PixelHeight-y)
                return false;
            using(var data=bitmap.LockBuffer(BitmapBufferAccessMode.Read))
            using(var reference=data.CreateReference())
            {
                var access=reference as BufferAccess;
                if(access==null) return false;
                IntPtr ptr; uint size;
                access.GetBuffer(out ptr,out size);
                var plane=data.GetPlaneDescription(0);
                long start=plane.StartIndex+(long)y*plane.Stride+4L*x;
                long end=start+(long)(dest.H-1)*plane.Stride+4L*dest.W;
                if(ptr==IntPtr.Zero || plane.Stride<4L*(x+dest.W) || start<0 ||
                    end>size || end>int.MaxValue) return false;
                for(int i=0;i<dest.H;i++)
                    Marshal.Copy(IntPtr.Add(ptr,(int)start+i*plane.Stride),dest.Pixels,i*dest.W,dest.W);
                return true;
            }
        }
        [DllImport("d3d11.dll")]
        static extern int D3D11CreateDevice(IntPtr adapter,int driver,IntPtr software,uint flags,IntPtr levels,
            uint count,uint sdk,out IntPtr device,IntPtr level,IntPtr context);
        [DllImport("d3d11.dll")]
        static extern int CreateDirect3D11DeviceFromDXGIDevice(IntPtr dxgi,[MarshalAs(UnmanagedType.IInspectable)] out object value);
        IDirect3DDevice device;
        Direct3D11CaptureFramePool pool;
        GraphicsCaptureSession session;
        int width, height;
        byte[] pixels;
        Windows.Storage.Streams.Buffer buffer;
        public WindowFrames(IntPtr window)
        {
            try
            {
                var interop=(ItemInterop)WindowsRuntimeMarshal.GetActivationFactory(typeof(GraphicsCaptureItem));
                Guid iid=new Guid("79C3F95B-31F7-4EC2-A464-632EF5D30760");
                object obj;
                interop.CreateForWindow(window,ref iid,out obj);
                GraphicsCaptureItem item=(GraphicsCaptureItem)obj;
                IntPtr d3d,dxgi=IntPtr.Zero;
                Marshal.ThrowExceptionForHR(D3D11CreateDevice(IntPtr.Zero,1,IntPtr.Zero,32,IntPtr.Zero,0,7,out d3d,IntPtr.Zero,IntPtr.Zero));
                try
                {
                    Guid id=new Guid("54EC77FA-1377-44E6-8C32-88FD5F44C84C");
                    Marshal.ThrowExceptionForHR(Marshal.QueryInterface(d3d,ref id,out dxgi));
                    Marshal.ThrowExceptionForHR(CreateDirect3D11DeviceFromDXGIDevice(dxgi,out obj));
                    device=(IDirect3DDevice)obj;
                }
                finally
                {
                    if(dxgi!=IntPtr.Zero) Marshal.Release(dxgi);
                    Marshal.Release(d3d);
                }
                width=item.Size.Width; height=item.Size.Height;
                SourceWidth=width; SourceHeight=height;
                pixels=new byte[checked(4*width*height)];
                buffer=new Windows.Storage.Streams.Buffer((uint)pixels.Length);
                pool=Direct3D11CaptureFramePool.CreateFreeThreaded(device,DirectXPixelFormat.B8G8R8A8UIntNormalized,2,item.Size);
                session=pool.CreateCaptureSession(item);
                session.StartCapture();
            }
            catch { Dispose(); throw; }
        }
        public bool Copy(Rectangle client,Rectangle area,Vision dest)
        {
            LastDirect=false;
            LastIssue=null;
            int border=Math.Max(0,(width-client.Width)/2);
            int x=area.X-client.X+border, y=area.Y-client.Y+Math.Max(0,height-client.Height-border);
            if(x<0 || y<0 || x+dest.W>width || y+dest.H>height) return Miss("bounds");
            bool narrow=dest.W<width/2;
            var frame=pool.TryGetNextFrame();
            if(frame==null) return Miss("empty");
            var newer=pool.TryGetNextFrame();
            if(newer!=null) { frame.Dispose(); frame=newer; }
            using(frame)
            {
                SourceWidth=frame.ContentSize.Width; SourceHeight=frame.ContentSize.Height;
                if(SourceWidth!=width || SourceHeight!=height) return Miss("size");
                var op=SoftwareBitmap.CreateCopyFromSurfaceAsync(frame.Surface);
                // Sleep(1) can cost a full display interval. Yield briefly
                // during tracking only, then fall back to sleeping.
                long start=Stopwatch.GetTimestamp();
                while(op.Status==Windows.Foundation.AsyncStatus.Started)
                {
                    long elapsed=Stopwatch.GetTimestamp()-start;
                    if(elapsed>=Stopwatch.Frequency/25) { op.Cancel(); return Miss("timeout"); }
                    if(narrow && elapsed<Stopwatch.Frequency/500) System.Threading.Thread.Yield();
                    else System.Threading.Thread.Sleep(1);
                }
                try
                {
                    if(op.Status!=Windows.Foundation.AsyncStatus.Completed) return Miss("copy");
                    using(var bitmap=op.GetResults())
                    {
                        if(narrow && direct)
                        {
                            try
                            {
                                if(CopyRegion(bitmap,x,y,dest)) { LastDirect=true; return true; }
                            }
                            catch(COMException) { }
                            catch(InvalidCastException) { }
                            catch(InvalidOperationException) { }
                            direct=false;
                        }
                        bitmap.CopyToBuffer(buffer);
                    }
                }
                finally { op.Close(); }
                using(var reader=Windows.Storage.Streams.DataReader.FromBuffer(buffer)) reader.ReadBytes(pixels);
            }
            for(int i=0;i<dest.H;i++)
                Buffer.BlockCopy(pixels,4*((y+i)*width+x),dest.Pixels,4*i*dest.W,4*dest.W);
            return true;
        }
        public void Dispose()
        {
            if(session!=null) session.Dispose();
            if(pool!=null) pool.Dispose();
            if(device!=null) device.Dispose();
        }
    }
}
