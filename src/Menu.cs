using System;
using System.Drawing;
using System.Windows.Forms;

namespace Lunar
{
    internal enum Command { Settings, Keys, Top, Through, Home, Exit }

    // A normal context menu activates its owner. This menu is another non-activating layer.
    internal sealed class QuickMenu:Overlay
    {
        static readonly string[] names={"桌宠设置","显示键位","始终置顶","鼠标穿透","移回主屏","退出 Lunar"};
        static readonly string[] icons={"\uE713","\uE765","\uE718","\uE7C9","\uE80F","\uE7E8"};
        internal Action<Command> Choose;
        readonly Options options;
        readonly Art art;
        const int width=192, height=266, first=50, interval=34;
        int hover=-1, pressed=-1;
        long limit;
        bool waitUp;
        internal QuickMenu(Options options,Art art):base("Lunar · 菜单")
        {
            this.options=options;this.art=art;Closing=Hide;
        }
        internal void Open(Point screen,long now)
        {
            hover=pressed=-1;
            limit=now+10500;
            float z=Win.Scale(screen);
            var size=new Size((int)Math.Ceiling(width*z),(int)Math.Ceiling(height*z));
            var area=Screen.FromPoint(screen).WorkingArea;
            Point at=new Point(screen.X-10,screen.Y-9);
            if(at.Y+size.Height>area.Bottom) at.Y=screen.Y-size.Height+9;
            if(at.X+size.Width>area.Right) at.X=screen.X-size.Width+11;
            var rect=new Rectangle(Win.Clamp(at,size,area),size);
            DrawTo(rect,z,100,Render);
            Show(true); waitUp=true;
        }
        internal void Tick(long now)
        {
            Point cursor;
            if(!Visible || !Win.GetCursorPos(out cursor))return;
            bool down=Win.Down(1)||Win.Down(2);
            if(!down)waitUp=false;
            if(Bounds.Contains(cursor)) limit=now+7500;
            else {
                Hover(-1);
                if((down && !waitUp)||now>limit)Hide();
            }
        }
        void Hover(int index)
        {
            if(hover==index)return;
            hover=index; DrawTo(Bounds,Zoom,100,Render);
        }
        protected override void Mouse(int message,Point client,Point screen)
        {
            int x=(int)(client.X/Zoom),y=(int)(client.Y/Zoom);
            int index=(y>=first && y<first+interval*names.Length && x>=9 && x<=width-9)?(y-first)/interval:-1;
            if(message==Win.WM_MOUSEMOVE) Hover(index);
            if(message==Win.WM_RBUTTONDOWN) Hide();
            if(message==Win.WM_LBUTTONDOWN) pressed=index;
            if(message==Win.WM_LBUTTONUP && index==pressed && index>=0){
                Hide(); if(Choose!=null)Choose((Command)index);
            }
        }
        internal void Render(Graphics g)
        {
            Draw.Configure(g);
            for(int i=1;i<=6;i++) Draw.Box(g,new RectangleF(8-i,10-i,width-16+2*i,height-16+2*i),12+i,Color.FromArgb(8,20,24,55));
            Draw.Box(g,new RectangleF(6,5,width-12,height-13),14,Draw.Rgb(0xFAFAFF));
            using(var bold=new Font("Microsoft YaHei UI",14,FontStyle.Bold,GraphicsUnit.Pixel))
            using(var font=new Font("Microsoft YaHei UI",13,FontStyle.Regular,GraphicsUnit.Pixel))
            using(var icon=new Font("Segoe MDL2 Assets",14,FontStyle.Regular,GraphicsUnit.Pixel))
            using(var line=new Pen(Draw.Rgb(0xE5E5EF))){
                g.DrawImage(art.Frame(0,0),new RectangleF(18,9,31,34));
                Draw.Label(g,"Lunar",bold,new RectangleF(56,9,width-76,34),Draw.Rgb(0x222648),false);
                g.DrawLine(line,20,46,width-20,46);
                g.DrawLine(line,20,first+interval*5,width-20,first+interval*5);
                for(int i=0;i<names.Length;i++){
                    int y=first+i*interval;
                    if(i==hover) Draw.Box(g,new RectangleF(12,y+1,width-24,interval-2),7,Draw.Rgb(i==5?0xFBE7EC:0xEAE8FF));
                    Color label=Draw.Rgb(i==5?0xAC3C59:(i==hover?0x503ED2:0x323553));
                    Draw.Label(g,icons[i],icon,new RectangleF(17,y,28,interval),label);
                    Draw.Label(g,names[i],font,new RectangleF(51,y,width-78,interval),label,false);
                    if((i==1 && options.KeysOn)||(i==2 && options.Top)||(i==3 && options.Through))
                        Draw.Label(g,"\uE73E",icon,new RectangleF(width-44,y,26,interval),Draw.Rgb(0x6455D9));
                }
            }
        }
    }
}
