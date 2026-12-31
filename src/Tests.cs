#if TEST
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Windows.Threading;
using System.Text;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Media.Imaging;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using WP=System.Windows;
using P=System.Drawing.Point;
using S=System.Drawing.Size;

namespace Lunar
{
    internal static class Test
    {
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hwnd,int msg,IntPtr w,IntPtr l);
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(P p);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out NativeRect rect);
        [System.Runtime.InteropServices.StructLayout(LayoutKind.Sequential)]
        struct NativeRect {internal int l,t,r,b;}
        static StreamWriter file;
        static string folder;
        static int passed;
        static string PathIn(string name){return Path.Combine(folder,name);}
        static void Check(bool ok,string label)
        {
            if(!ok)throw new Exception("FAIL "+label);
            file.WriteLine("OK  "+label);passed++;
        }
        static void Snapshot(PanelWindow panel,string name,int dpi=96)
        {
            var board=panel.Get<Grid>("Artboard");
            board.Measure(new WP.Size(940,600)); board.Arrange(new WP.Rect(0,0,940,600));board.UpdateLayout();
            var capture=new RenderTargetBitmap(940*dpi/96,600*dpi/96,dpi,dpi,System.Windows.Media.PixelFormats.Pbgra32);
            capture.Render(board);var encoder=new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(capture));
            using(var dest=File.Create(PathIn(name+".png")))encoder.Save(dest);
        }
        static void Click(ButtonBase b)
        {
            var t=b as ToggleButton;if(t!=null)t.IsChecked=t.IsChecked!=true;
            b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        }
        static void Ui()
        {
            using(var art=new Art()){
                var state=new Options();
                var lights=new LiveKeys();
                PanelWindow p=null;
                int edits=0;
                p=new PanelWindow(state,art,()=>{edits++;p.Refresh();p.Preview(new Pose(0,0){OrbitTick=state.Orbit?Orbit.Time(1680):0},lights);},()=>{},()=>{});
                Check(p.Window.Title=="Lunar · 桌宠设置" && p.Get<TextBlock>("PetName").Text=="Lunar" &&
                    p.Get<TextBlock>("Guide2").Text=="移动 Lunar","Lunar settings name and drag hint");
                p.Preview(new Pose(0,0){OrbitTick=state.Orbit?Orbit.Time(1680):0},lights);
                p.InputStatus(false);
                Check(p.Get<TextBlock>("InputLabel").Text=="兼容轮询模式","fallback is shown if registration unavailable");
                p.InputStatus(true);
                Check(p.Get<TextBlock>("InputLabel").Text=="后台输入已注册","background receiver shown when registered");
                Snapshot(p,"keyboard");
                Snapshot(p,"keyboard2x",192);
                var main=p.Get<StackPanel>("KeyMatrix");
                Check(main.Children.Count==6 && main.Children.Cast<StackPanel>().All(s=>s.ActualWidth<=616.01),"six keyboard rows fit");
                Key k;
                lights.Sample(state.Selected(),kc=>kc==87||kc==16,out k);
                p.Preview(new Pose(9,0),lights);Snapshot(p,"live");
                Click(p.Get<ToggleButton>("ColorTab"));
                Snapshot(p,"colors");
                Check(p.Get<StackPanel>("TintScope").Children.Count==7,"global color and all six individual keys");
                state.SetTint(null,false,"#333859");state.SetTint(null,true,"#66E6AF");
                p.ShowColors(Keyboard.Keys["W"]);
                state.SetTint(Keyboard.Keys["W"],true,"#68C8FF");
                p.Refresh();p.Preview(new Pose(9,0),lights);Snapshot(p,"color-example");
                Check(p.Get<TextBox>("PressedHex").Text=="#68C8FF" && p.Get<TextBox>("NormalHex").Text=="#333859","per-key editor values");
                Click(p.Get<ToggleButton>("KeysTab"));Snapshot(p,"custom-keys");
                p.ShowColors(Keyboard.Keys["W"]);Click(p.Get<Button>("ResetOne"));
                Check(p.Get<TextBox>("PressedHex").Text=="#66E6AF","restore one state to global color");
                p.ShowColors(null);Click(p.Get<Button>("ResetTint"));
                Check(state.DefaultColors.Empty && state.KeyColors.Count==0,"reset global and individual colors");
                Click(p.Get<ToggleButton>("KeysTab"));
                lights.Reset();
                var profiles=p.Get<UniformGrid>("Profiles");
                for(int i=0;i<=6;++i){
                    Click((ToggleButton)profiles.Children[i]);
                    Check(state.Profile==i && state.Selected().Count>=4,"preset "+i);
                }
                Click(p.Get<Button>("Clear"));
                Check(state.Custom=="" && state.Selected().Count==0,"clear creates empty custom layout");
                Click((ToggleButton)((StackPanel)main.Children[2]).Children[1]);
                Check(state.Custom=="Q","select Q");
                Click((ToggleButton)profiles.Children[2]);Click((ToggleButton)profiles.Children[6]);
                Check(state.Custom=="Q" && state.Selected().Single().Virtual==81,"custom selection survives preset changes");
                Click((ToggleButton)((StackPanel)main.Children[2]).Children[1]);
                Check(state.Custom=="","remove Q");
                Click((ToggleButton)profiles.Children[0]);
                Click(p.Get<Button>("Extended"));Snapshot(p,"extended");
                Click(p.Get<ToggleButton>("Active"));Check(state.OnlyHeld,"only held");
                Click(p.Get<ToggleButton>("Always"));Check(!state.OnlyHeld,"all keys");
                Click(p.Get<ToggleButton>("ShowKeys"));Check(!state.KeysOn && new Layout(state).Mapped.Count==0,"disabled stops polling");
                p.InputStatus(false);
                Check(p.Get<TextBlock>("InputLabel").Text=="按键接收已暂停","show pause status when disabled");
                Click(p.Get<ToggleButton>("ShowKeys"));
                p.InputStatus(true);
                Click(p.Get<ToggleButton>("PetTab"));Snapshot(p,"appearance");
                var behavior=p.Get<Grid>("BehaviorOptions");
                var labels=behavior.Children.OfType<TextBlock>().ToArray();
                var switches=behavior.Children.OfType<ToggleButton>().ToArray();
                Check(behavior.Children.Count==16 && labels.Length==8 && switches.Length==8 &&
                    labels.All(label=>switches.Any(toggle=>Grid.GetRow(toggle)==Grid.GetRow(label) &&
                        Grid.GetColumn(toggle)==Grid.GetColumn(label) &&
                        System.Windows.Automation.AutomationProperties.GetName(toggle)==label.Text &&
                        Math.Abs(label.TranslatePoint(new WP.Point(0,label.ActualHeight/2),toggle).Y-toggle.ActualHeight/2)<=1)),
                    "eight desktop behavior switches with centered single-line labels");
                var auto=p.Get<ToggleButton>("AutoStart");
                var login=new StartupLink();
                Check(Path.GetFileName(login.FileName)=="Lunar 桌宠（登录启动）.lnk","Lunar startup shortcut label");
                Check(auto.IsChecked==false && !File.Exists(login.FileName),"auto-start defaults off, inspection makes no shortcut");
                Click(auto);
                Check(auto.IsChecked==true&&File.Exists(login.FileName),"enable auto-start in isolated fixture");
                p.Page(false);p.Page(true);
                Check(auto.IsChecked==true,"shortcut re-read on returning to settings");
                bool on;
                Check(login.Update(null,out on)&&on&&StartupLink.Argument=="--startup","startup target and ordinary argument verified");
                Click(auto);Check(auto.IsChecked==false && !File.Exists(login.FileName),"disable only removes the test shortcut");
                var foreign=new StartupLink(PathIn("foreign"));
                Directory.CreateDirectory(Path.GetDirectoryName(foreign.FileName));
                File.WriteAllText(foreign.FileName,"unrelated");
                Check(!foreign.Update(true,out on)&&!foreign.Update(false,out on)&&File.ReadAllText(foreign.FileName)=="unrelated","preserve unrelated startup file");
                Check(state.Orbit && p.Get<ToggleButton>("Orbit").IsChecked==true,"star orbits default on");
                Click(p.Get<ToggleButton>("Orbit"));Check(!state.Orbit&&state.Idle,"orbit toggle independent of idle");
                Click(p.Get<ToggleButton>("Orbit"));Check(state.Orbit,"orbit toggle restored");
                using(var games=new GameMode(false)){
                    p.BindGame(games,null);
                    Click(p.Get<ToggleButton>("GameTab"));
                    Snapshot(p,"game-mode");
                    Check(p.Get<ToggleButton>("GameStart").IsEnabled && p.Window.FindName("GameList")==null,"game mode has no game dependency");
                    using(var active=new GameMode(true)){
                        p.BindGame(active,null);
                        Snapshot(p,"game-enabled");
                        Check(!p.Get<ToggleButton>("GameStart").IsEnabled && p.Get<TextBlock>("GameLevel").Text=="管理员权限","active mode confirmed by current privileges");
                        p.Page(true);p.Page(false,false,true);
                        Check(active.Enabled&&!active.Busy,"leaving settings does not clear game mode");
                    }
                    p.Page(true);
                    p.BindGame(null,null);
                }
                Click(p.Get<ToggleButton>("Through"));Click(p.Get<ToggleButton>("Top"));Click(p.Get<ToggleButton>("Iris"));
                p.Get<Slider>("Size").Value=125;p.Get<Slider>("Opacity").Value=70;
                Check(state.Through && !state.Top && state.Theme==2 && state.Size==125 && state.Opacity==70,"appearance controls");
                Check(edits>12,"change notifications");
                var before=GetForegroundWindow();
                p.Window.ShowActivated=false;p.Window.ShowInTaskbar=false;
                p.Window.WindowStartupLocation=WindowStartupLocation.Manual;p.Window.Left=18000;p.Window.Top=18000;
                p.Window.Show();p.Window.UpdateLayout();
                Check(p.Window.IsVisible && p.Get<Grid>("PetPage").ActualWidth>=615,"real WPF window and templates created offscreen");
                Check(before==GetForegroundWindow(),"offscreen settings test kept focus");
                p.Preview(new Pose(0,3),lights);
                Click(p.Get<ToggleButton>("KeysTab"));
                Click(p.Get<Button>("Main"));
                Check(p.Get<Grid>("KeysPage").Visibility==Visibility.Visible,"switch back to keyboard page");
                p.Window.Close();
                using(var menu=new QuickMenu(state,art))
                using(var sample=new Bitmap(192,266,PixelFormat.Format32bppPArgb)){
                    using(var g=Graphics.FromImage(sample))menu.Render(g);
                    sample.Save(PathIn("menu.png"),ImageFormat.Png);
                }
                for(int i=0;i<8;i++){
                    var opt=new Options{Profile=Math.Min(i,6),Theme=i%3};
                    if(i==6)opt.Custom=String.Join(" ",Keyboard.Keys.Keys);
                    if(i==7)opt.Custom="N7 N0 A Right Enter";
                    var layout=new Layout(opt);
                    using(var b=new Bitmap(layout.Width,layout.Height,PixelFormat.Format32bppPArgb)){
                        using(var g=Graphics.FromImage(b)) layout.Paint(g,art,new Pose(0,0),lights);
                        b.Save(PathIn("layout"+i+".png"),ImageFormat.Png);
                    }
                }
            }
        }
        static void Logic()
        {
            var state=new Options();
            var list=state.Selected();
            Check(list.Count==6 && list.Select(k=>k.Name).SequenceEqual(new[]{"W","A","S","D","Shift","Space"}),"default W A S D Shift Space");
            Check(Keyboard.Keys.Count==Keyboard.Keys.Values.Select(k=>k.Virtual).Distinct().Count(),"unique VKs "+Keyboard.Keys.Count);
            var log=new HashSet<int>();
            var keys=new LiveKeys(); Key hit;
            Check(keys.Sample(list,vk=>{log.Add(vk);return vk==87||vk==32;},out hit)
               && hit.Name=="Space" && keys.Count==2 && log.Count==6 && !log.Contains(90),"simultaneous keys, selected VKs only, space priority");
            keys.Sample(list,v=>false,out hit); Check(keys.Count==0,"keyup has no lingering highlight");
            keys.Sample(Keyboard.Resolve("Win"),v=>v==92,out hit);Check(hit.Name=="Win","right Win");
            keys.Reset();
            keys.Sample(list,v=>v==87||v==68,out hit);
            Check(keys.Aim()==2,"W+D looks diagonally up and right");
            keys.Reset();
            keys.Sample(Keyboard.Resolve(Keyboard.Presets[3]),v=>v==37||v==40,out hit);
            Check(keys.Aim()==10,"left and down looks southwest");
            keys.Reset();
            keys.Sample(list,v=>v==65||v==68,out hit);
            Check(keys.Aim()==-1,"opposite directions cancel");
            var motion=new Motion();
            Check(motion.Get(550,20,true,true).Col==3 && motion.Get(1550,20,true,true).Row==0,"blink, idle");
            Check(motion.Get(3456,65000,true,true).Row==5 && motion.Get(3456,65000,false,true).Row==0,"sleep and reduced idle");
            motion.Wave(2000);Check(motion.Get(2120,0,true,true).Row==3,"click wave");
            motion.StartDrag(new P(300,200),3000);motion.Move(new P(225,200),3030);
            Check(motion.Get(3100,0,true,true).Row==2,"left animation");
            motion.Move(new P(310,200),3180);Check(motion.Get(3200,0,true,true).Row==1,"right animation");
            Check(motion.Get(4000,0,true,true).Col==2,"suspended pose");
            motion.Drop(4000);Check(motion.Get(4120,0,true,true).Col==4,"landing");
            motion.Type(Keyboard.Keys["Space"],5000);Check(motion.Get(5320,0,true,true).Row==4,"space jumps");
            motion.LookAt(0,-29,6000);Check(motion.Get(6050,0,true,true).Row==9,"pointer follow");
            var pref=new Preferences(PathIn("scratch"));
            state.Orbit=false;state.Top=false;state.Size=142;state.Theme=2;state.X=-310;state.Profile=6;state.Custom="A C D W";
            Check(pref.Write(state) && pref.Write(state),"atomic preferences save");
            var saved=pref.Read();
            Check(!saved.Orbit && !saved.Top && saved.Size==142 && saved.X==-310 && saved.Selected().Count==4,"preference round trip");
            string xml=File.ReadAllText(PathIn(@"scratch\preferences.xml"));
            Check(!xml.Contains("litUntil")&&!xml.Contains("held"),"no live keys in settings");
            state.SetTint(null,false,"#aabbcc");state.SetTint(null,true,"DDF011");
            state.SetTint(Keyboard.Keys["W"],true,"#881133");
            Check(pref.Write(state),"color save");
            saved=pref.Read();
            Check(saved.ResolveTint(Keyboard.Keys["W"],true).Hex=="#881133" && saved.ResolveTint(Keyboard.Keys["W"],false).Hex=="#AABBCC" &&
                saved.ResolveTint(Keyboard.Keys["D"],true).Hex=="#DDF011","individual color takes precedence and persists");
            var root=PathIn("upgrade-"+Guid.NewGuid().ToString("N"));
            var oldDir=Path.Combine(root,"YuetuanPet");
            var oldFile=Path.Combine(oldDir,"preferences.xml");
            var newFile=Path.Combine(root,"LunarPet","preferences.xml");
            Directory.CreateDirectory(oldDir);
            var oldXml=File.ReadAllText(PathIn(@"scratch\preferences.xml")).Replace("<Lunar","<Yuetuan").Replace("</Lunar>","</Yuetuan>");
            File.WriteAllText(oldFile,oldXml);
            var upgraded=Preferences.ForUser(root).Read();
            Check(upgraded.Custom==saved.Custom && upgraded.X==-310 && !upgraded.Orbit &&
                  upgraded.ResolveTint(Keyboard.Keys["W"],true).Hex=="#881133" &&
                  File.ReadAllText(newFile).Contains("<Lunar") && File.ReadAllText(oldFile)==oldXml,
                  "import previous profile, colors and position without editing original settings");
            upgraded.Size=90;
            Check(Preferences.ForUser(root).Write(upgraded)&&Preferences.ForUser(root).Read().Size==90,
                  "Lunar settings take precedence on restart");
            File.Delete(newFile);
            Check(Preferences.ForUser(root).Read().Profile==0&&!File.Exists(newFile),"reset does not restore old settings");
            Check(CapColors.Custom("#FFFFF0").Label==Color.Black && CapColors.Custom("#0A1034").Label==Color.White,"automatic contrast");
            Check(KeyTint.Normalize("1!34ZZ")=="" && KeyTint.Normalize("123")=="","reject malformed colors");
            File.WriteAllText(PathIn(@"scratch\preferences.xml"),"<Yuetuan><Profile>6</Profile><Custom>D F J K</Custom><X>-500</X><Theme>2</Theme></Yuetuan>");
            saved=pref.Read();
            Check(saved.Selected().Count==4 && saved.X==-500 && saved.Theme==2 && saved.DefaultColors.Empty && saved.Orbit,"upgrade from 1.0.2 preserves custom profile");
            File.WriteAllText(PathIn(@"scratch\preferences.xml"),"<oops");
            Check(pref.Read().Profile==0,"corrupt preferences recover");
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Listener {internal ushort page,usage;internal uint flags;internal IntPtr target;}
        [DllImport("user32.dll")]static extern uint GetRegisteredRawInputDevices([Out] Listener[] listeners,ref uint count,uint size);
        static bool HasBackgroundReceiver(IntPtr window)
        {
            var devices=new Listener[32];uint count=32;
            uint n=GetRegisteredRawInputDevices(devices,ref count,(uint)Marshal.SizeOf(typeof(Listener)));
            return n!=UInt32.MaxValue && devices.Any(d=>d.page==1&&d.usage==6&&d.target==window&&(d.flags&0x100)!=0 && (d.flags&0x1030)==0);
        }
        static void InputTest(DesktopPet host)
        {
            var w=Keyboard.Keys["W"];var shift=Keyboard.Keys["Shift"];
            bool foreground=GetForegroundWindow()!=host.Layer.Handle;
            Check(foreground && host.Input.Registered && HasBackgroundReceiver(host.Layer.Handle),"Windows registered keyboard INPUTSINK on background pet without suppressing legacy input");
            host.Execute(Command.Keys);
            Check(!HasBackgroundReceiver(host.Layer.Handle) && !host.Input.Registered,"keyboard registration removed while disabled");
            host.Execute(Command.Keys);
            Check(HasBackgroundReceiver(host.Layer.Handle),"keyboard registration restored");
            host.Opt.SetTint(w,false,"#243456");host.Opt.SetTint(w,true,"#1CF2BA");host.Apply(false);
            host.Layer.Hide();
            var feed=host.Input;feed.Reset();
            feed.Reconcile(vk=>vk==87);
            Check(host.Lights.Lit(w),"fallback down works without hardware event");
            feed.Reconcile(vk=>false);
            Check(!host.Lights.Lit(w),"fallback release clears immediately");
            feed.Transition(90,0x2C,0);
            Check(host.Lights.Count==0,"unselected key ignored");
            feed.Transition(16,0x2A,0);feed.Transition(16,0x36,0);feed.Transition(16,0x2A,1);
            Check(host.Lights.Lit(shift),"one side of Shift still held");
            feed.Transition(16,0x36,1);
            Check(!host.Lights.Lit(shift),"both sides of Shift released");
            feed.Transition(87,0x11,0);feed.Transition(87,0x11,0);
            feed.Reconcile(v=>false);
            Check(host.Lights.Lit(w)&&host.Lights.Count==1,"hold survives false background polling and auto-repeat");
            feed.Transition(87,0x11,1);
            Check(!host.Lights.Lit(w),"break event clears immediately");
            int on=0,off=0;
            var watch=System.Diagnostics.Stopwatch.StartNew();
            for(int i=0;i<10;i++){
                feed.Transition(87,0x11,0);
                if(host.Lights.Lit(w) && (host.Layer.TestPixel(76,Layout.Foot+11).ToArgb()&0xffffff)==0x1CF2BA)on++;
                System.Threading.Thread.Sleep(Math.Max(0,(int)(i*100+39-watch.ElapsedMilliseconds)));
                feed.Transition(87,0x11,1);
                if(!host.Lights.Lit(w) && (host.Layer.TestPixel(76,Layout.Foot+11).ToArgb()&0xffffff)==0x243456)off++;
                System.Threading.Thread.Sleep(Math.Max(0,(int)(i*100+99-watch.ElapsedMilliseconds)));
            }
            Check(on==10 && off==10,"rendered 10/10 presses and 10/10 releases at 10 Hz, elapsed "+watch.ElapsedMilliseconds+" ms");
            int n=0;
            for(int i=0;i<60;i++){
                feed.Transition(87,0x11,0);if(host.Lights.Lit(w))n++;
                feed.Transition(87,0x11,1);if(!host.Lights.Lit(w))n++;
            }
            Check(n==120,"all 120 immediate edge transitions processed");
            host.Opt.OnlyHeld=true;host.Apply(false);host.Layer.Hide();
            feed.Transition(87,0x11,0);feed.Transition(87,0x11,1);
            Check(host.Layer.TestPixel(76,Layout.Foot+11).A==0,"held-only mode hides immediately on release");
        }
        static void PumpUntil(Func<bool> done)
        {
            var t=Stopwatch.StartNew();
            while(!done()&&t.ElapsedMilliseconds<6000){
                Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.Background,new Action(()=>{}));
                Thread.Sleep(12);
            }
            if(!done())throw new Exception("timeout in mode state test");
        }
        static void GameChecks()
        {
            Check(!GameMode.IsAdministrator(),"only ordinary permissions in tests");
            Check(Handover.Receive("bad-name")==null && Handover.Receive(Guid.NewGuid().ToString("N"))==null,"missing startup signal rejected");
            using(var h=new Handover())
            using(var late=Handover.Receive(h.Id))
                Check(!late.Confirm(25),"late replacement cannot survive a timeout");
            int replacements=0,starts=0;
            using(var m=new GameMode(false)){
                m.Replaced=()=>replacements++;
                m.TestLaunch=req=>{Thread.Sleep(290);throw new System.ComponentModel.Win32Exception(1223);};
                m.Launch();m.Launch();
                Check(m.Busy && !m.Enabled,"slow authorization stays pending during UI ticks");
                PumpUntil(()=>!m.Busy);
                Check(!m.Enabled&&replacements==0&&m.Info.Contains("取消"),"cancel returns to ordinary mode");
                m.TestLaunch=req=>null;m.Launch();PumpUntil(()=>!m.Busy);
                Check(!m.Enabled&&m.Info.Contains("未能启动"),"failed launch stays recoverable");
                m.TestLaunch=req=>Process.Start(new ProcessStartInfo(req.FileName,"--test-started missing"){
                    UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden});
                m.Launch();PumpUntil(()=>!m.Busy);
                Check(!m.Enabled&&replacements==0&&m.Info.Contains("已退出"),"early exit clears pending status");
                bool route=false;
                m.TestLaunch=req=>{
                    Interlocked.Increment(ref starts);
                    route=req.Verb=="runas"&&req.UseShellExecute&&req.Arguments.StartsWith("--game-mode ")&&
                        req.FileName==typeof(Test).Assembly.Location && req.Arguments.Length==44;
                    Thread.Sleep(320);
                    return Process.Start(new ProcessStartInfo(req.FileName,req.Arguments.Replace("--game-mode","--test-started")){
                        UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden});
                };
                m.Launch();m.Launch();PumpUntil(()=>replacements==1||!m.Busy);
                Check(route&&starts==1&&replacements==1,"ordinary child confirms rendered key, registration, visible window and two-way handshake exactly once");
            }
            using(var m=new GameMode(true)){
                m.TestLaunch=req=>{Interlocked.Increment(ref starts);return null;};
                m.Launch();
                Check(starts==1&&m.Enabled&&!m.Busy,"active session independent of game and repeated clicks");
            }
            using(var m=new GameMode(false))Check(!m.Enabled&&!m.Busy,"ordinary restart clears mode");
        }
        static int ChildCheck(string id)
        {
            using(var h=Handover.Receive(id)){
                if(h==null)return 5;
                if(GameMode.IsAdministrator())return 7;
                var app=new WP.Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                var folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"test-handover");
                new Preferences(folder).Write(new Options{Through=true,Placed=false,KeysOn=true});
                using(var host=new DesktopPet(new Preferences(folder),null)){
                    host.Place();
                    if(!host.Layer.Ready||!host.Input.Registered||!HasBackgroundReceiver(host.Layer.Handle))return 8;
                    var key=Keyboard.Keys["W"];
                    host.Opt.SetTint(key,true,"#2CFEAF");host.Apply(false);
                    host.Input.Transition(87,0x11,0);
                    if(!host.Lights.Lit(key)||(host.Layer.TestPixel(76,Layout.Foot+11).ToArgb()&0xffffff)!=0x2CFEAF)return 9;
                    host.Input.Transition(87,0x11,1);
                    if(host.Lights.Lit(key)||!h.Confirm())return 10;
                    Thread.Sleep(100);
                }
                app.Shutdown();
                return 0;
            }
        }
        static long Render(Art art,Pose p)
        {
            using(var b=new Bitmap(192,200,PixelFormat.Format32bppPArgb)){
                using(var g=Graphics.FromImage(b)){Draw.Configure(g);art.Sprite(g,p,96);}
                long hash=0;
                for(int y=0;y<b.Height;y+=2)for(int x=0;x<b.Width;x+=2)
                    hash=unchecked(hash*31+b.GetPixel(x,y).ToArgb());
                return hash;
            }
        }
        static void MovementChecks()
        {
            var a=new Motion();
            a.Get(0,0,true,false);
            a.Aim=12;
            var start=a.Get(10,0,true,false);
            var mid=a.Get(68,0,true,false);
            var end=a.Get(710,0,true,false);
            Check(start.GazeX==0 && mid.GazeX<mid.LeanX && mid.LeanX<0 && end.GazeX==-100 && end.LeanX<=-99,"steering eases in, eye leads head");
            a.Aim=4;
            var flip=a.Get(710,0,true,false);
            var turn=a.Get(800,0,true,false);
            Check(flip.GazeX==end.GazeX&&turn.GazeX>0&&turn.LeanX<0,"A to D reverses smoothly without a frame jump");
            int maxStep=0,maxTilt=0,prior=turn.LeanX;
            bool stable=true;
            for(int t=816;t<4816;t+=16){
                a.Aim=(t/64)%2==0?12:4;
                var p=a.Get(t,0,true,false);
                maxStep=Math.Max(maxStep,Math.Abs(prior-p.LeanX));prior=p.LeanX;
                if(t>1250)maxTilt=Math.Max(maxTilt,Math.Abs(p.LeanX));
                stable&=p.Row==0&&p.Col==0&&Math.Abs(p.GazeX)<=100;
            }
            Check(stable && maxStep<=20&&maxTilt<26,"rapid A/D stays on neutral face; peak lean "+(maxTilt*.02)+" degrees");
            a.Aim=2;a.Get(4832,0,true,false);
            var diagonal=a.Get(5700,0,true,false);
            Check(diagonal.LeanX==71&&diagonal.LeanY==-71,"diagonal input uses normalized travel");
            a.Aim=-1;a.Get(5700,0,true,false);
            var settle=a.Get(5800,0,true,false);var rest=a.Get(6700,0,true,false);
            Check(settle.LeanX>0&&settle.LeanX<71&&rest.LeanX==0&&rest.GazeX==0&&rest.Col==0,"release glides to center without a second gesture");
            Check(Motion.IsDirection(Keyboard.Keys["A"])&&Motion.IsDirection(Keyboard.Keys["Up"])&&!Motion.IsDirection(Keyboard.Keys["Space"]),"movement keys never trigger generic typing animation");
            var nap=new Motion();
            long startSleep=Motion.SleepAfter;
            Check(nap.Get(59999,59999,true,true).Row!=5 && nap.Get(startSleep,startSleep,true,true).Col==0 && nap.Sleeping,"sleep starts after one minute of inactivity");
            Check(nap.Get(60520,60520,true,true).Col==2 && nap.Get(60900,60900,true,true).Col==3,"gradual eye closure and hat drop");
            var asleep=nap.Get(61020,61020,true,true);
            var inhale=nap.Get(63180,63180,true,true);
            var again=nap.Get(61020+Motion.BreathPeriod,61020+Motion.BreathPeriod,true,true);
            Check(asleep.Col==4 && asleep.Dream>0 && inhale.Drift==-225&&asleep.Equals(again),"sleep breath and rising letters loop exactly");
            using(var art=new Art()){
                var normal=new Pose(0,0);
                Check(Render(art,asleep)!=Render(art,inhale)&&Render(art,diagonal)!=Render(art,normal),"sleep and glance visible with orbits off");
                diagonal.OrbitTick=normal.OrbitTick=Orbit.Time(1250);
                Check(Render(art,diagonal)!=Render(art,normal),"glance visible with orbits on");
            }
            nap.PlanetTick(65000);
            Check(nap.PlanetTick(65640)==Orbit.Time(65320),"slower planets while asleep");
            Check(nap.Get(66000,0,true,true).Dream==0 && !nap.Sleeping && nap.Get(66100,100,true,true).Col==6 &&
                  nap.Get(66350,350,true,true).Row==0,"input wakes the pet and clears sleep symbols");
            Check(nap.Get(143000,77000,false,true).Row==0&&!nap.Sleeping,"disable idle prevents sleep");
            nap.Get(143500,77500,true,true);nap.Aim=4;
            Check(nap.Get(143501,0,true,true).Row==0 && !nap.Sleeping,"movement interrupts sleep immediately");
            nap.Aim=-1;nap.Get(143600,0,true,true);
            nap.Get(204000,60400,true,true);nap.Type(Keyboard.Keys["Space"],204010);
            Check(nap.Get(204010,0,true,true).Row==4,"space jump takes priority over waking");
        }
        static void OrbitChecks()
        {
            using(var art=new Art()){
                int[] count={6,8,8,4,5,8,6,6,6,8,8};
                int changed=0;
                for(int r=0;r<count.Length;r++)for(int c=0;c<count[r];c++){
                    var p=new Pose(r,c);
                    long idle=Render(art,p);
                    p.OrbitTick=Orbit.Time(0);long a=Render(art,p);
                    p.OrbitTick=Orbit.Time(1660);long b=Render(art,p);
                    p.OrbitTick=0;
                    if(a!=b&&idle!=a&&idle==Render(art,p))changed++;
                }
                Check(changed==count.Sum(),"orbit moves on all "+changed+" frames, off restores original");
                Check(Orbit.Time(0)==Orbit.Time(Orbit.Period),"orbit loop closes exactly");
            }
        }
        static IntPtr At(int x,int y){return new IntPtr((y<<16)|(x&65535));}
        static void WindowTest(bool unpinned)
        {
            var screens=System.Windows.Forms.Screen.AllScreens;
            new Preferences(PathIn("window")).Write(new Options{Top=!unpinned});
            using(var h=new DesktopPet(new Preferences(PathIn("window")),null)){
                h.Opt.Size=100;h.Opt.Placed=false;h.Opt.Through=false;
                var before=GetForegroundWindow();
                h.Place();
                Check(h.Layer.Ready,"overlay successfully drawn and visible");
                if(unpinned){
                    Check((Win.GetWindowLong(h.Layer.Handle,-20)&8)==0,"launch with saved unpinned setting");
                    h.Execute(Command.Top);
                }
                IntPtr pet=h.Layer.Handle;
                var style=Win.GetWindowLong(pet,-20);
                Check((style & Win.WS_EX_NOACTIVATE)!=0 && (style & Win.WS_EX_TOOLWINDOW)!=0 && (style&8)!=0,"non-activating floating tool window, topmost");
                Check(GetForegroundWindow()==before,"launch before any settings window keeps foreground");
                Check(SendMessage(pet,Win.WM_MOUSEACTIVATE,IntPtr.Zero,At(1,Win.WM_LBUTTONDOWN)).ToInt32()==3,"WM_MOUSEACTIVATE declines focus");
                NativeRect pos;
                GetWindowRect(pet,out pos);
                Rectangle bounds=h.Layer.Bounds;
                Check(pos.r-pos.l==bounds.Width && pos.l==bounds.X && pos.t==bounds.Top && pos.b-pos.t==bounds.Height,"layer dimensions and position");
                var center=new P(h.Opt.X,h.Opt.Y);
                Check(WindowFromPoint(center)==pet,"opaque sprite receives mouse");
                Check(WindowFromPoint(bounds.Location)!=pet,"transparent corner passes mouse");
                SendMessage(pet,Win.WM_LBUTTONDOWN,new IntPtr(1),At(80,80));
                SendMessage(pet,Win.WM_LBUTTONUP,IntPtr.Zero,At(80,80));
                Check(GetForegroundWindow()==before,"click keeps foreground window");
                Win.SetWindowPos(pet,new IntPtr(-2),0,0,0,0,Win.SWP_NOSIZE|Win.SWP_NOMOVE|Win.SWP_NOACTIVATE);
                Check((Win.GetWindowLong(pet,-20)&8)==0,"simulate loss of topmost bit");
                h.Tick(null,EventArgs.Empty);
                Check((Win.GetWindowLong(pet,-20)&8)!=0 && GetForegroundWindow()==before,"recover topmost without activation");
                SendMessage(pet,Win.WM_LBUTTONDOWN,new IntPtr(1),At(80,80));
                SendMessage(pet,Win.WM_MOUSEMOVE,new IntPtr(1),At(48,61));
                SendMessage(pet,Win.WM_LBUTTONUP,IntPtr.Zero,At(80,80));
                Check(GetForegroundWindow()==before && h.Opt.X==center.X-32 && h.Opt.Y==center.Y-19,"drag moves without activation");
                SendMessage(pet,Win.WM_RBUTTONUP,IntPtr.Zero,At(80,80));
                Check(h.Menu.Visible && GetForegroundWindow()==before && SendMessage(h.Menu.Handle,Win.WM_MOUSEACTIVATE,IntPtr.Zero,IntPtr.Zero).ToInt32()==3,"quick menu keeps foreground window");
                h.Menu.Hide();h.Execute(Command.Through);
                Check((Win.GetWindowLong(pet,-20)&Win.WS_EX_TRANSPARENT)!=0 && WindowFromPoint(new P(h.Opt.X,h.Opt.Y))!=pet,"pass-through effective");
                h.Execute(Command.Through);h.Execute(Command.Top);
                Check((Win.GetWindowLong(h.Layer.Handle,-20)&8)==0,"topmost can turn off");
                h.Execute(Command.Top);
                Check((Win.GetWindowLong(h.Layer.Handle,-20)&8)!=0,"topmost can turn back on");
                foreach(var s in screens){
                    var w=s.WorkingArea;
                    h.Opt.X=w.Left+w.Width/2;h.Opt.Y=w.Top+w.Height/2;
                    h.Apply(false);
                    Check(w.Contains(h.Layer.Bounds) && Math.Abs(h.Layer.Zoom-Win.Scale(new P(h.Opt.X,h.Opt.Y)))<.01,"screen "+w+" scale "+h.Layer.Zoom);
                }
                h.Opt.X=-80000;h.Opt.Y=-80000;h.Apply(false);
                Check(screens.Any(s=>s.WorkingArea.Contains(h.Layer.Bounds)),"offscreen recovery");
                h.Home();
                Check(System.Windows.Forms.Screen.PrimaryScreen.WorkingArea.Contains(h.Layer.Bounds),"return to primary");
                InputTest(h);
                h.Layer.Hide();
                Check(GetForegroundWindow()==before,"foreground unchanged through window test");
            }
        }

        [STAThread] internal static int Main(string[] args)
        {
            if(args.Length==2&&args[0]=="--test-started")return ChildCheck(args[1]);
            folder=args.Length>0?Path.GetFullPath(args[0]):Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"test");
            Directory.CreateDirectory(folder);
            using(file=new StreamWriter(PathIn("checks.log"),false,Encoding.UTF8)){
                file.AutoFlush=true;
                try{
                    var app=new WP.Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                    Logic();MovementChecks();WindowTest(args.Length>1 && args[1]=="unpinned");Ui();GameChecks();OrbitChecks();
                    file.WriteLine("PASS "+passed);app.Shutdown();return 0;
                }catch(Exception e){file.WriteLine(e);return 1;}
            }
        }
    }
}
#endif
