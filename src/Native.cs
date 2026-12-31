using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.ComponentModel;

namespace Lunar
{
    internal static class Win
    {
        internal const int WS_EX_NOACTIVATE=0x08000000, WS_EX_TOOLWINDOW=0x80, WS_EX_LAYERED=0x80000, WS_EX_TOPMOST=8,
            WS_EX_TRANSPARENT=0x20, WS_POPUP=unchecked((int)0x80000000);
        internal const int SWP_NOSIZE=1,SWP_NOMOVE=2,SWP_NOZORDER=4,SWP_NOACTIVATE=16,SWP_SHOWWINDOW=64,SWP_HIDEWINDOW=128;
        internal const int WM_MOUSEACTIVATE=0x0021,WM_NCHITTEST=0x84, WM_MOUSEMOVE=0x200, WM_LBUTTONDOWN=0x201,
            WM_LBUTTONUP=0x202, WM_RBUTTONUP=0x205, WM_RBUTTONDOWN=0x204,WM_DPICHANGED=0x2E0,
            WM_DISPLAYCHANGE=0x7E, WM_SETTINGCHANGE=0x1A, WM_SETCURSOR=0x20, WM_CLOSE=0x10;
        internal const int MA_NOACTIVATE=3, HTTRANSPARENT=-1;
        [DllImport("user32.dll")] internal static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] internal static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] internal static extern bool GetCursorPos(out Point point);
        [DllImport("user32.dll")] internal static extern IntPtr SetCursor(IntPtr cursor);
        [DllImport("user32.dll")] internal static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int w,int h,int flags);
        [DllImport("user32.dll")] internal static extern int GetWindowLong(IntPtr hwnd,int offset);
        [DllImport("user32.dll")] internal static extern int SetWindowLong(IntPtr hwnd,int offset,int value);
        [DllImport("user32.dll")] internal static extern IntPtr MonitorFromPoint(Point p, int flags);
        [DllImport("shcore.dll")] internal static extern int GetDpiForMonitor(IntPtr monitor,int type,out uint x,out uint y);
        [DllImport("user32.dll")] internal static extern bool GetLastInputInfo(ref InputTime info);
        [DllImport("user32.dll")] internal static extern IntPtr GetDC(IntPtr hwnd);
        [DllImport("user32.dll")] internal static extern int ReleaseDC(IntPtr hwnd,IntPtr dc);
        [DllImport("gdi32.dll")] internal static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] internal static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] internal static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
        [DllImport("gdi32.dll")] internal static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll",SetLastError=true)] internal static extern IntPtr CreateDIBSection(IntPtr dc,ref DibInfo info,uint usage,out IntPtr bits,IntPtr section,uint offset);
        [DllImport("user32.dll",SetLastError=true)]
        internal static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr target, ref Point dest,ref Size size,
            IntPtr src,ref Point origin,int key,ref Blend blend,int flags);

        [StructLayout(LayoutKind.Sequential)]
        internal struct InputTime {internal uint size, timestamp;}
        [StructLayout(LayoutKind.Sequential,Pack=1)]
        internal struct Blend {internal byte op,flags,alpha,format;}
        [StructLayout(LayoutKind.Sequential)]
        internal struct DibInfo {
            internal int size,width,height; internal ushort planes,depth;
            internal int compression,bytes,xppm,yppm,used,important;
        }
        internal static bool Down(int vk) {return (GetAsyncKeyState(vk)&0x8000)!=0;}
        internal static long Inactive()
        {
            InputTime i=new InputTime{size=8};
            return GetLastInputInfo(ref i) ? unchecked((uint)Environment.TickCount-i.timestamp) : 0;
        }
        internal static float Scale(Point p)
        {
            uint x,y;
            if(GetDpiForMonitor(MonitorFromPoint(p,2),0,out x,out y)==0 && x>0) return x/96f;
            return 1f;
        }
        internal static Point ClientPoint(IntPtr param)
        {
            long value=param.ToInt64();
            return new Point(unchecked((short)value),unchecked((short)(value>>16)));
        }
        internal static Point Clamp(Point pt,Size sz, Rectangle work)
        {
            return new Point(Math.Max(work.Left,Math.Min(work.Right-sz.Width,pt.X)),
                             Math.Max(work.Top,Math.Min(work.Bottom-sz.Height,pt.Y)));
        }
    }

    // A persistent, premultiplied BGRA DIB prevents allocating a new HBITMAP per frame.
    internal sealed class Surface : IDisposable
    {
        internal readonly Size Size;
        internal readonly Bitmap Bitmap;
        readonly IntPtr memory, dib, previous;
        internal Surface(Size size)
        {
            Size=size; memory=Win.CreateCompatibleDC(IntPtr.Zero);
            var info=new Win.DibInfo {size=40,width=size.Width,height=-size.Height,planes=1,depth=32};
            IntPtr bits;
            dib=Win.CreateDIBSection(memory,ref info,0,out bits,IntPtr.Zero,0);
            if(dib==IntPtr.Zero){Win.DeleteDC(memory);throw new Win32Exception();}
            previous=Win.SelectObject(memory,dib);
            Bitmap=new Bitmap(size.Width,size.Height,size.Width*4,PixelFormat.Format32bppPArgb,bits);
        }
        internal bool Present(IntPtr handle,Point at,byte alpha)
        {
            var src=new Point();
            var size=Size;
            var blend=new Win.Blend{alpha=alpha,format=1};
            return Win.UpdateLayeredWindow(handle,IntPtr.Zero,ref at,ref size,memory,ref src,0,ref blend,2);
        }
        public void Dispose()
        {
            Bitmap.Dispose();Win.SelectObject(memory,previous);Win.DeleteObject(dib);Win.DeleteDC(memory);
        }
    }

    // Never call Form.Show, Activate, Focus, SetCapture or SetForegroundWindow on an overlay.
    internal abstract class Overlay : NativeWindow, IDisposable
    {
        Surface buffer;
#if TEST
        internal Color TestPixel(int x,int y){return buffer.Bitmap.GetPixel((int)Math.Round(Zoom*x),(int)Math.Round(Zoom*y));}
#endif
        internal bool Visible {get; private set;}
        internal bool Presented {get;private set;}
        internal bool Ready {get{return Visible&&Presented&&Win.IsWindowVisible(Handle);}}
        internal Rectangle Bounds {get;private set;}
        internal float Zoom {get;private set;}
        internal bool Through {get;private set;}
        internal Action ScreensChanged;
        internal Action Closing;
        internal bool Hand=true;
        readonly string title;
        byte lastAlpha;
        protected Overlay(string title,bool top=true)
        {
            this.title=title;
            CreateLayer(top);
        }
        void CreateLayer(bool top)
        {
            CreateHandle(new CreateParams{
                Caption=title, Style=Win.WS_POPUP, ExStyle=Win.WS_EX_TOOLWINDOW|Win.WS_EX_NOACTIVATE|Win.WS_EX_LAYERED
                    |(top?Win.WS_EX_TOPMOST:0)|(Through?Win.WS_EX_TRANSPARENT:0),
                X=0,Y=0,Width=1,Height=1
            });
        }
        internal void PassThrough(bool value)
        {
            if(Through==value)return;
            Through=value;
            int style=Win.GetWindowLong(Handle,-20);
            Win.SetWindowLong(Handle,-20,Through?(style|Win.WS_EX_TRANSPARENT):(style&~Win.WS_EX_TRANSPARENT));
        }
        internal void Show(bool top)
        {
            int flags=Win.SWP_NOMOVE|Win.SWP_NOSIZE|Win.SWP_NOACTIVATE|Win.SWP_SHOWWINDOW;
            var order=new IntPtr(top?-1:-2);
            Win.SetWindowPos(Handle,order,0,0,0,0,flags);
            // The first window of a background launch can ignore a later change in Z order.
            // Recreate only this surface once on an explicit mode change if it was ignored.
            if(Visible && buffer!=null && IsTopmost!=top){
                DestroyHandle();
                CreateLayer(top);
                Presented=buffer.Present(Handle,Bounds.Location,lastAlpha);
                Win.SetWindowPos(Handle,order,0,0,0,0,flags);
            }
            Visible=true;
        }
        bool IsTopmost {get{return (Win.GetWindowLong(Handle,-20)&Win.WS_EX_TOPMOST)!=0;}}
        internal void EnsureTopmost()
        {
            // Some shell transitions remove the topmost bit after a successful first show.
            // A correctly placed window should never be reordered relative to other floating windows.
            if(Visible && !IsTopmost)
                Win.SetWindowPos(Handle,new IntPtr(-1),0,0,0,0,Win.SWP_NOMOVE|Win.SWP_NOSIZE|Win.SWP_NOACTIVATE);
        }
        internal void Hide()
        {
            if(!Visible)return;
            Win.SetWindowPos(Handle,IntPtr.Zero,0,0,0,0,Win.SWP_NOMOVE|Win.SWP_NOSIZE|Win.SWP_NOZORDER|Win.SWP_NOACTIVATE|Win.SWP_HIDEWINDOW);
            Visible=false;
        }
        internal void MoveTo(Point where)
        {
            if(where==Bounds.Location)return;
            Bounds=new Rectangle(where,Bounds.Size);
            Win.SetWindowPos(Handle,IntPtr.Zero,where.X,where.Y,0,0,Win.SWP_NOSIZE|Win.SWP_NOACTIVATE|Win.SWP_NOZORDER);
        }
        protected void DrawTo(Rectangle bounds,float zoom, int opacity,Action<Graphics> paint)
        {
            Bounds=bounds;Zoom=zoom;
            if(buffer==null || bounds.Size!=buffer.Size){
                if(buffer!=null)buffer.Dispose();
                buffer=new Surface(bounds.Size);
            }
            using(var g=Graphics.FromImage(buffer.Bitmap)){
                g.Clear(Color.Transparent);
                g.ScaleTransform(zoom,zoom);
                paint(g);
            }
            lastAlpha=(byte)Math.Round(opacity*2.55);
            Presented=buffer.Present(Handle,bounds.Location,lastAlpha);
        }
        protected override void WndProc(ref Message m)
        {
            switch(m.Msg){
                case Win.WM_MOUSEACTIVATE: m.Result=new IntPtr(Win.MA_NOACTIVATE);return;
                case Win.WM_NCHITTEST: if(Through){m.Result=new IntPtr(Win.HTTRANSPARENT);return;}break;
                case Win.WM_SETCURSOR:
                    if(!Through){Win.SetCursor((Hand?Cursors.Hand:Cursors.SizeAll).Handle);m.Result=new IntPtr(1);return;}break;
                case Win.WM_DPICHANGED: case Win.WM_DISPLAYCHANGE: case Win.WM_SETTINGCHANGE:
                    if(ScreensChanged!=null)ScreensChanged();return;
                case Win.WM_CLOSE: if(Closing!=null)Closing();return;
                case Win.WM_MOUSEMOVE: case Win.WM_LBUTTONDOWN: case Win.WM_RBUTTONDOWN:
                case Win.WM_LBUTTONUP: case Win.WM_RBUTTONUP:
                    if(!Through){
                        var client=Win.ClientPoint(m.LParam);
                        Mouse(m.Msg,client,new Point(client.X+Bounds.Left,client.Y+Bounds.Top));
                    }
                    return;
            }
            base.WndProc(ref m);
        }
        protected abstract void Mouse(int message,Point client, Point screen);
        public void Dispose()
        {
            if(Handle!=IntPtr.Zero)DestroyHandle();
            if(buffer!=null){buffer.Dispose();buffer=null;}
        }
    }

    internal sealed class PetLayer:Overlay
    {
        internal Action<int,Point,Point> OnMouse;
        internal Action<IntPtr> OnKeyboard;
        internal Action OnDeviceChange;
        protected override void WndProc(ref Message m)
        {
            if(m.Msg==0x00FF && OnKeyboard!=null)OnKeyboard(m.LParam);
            if((m.Msg==0x00FE || m.Msg==0x0218) && OnDeviceChange!=null)OnDeviceChange();
            base.WndProc(ref m);
        }
        internal PetLayer(bool top):base("Lunar · 桌宠",top){}
        internal void Paint(Rectangle rect,float zoom,int opacity,Layout layout,Art art,Pose pose,LiveKeys lights)
        {
            DrawTo(rect,zoom,opacity,g=>layout.Paint(g,art,pose,lights,zoom));
        }
        protected override void Mouse(int message, Point client, Point screen)
        {
            if(OnMouse!=null)OnMouse(message,client,screen);
        }
    }
}
