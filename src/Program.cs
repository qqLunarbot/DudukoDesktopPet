using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Diagnostics;
using System.Runtime.Versioning;
using System.Reflection;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
using Wpf=System.Windows;

[assembly:TargetFramework(".NETFramework,Version=v4.8")]
[assembly:AssemblyProduct("Lunar 桌宠")]
[assembly:AssemblyTitle("Lunar 桌宠")]
[assembly:AssemblyDescription("Lunar · 本地桌宠与实时键位显示")]
[assembly:AssemblyVersion("1.4.1.0")]

namespace Lunar
{
    internal static class Program
    {
        [STAThread]
        internal static void Main(string[] args)
        {
            bool takeover=args.Length==2 && args[0]=="--game-mode";
            bool atLogin=args.Length==1&&args[0]==StartupLink.Argument;
            if(args.Length!=0&&!takeover&&!atLogin)return;
            if(takeover&&!GameMode.IsAdministrator())return;
            using(var signal=takeover?Handover.Receive(args[1]):null){
            if(takeover&&signal==null)return;
            bool first;
            using(var wake=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\Lunar_Deskpet_2aad93a9",out first)){
                if(takeover && first)return;
                if(!takeover&&!first){if(!atLogin)wake.Set();return;}
                var app=new Wpf.Application{ShutdownMode=Wpf.ShutdownMode.OnExplicitShutdown};
                var prefs=Preferences.ForUser(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
                using(var host=new DesktopPet(prefs,wake)){
                    app.Startup+=(s,e)=>{
                        host.Start();
                        if(takeover){
                            if(!host.Game.Enabled||!host.Layer.Ready){app.Shutdown();return;}
                            host.OpenSettings(true);
                            if(!signal.Confirm()){app.Shutdown();return;}
                        }
                    };
                    app.Run();
                }
            }
            }
        }
    }

    internal sealed class DesktopPet:IDisposable
    {
        readonly EventWaitHandle wake;
        readonly Preferences prefs;
        internal readonly Options Opt;
        internal readonly Art Artwork=new Art();
        internal readonly PetLayer Layer;
        internal readonly QuickMenu Menu;
        internal readonly Motion Animator=new Motion();
        internal readonly LiveKeys Lights=new LiveKeys();
        internal readonly KeyInput Input;
        internal readonly GameMode Game=new GameMode(GameMode.IsAdministrator());
        internal Layout View;
        internal PanelWindow Panel;
        readonly DispatcherTimer timer=new DispatcherTimer(DispatcherPriority.Normal);
        readonly Stopwatch clock=Stopwatch.StartNew();
        readonly Func<int,bool> readKey=Win.Down;
        readonly int leftButton=Forms.SystemInformation.MouseButtonsSwapped?2:1;
        Forms.NotifyIcon tray;
        Icon icon;
        bool holding, dragging, dirty=true, pendingSave, top, ended;
        long saveAt,checkDisplayAt=-1, nextSleepCheck, inactive,lastUI,nextLayerCheck;
        Point press,initial;
        Pose current;
        float zoom;
        Size size;
        Rectangle area;
        IntPtr monitor;
        internal DesktopPet(Preferences preferences,EventWaitHandle wake)
        {
            this.wake=wake; prefs=preferences;
            Opt=prefs.Read(); View=new Layout(Opt);Layer=new PetLayer(Opt.Top);Menu=new QuickMenu(Opt,Artwork);
            Menu.Choose=cmd=>Dispatcher.CurrentDispatcher.BeginInvoke(new Action(()=>Execute(cmd)));
            Layer.OnMouse=Mouse;
            Input=new KeyInput(Lights,OnKeyChange);
            Layer.OnKeyboard=Input.Receive;
            Layer.OnDeviceChange=()=>{Input.Reset();dirty=true;};
            Layer.Closing=()=>Dispatcher.CurrentDispatcher.BeginInvoke(new Action(Exit));
            Layer.ScreensChanged=()=>checkDisplayAt=clock.ElapsedMilliseconds+220;
            Game.Replaced=Exit;
            Game.Updated=()=>{if(Panel!=null)Panel.UpdateGame();};
        }
        internal void Start()
        {
            icon=Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
            tray=new Forms.NotifyIcon{Icon=icon,Text=Game.Enabled?"Lunar 桌宠  ·  游戏模式（管理员）":"Lunar 桌宠  ·  单击设置，右键菜单",Visible=true};
            tray.MouseUp+=(s,e)=>{
                if(e.Button==Forms.MouseButtons.Right)Menu.Open(Forms.Cursor.Position,clock.ElapsedMilliseconds);
                if(e.Button==Forms.MouseButtons.Left)OpenSettings();
            };
            Place();
            Animator.Wave(clock.ElapsedMilliseconds);
            timer.Interval=TimeSpan.FromMilliseconds(15);timer.Tick+=Tick;timer.Start();
        }
        internal void Place()
        {
            if(!Opt.Placed)Home();else Apply(false);
        }
        internal void Home()
        {
            var work=Forms.Screen.PrimaryScreen.WorkingArea;
            Opt.X=work.Left+work.Width/2; Opt.Y=work.Top+work.Height/2;
            Measure(true);
            int gap=(int)(30*Win.Scale(new Point(Opt.X,Opt.Y)));
            Opt.X=work.Right-size.Width/2-gap; Opt.Y=work.Bottom-size.Height+CenterY-gap;
            Opt.Placed=true;
            Apply(true);
        }
        int CenterY {get{return (int)Math.Round(Layout.AnchorY*zoom);}}
        Point Corner {get{return new Point(Opt.X-size.Width/2,Opt.Y-CenterY);}}
        void Measure(bool force)
        {
            Point center=new Point(Opt.X,Opt.Y);
            IntPtr mon=Win.MonitorFromPoint(center,2);
            if(!force && mon==monitor)return;
            monitor=mon;
            area=Forms.Screen.FromPoint(center).WorkingArea;
            zoom=Win.Scale(center)*(Opt.Size/100f);
            zoom=Math.Min(zoom,Math.Min((area.Width-4f)/View.Width,(area.Height-4f)/View.Height));
            zoom=Math.Max(0.2f,zoom);
            size=new Size((int)Math.Ceiling(zoom*View.Width),(int)Math.Ceiling(zoom*View.Height));
            dirty=true;
        }
        void KeepVisible()
        {
            Point pt=Win.Clamp(Corner,size,area);
            Opt.X=pt.X+size.Width/2;
            Opt.Y=pt.Y+CenterY;
        }
        internal void Apply(bool save)
        {
            Layout next=new Layout(Opt);
            View=next;
            if(Opt.Through && holding) EndDrag(clock.ElapsedMilliseconds,false);
            Layer.PassThrough(Opt.Through);
            Input.Configure(Layer.Handle,View.Mapped);
            Measure(true);KeepVisible();
            if(Panel!=null)Panel.Refresh();
            Refresh(clock.ElapsedMilliseconds);
            if(top!=Opt.Top||!Layer.Visible){
                Layer.Show(top=Opt.Top);
                Input.Configure(Layer.Handle,View.Mapped);
            }
            if(Panel!=null)Panel.InputStatus(Input.Registered);
            if(save)QueueSave();
        }
        void QueueSave(){saveAt=clock.ElapsedMilliseconds+270;pendingSave=true;}
        internal void Save()
        {
            pendingSave=false;
            bool ok=prefs.Write(Opt);
            if(Panel!=null)Panel.Saved(ok);
        }
        internal void StartGame()
        {
            if(Game.Enabled||Game.Busy)return;
            if(pendingSave)Save();
            Game.Launch();
        }
        internal void Execute(Command cmd)
        {
            switch(cmd){
                case Command.Settings: OpenSettings();return;
                case Command.Keys: Opt.KeysOn=!Opt.KeysOn;break;
                case Command.Top: Opt.Top=!Opt.Top;break;
                case Command.Through: Opt.Through=!Opt.Through;break;
                case Command.Home: Home();return;
                case Command.Exit: Exit();return;
            }
            Apply(true);
        }
        internal void OpenSettings(bool showMode=false)
        {
            if(ended)return;
            Menu.Hide();
            if(Panel==null){
                Panel=new PanelWindow(Opt,Artwork,()=>Apply(true),Home,()=>Animator.Wave(clock.ElapsedMilliseconds));
                Panel.BindGame(Game,StartGame);
                Panel.Window.Closed+=(s,e)=>{Panel=null;};
                Panel.InputStatus(Input.Registered);
                Panel.Preview(current,Lights);
            }
            var w=Panel.Window;
            if(w.WindowState==Wpf.WindowState.Minimized)w.WindowState=Wpf.WindowState.Normal;
            if(showMode){Panel.Page(false,false,true);w.ShowActivated=false;}
            if(!w.IsVisible)w.Show();
            if(!showMode)w.Activate();
        }
        internal void Mouse(int msg, Point client,Point pt)
        {
            long now=clock.ElapsedMilliseconds;
            if(msg==Win.WM_RBUTTONUP && !holding){ Menu.Open(pt,now);return; }
            if(msg==Win.WM_LBUTTONDOWN){
                Menu.Hide();press=pt;initial=new Point(Opt.X,Opt.Y);
                holding=true;dragging=false;
            }
            if(msg==Win.WM_MOUSEMOVE){
                if(holding) Track(pt,now);
                else if(Opt.Look && client.Y<Layout.Foot*zoom)
                    Animator.LookAt((int)((pt.X-Opt.X)/zoom),(int)((pt.Y-Opt.Y)/zoom),now);
            }
            if(msg==Win.WM_LBUTTONUP && holding){Track(pt,now);EndDrag(now,true);}
        }
        // A background window cannot rely on capture. Follow the pointer only during a drag.
        internal void Track(Point pt,long now)
        {
            if(!holding)return;
            var dx=pt.X-press.X;var dy=pt.Y-press.Y;
            if(!dragging){
                if(Math.Abs(dx)+Math.Abs(dy)<Math.Max(4,4*zoom))return;
                Animator.StartDrag(press,now);dragging=true;Layer.Hand=false;
            }
            Animator.Move(pt,now);
            Opt.X=initial.X+dx;Opt.Y=initial.Y+dy;
            Measure(false);
            if(!dirty)Layer.MoveTo(Corner);
        }
        internal void EndDrag(long now,bool wave)
        {
            if(dragging){Animator.Drop(now);KeepVisible();dirty=true;QueueSave();}
            else if(wave)Animator.Wave(now);
            holding=dragging=false;Layer.Hand=true;
        }
        void Refresh(long now)
        {
            if(dirty)Animator.Aim=Opt.Aim ? Lights.Aim():-1;
            long rest=holding||Lights.Count>0?0:inactive;
            var pose=Animator.Get(now,rest,Opt.Idle,Opt.Look);
            int planets=Animator.PlanetTick(now);
            pose.OrbitTick=Opt.Orbit?planets:0;
            if(!dirty && current.Equals(pose))return;
            current=pose;dirty=false;
            Layer.Paint(new Rectangle(Corner,size),zoom,Opt.Opacity,View,Artwork,current,Lights);
            if(Panel!=null && Panel.Window.IsVisible && Panel.Window.WindowState!=Wpf.WindowState.Minimized)
                Panel.Preview(pose,Lights);
        }
        void OnKeyChange(Key start)
        {
            if(ended || View.Mapped.Count==0)return;
            long now=clock.ElapsedMilliseconds;
            inactive=0;nextSleepCheck=now+120;
            if(Opt.React && start!=null && !Motion.IsDirection(start) && (!Opt.Aim || start.Name=="Space" || Lights.Aim()<0))
                Animator.Type(start,now);
            dirty=true;
            Refresh(now);
        }
        internal void Tick(object sender,EventArgs args)
        {
            if(ended)return;
            long now=clock.ElapsedMilliseconds;
            if(checkDisplayAt>=0 && now>=checkDisplayAt && !holding){
                checkDisplayAt=-1;Menu.Hide();Measure(true);KeepVisible();QueueSave();
            }
            if(holding){
                Point point;
                if(Win.GetCursorPos(out point))Track(point,now);
                if(!Win.Down(leftButton))EndDrag(now,true);
            }
            if(Menu.Visible)Menu.Tick(now);
            if(now>=nextLayerCheck){
                nextLayerCheck=now+1200;
                if(Opt.Top && !Menu.Visible)Layer.EnsureTopmost();
                if(View.Mapped.Count!=0 && !Input.Registered){
                    Input.Configure(Layer.Handle,View.Mapped);
                    if(Panel!=null)Panel.InputStatus(Input.Registered);
                }
            }
            Input.Reconcile(readKey);
            if(now>=nextSleepCheck || Animator.Sleeping){inactive=Win.Inactive();nextSleepCheck=now+180;}
            Refresh(now);
            if(pendingSave && now>=saveAt && !dragging)Save();
            if(now-lastUI>200){
                lastUI=now;
                if(wake!=null && wake.WaitOne(0))OpenSettings();
                int interval=View.Mapped.Count>0||holding||Menu.Visible?15:(Opt.Orbit||Animator.Sleeping?30:50);
                if((int)timer.Interval.TotalMilliseconds!=interval)timer.Interval=TimeSpan.FromMilliseconds(interval);
            }
        }
        void Exit(){ if(!ended)Wpf.Application.Current.Shutdown(); }
        public void Dispose()
        {
            if(ended)return;
            ended=true;timer.Stop();timer.Tick-=Tick;
            if(pendingSave||dragging)Save();
            if(tray!=null){tray.Visible=false;tray.Dispose();}
            if(icon!=null)icon.Dispose();
            Game.Dispose();Input.Dispose();Menu.Dispose();Layer.Dispose();Artwork.Dispose();
        }
    }
}
