using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using Shapes=System.Windows.Shapes;
using Gdi=System.Drawing;
using Imaging=System.Drawing.Imaging;

namespace Lunar
{
    internal sealed partial class PanelWindow
    {
        internal readonly Window Window;
        readonly Options state;
        readonly Art art;
        readonly Action change;
        readonly StartupLink login=new StartupLink();
        readonly Dictionary<Key,ToggleButton> buttons=new Dictionary<Key,ToggleButton>();
        readonly List<ToggleButton> presets=new List<ToggleButton>();
        readonly Brush accent,muted;
        readonly Image preview;
        Layout layout;
        WriteableBitmap previewBitmap;
        bool syncing,more,petPage;
        static readonly string[] themes={"Night","Cloud","Iris"};
        internal T Get<T>(string name) where T:class {return Window.FindName(name) as T;}
        internal PanelWindow(Options state,Art art,Action change,Action home,Action wave)
        {
            this.state=state;this.art=art; this.change=change;
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Panel.xaml"))
                Window=(Window)XamlReader.Load(stream);
            using(var ico=Assembly.GetExecutingAssembly().GetManifestResourceStream("Lunar.ico"))
                Window.Icon=BitmapFrame.Create(ico,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
            var work=SystemParameters.WorkArea;
            double s=Math.Min(1,Math.Min((work.Width-30)/940,(work.Height-30)/600));
            Window.Width=940*s;Window.Height=600*s;
            accent=(Brush)Window.Resources["Accent"];muted=(Brush)Window.Resources["Muted"];
            preview=Get<Image>("PreviewImage");
            Stars(Get<Canvas>("Stars"));
            Get<FrameworkElement>("PreviewArea").MouseLeftButtonUp+=(o,e)=>wave();
            Get<Button>("Minimize").Click+=(o,e)=>Window.WindowState=WindowState.Minimized;
            Get<Button>("Close").Click+=(o,e)=>Window.Close();
            Window.PreviewKeyDown+=(o,e)=>{
                if(e.Key==System.Windows.Input.Key.Escape && e.OriginalSource is TextBox){ClearHexFocus();e.Handled=true;return;}
                if(e.Key==System.Windows.Input.Key.Escape && (petPage || !layout.Mapped.Contains(Keyboard.Keys["Esc"]))){
                    e.Handled=true;Window.Close();
                }
            };
            // Leave Space free to test the virtual keyboard after a mouse selection.
            Window.AddHandler(ButtonBase.ClickEvent,new RoutedEventHandler((o,e)=>{
                if(System.Windows.Input.InputManager.Current.MostRecentInputDevice is System.Windows.Input.MouseDevice)
                    System.Windows.Input.Keyboard.ClearFocus();
            }),true);
            Get<Button>("ResetLocation").Click+=(o,e)=>home();
            Get<ToggleButton>("KeysTab").Click+=(o,e)=>Page(false);
            Get<ToggleButton>("PetTab").Click+=(o,e)=>Page(true);
            Get<Button>("Clear").Click+=(o,e)=>{state.Custom="";state.Profile=Keyboard.UserSet;change();};
            Get<Button>("Main").Click+=(o,e)=>BuildKeys(false);
            Get<Button>("Extended").Click+=(o,e)=>BuildKeys(true);
            Get<ToggleButton>("Always").Click+=(o,e)=>{state.OnlyHeld=false;change();};
            Get<ToggleButton>("Active").Click+=(o,e)=>{state.OnlyHeld=true;change();};
            Bind("ShowKeys",b=>state.KeysOn=b);Bind("Top",b=>state.Top=b);
            Bind("Through",b=>state.Through=b);Bind("Idle",b=>state.Idle=b);
            Bind("React",b=>state.React=b);Bind("Look",b=>state.Look=b);Bind("Aim",b=>state.Aim=b);
            Bind("Orbit",b=>state.Orbit=b);
            Get<ToggleButton>("AutoStart").Click+=(o,e)=>UpdateStartup(Get<ToggleButton>("AutoStart").IsChecked==true);
            Window.Activated+=(o,e)=>{if(petPage)UpdateStartup(null);};
            Get<Slider>("Size").ValueChanged+=(o,e)=>{if(!syncing){state.Size=(int)Math.Round(e.NewValue);change();}};
            Get<Slider>("Opacity").ValueChanged+=(o,e)=>{if(!syncing){state.Opacity=(int)Math.Round(e.NewValue);change();}};
            for(int i=0;i<themes.Length;i++){
                int index=i;
                Get<ToggleButton>(themes[i]).Click+=(o,e)=>{state.Theme=index;state.DefaultColors.Normal="";change();};
            }
            for(int i=0;i<Keyboard.Titles.Length;i++){
                int index=i;
                var b=new ToggleButton{Content=Keyboard.Titles[i],Margin=new Thickness(4,0,4,0),Style=(Style)Window.Resources["Pill"]};
                b.Click+=(o,e)=>{state.Profile=index; state.KeysOn=true;change();};
                presets.Add(b);Get<UniformGrid>("Profiles").Children.Add(b);
            }
            InitGamePage();InitColors();BuildKeys(false);
        }
        void UpdateStartup(bool? desired)
        {
            bool on;
            bool ok=login.Update(desired,out on);
            var button=Get<ToggleButton>("AutoStart");
            button.IsChecked=on;
            button.ToolTip=ok?"只在登录 Windows 时以普通权限启动 Lunar，不会自动开启游戏模式。":"请检查当前用户启动文件夹的访问权限或同名快捷方式。";
            var label=Get<TextBlock>("AutoStartLabel");
            if(ok)label.ClearValue(TextBlock.ForegroundProperty);
            else label.Foreground=PaintBrush(Draw.Rgb(0xB8455A));
            label.ToolTip=ok?null:button.ToolTip;
        }
        void Bind(string name,Action<bool> update)
        {
            var b=Get<ToggleButton>(name);
            b.Click+=(o,e)=>{update(b.IsChecked==true);change();};
        }
        static void Stars(Canvas sky)
        {
            var random=new Random(411);
            for(int i=0;i<49;i++){
                int x=random.Next(8,252),y=random.Next(65,400);
                double d=1+random.NextDouble()*2.2;
                var star=new Shapes.Ellipse{Width=d,Height=d,Fill=Brushes.AliceBlue,Opacity=.18+random.NextDouble()*.48};
                Canvas.SetLeft(star,x);Canvas.SetTop(star,y);sky.Children.Add(star);
            }
            Point[] pts={new Point(38,126),new Point(203,96),new Point(223,241),new Point(20,295),new Point(194,367),new Point(95,77),new Point(65,353)};
            double[] sizes={13,8,16,7,10,5,5};
            for(int i=0;i<pts.Length;++i){
                var star=new Shapes.Path{Data=Geometry.Parse("M 7,0 Q 7.5,8 14,9 Q 7.5,10 7,18 Q 6.5,10 0,9 Q 6.5,8 7,0 Z"),
                    Fill=i%2==0 ? new SolidColorBrush(Color.FromRgb(255,218,140)):Brushes.Lavender,
                    Stretch=Stretch.Fill,Width=sizes[i],Height=sizes[i]*1.23,Opacity=i<3?.94:.64};
                Canvas.SetLeft(star,pts[i].X);Canvas.SetTop(star,pts[i].Y);sky.Children.Add(star);
            }
        }
        internal void Page(bool pet,bool colors=false,bool game=false)
        {
            petPage=pet;colorPage=colors;gamePage=game;
            Get<ToggleButton>("GameTab").IsChecked=game;
            Get<ToggleButton>("ColorTab").IsChecked=colors;
            Get<ToggleButton>("PetTab").IsChecked=pet;
            Get<ToggleButton>("KeysTab").IsChecked=!pet&&!colors&&!game;
            Get<Grid>("GamePage").Visibility=Get<TextBlock>("GameFooter").Visibility=game?Visibility.Visible:Visibility.Collapsed;
            Get<Grid>("PetPage").Visibility=Get<Button>("ResetLocation").Visibility=pet?Visibility.Visible:Visibility.Collapsed;
            Get<Grid>("KeysPage").Visibility=Get<StackPanel>("KeyFooter").Visibility=!pet&&!colors&&!game?Visibility.Visible:Visibility.Collapsed;
            Get<Grid>("ColorPage").Visibility=Get<TextBlock>("ColorFooter").Visibility=colors?Visibility.Visible:Visibility.Collapsed;
            if(pet)UpdateStartup(null);
            if(game)UpdateGame();
            Hint();
        }
        ToggleButton AddKey(Key k,double width,double gap)
        {
            var b=new ToggleButton{Style=(Style)Window.Resources["Key"],Width=width,
                Content=k.Label, Margin=new Thickness(gap,0,0,0)};
            if(k.Name=="Back"||k.Name=="Up"||k.Name=="Down"||k.Name=="Left"||k.Name=="Right"){
                b.FontFamily=new FontFamily("Segoe UI Symbol");b.FontSize=16;
            }
            if(k.Name=="Back")b.ToolTip="Backspace";
            b.Click+=(o,e)=>{state.Toggle(k);if(state.Custom.Length>0)state.KeysOn=true;change();};
            b.PreviewMouseRightButtonUp+=(o,e)=>{if(b.IsChecked==true){ShowColors(k);e.Handled=true;}};
            buttons[k]=b;return b;
        }
        StackPanel KeyLine(List<Key> row,int length,bool groups)
        {
            var p=new StackPanel{Orientation=Orientation.Horizontal,Height=40};
            double all=row.Sum(k=>k.Units);
            double extra=groups?24:0;
            double step=(length+5-extra)/all;
            int used=0;double at=0;
            for(int i=0;i<row.Count;i++){
                int gap=i==0?0:5;
                if(groups && (i==1||i==5||i==9)){gap+=8;at+=8;}
                at+=row[i].Units*step;
                int end=(int)Math.Round(at)-5;
                p.Children.Add(AddKey(row[i],end-used-gap,gap));used=end;
            }
            return p;
        }
        StackPanel Extra(string title,int start,int count)
        {
            var p=new StackPanel{VerticalAlignment=VerticalAlignment.Top,Width=260};
            p.Children.Add(new TextBlock{Text=title,FontSize=14,FontWeight=FontWeights.DemiBold,Margin=new Thickness(0,0,0,12)});
            for(int i=start;i<start+count;i++){
                var row=KeyLine(Keyboard.MoreRows[i],260,false);row.Margin=new Thickness(0,0,0,6);
                p.Children.Add(row);
            }
            if(start==4)p.Children.Add(new TextBlock{Text="数字小键盘请开启 Num Lock。\n左右 Ctrl、Shift、Alt、Win 合并显示。",
                FontSize=12,Foreground=muted,LineHeight=23,Margin=new Thickness(0,18,0,0)});
            return p;
        }
        internal void BuildKeys(bool extended)
        {
            more=extended;
            var target=Get<StackPanel>("KeyMatrix");
            buttons.Clear();target.Children.Clear();
            Get<Button>("Main").Foreground=!more?accent:muted;
            Get<Button>("Extended").Foreground=more?accent:muted;
            Get<Button>("Main").FontWeight=!more?FontWeights.Bold:FontWeights.Normal;
            Get<Button>("Extended").FontWeight=more?FontWeights.Bold:FontWeights.Normal;
            if(!more){
                foreach(var row in Keyboard.MainRows){
                    var p=KeyLine(row,616,row==Keyboard.MainRows[0]);
                    if(target.Children.Count>0)p.Margin=new Thickness(0,6,0,0);
                    target.Children.Add(p);
                }
            }else{
                var pair=new UniformGrid{Rows=1,Columns=2};
                pair.Children.Add(Extra("数字小键盘",0,4));pair.Children.Add(Extra("导航与编辑",4,2));
                target.Children.Add(new Border{Height=269,Background=Brushes.White,CornerRadius=new CornerRadius(12),
                    BorderBrush=Brushes.Lavender,BorderThickness=new Thickness(1),Padding=new Thickness(0,20,0,0),Child=pair});
            }
            Refresh();
        }
        internal void Saved(bool ok)
        {
            Get<TextBlock>("SaveText").Text=ok?"已自动保存":"未能保存到本机";
            var icon=Get<TextBlock>("SavedIcon");
            icon.Text=ok?"\uE73E":"\uE7BA";icon.Foreground=ok?Brushes.SeaGreen:Brushes.DarkOrange;
        }
        internal void InputStatus(bool registered)
        {
            bool off=layout.Mapped.Count==0;
            Get<TextBlock>("InputLabel").Text=off?"按键接收已暂停":registered?"后台输入已注册":"兼容轮询模式";
            Get<Shapes.Ellipse>("InputDot").Fill=off?muted:(registered?PaintBrush(Draw.Rgb(0x35AC87)):Brushes.DarkOrange);
            Get<StackPanel>("InputInfo").ToolTip=off?"开启显示并选中键位即可恢复。":
                 registered?"已向 Windows 注册后台输入。若管理员游戏内键帽不亮，可尝试「游戏模式」。":
                 "暂时无法注册后台输入，正在检测所选按键的状态。";
        }
        internal void Refresh()
        {
            syncing=true;
            layout=new Layout(state);
            var selected=state.Selected();
            foreach(var p in buttons){
                p.Value.IsChecked=selected.Contains(p.Key);
                if(!state.KeysOn || !selected.Contains(p.Key))p.Value.Tag=null;
                ApplyTint(p.Key,p.Value);
            }
            for(int i=0;i<presets.Count;i++)presets[i].IsChecked=state.Profile==i;
            presets[Keyboard.UserSet].ToolTip=String.IsNullOrEmpty(state.Custom)?"还没有选择按键":state.Custom;
            for(int i=0;i<themes.Length;i++)Get<ToggleButton>(themes[i]).IsChecked=state.Theme==i&&state.DefaultColors.Normal=="";
            Get<Button>("Clear").IsEnabled=selected.Count>0;
            Get<TextBlock>("Count").Text="已选 "+selected.Count;
            Get<ToggleButton>("ShowKeys").IsChecked=state.KeysOn;
            Get<ToggleButton>("Always").IsChecked=!state.OnlyHeld;
            Get<ToggleButton>("Active").IsChecked=state.OnlyHeld;
            Get<ToggleButton>("Through").IsChecked=state.Through;
            Get<ToggleButton>("Top").IsChecked=state.Top;
            Get<ToggleButton>("Idle").IsChecked=state.Idle;
            Get<ToggleButton>("React").IsChecked=state.React;
            Get<ToggleButton>("Look").IsChecked=state.Look;
            Get<ToggleButton>("Aim").IsChecked=state.Aim;
            Get<ToggleButton>("Orbit").IsChecked=state.Orbit;
            Get<Slider>("Size").Value=state.Size;
            Get<Slider>("Opacity").Value=state.Opacity;
            Get<TextBlock>("SizeValue").Text=state.Size+"%";
            Get<TextBlock>("OpacityValue").Text=state.Opacity+"%";
            Get<TextBlock>("Guide1").Text=state.Through?"穿透中":"左键拖动";
            Get<TextBlock>("Guide2").Text=state.Through?"点击下方窗口":"移动 Lunar";
            Get<TextBlock>("Guide3").Text=state.Through?"单击托盘图标":"右键单击";
            Get<TextBlock>("Guide4").Text=state.Through?"返回设置":"快捷菜单";
            RefreshColors();UpdateGame();Hint();syncing=false;
        }
        void ApplyTint(Key k,ToggleButton button)
        {
            if(button.IsChecked!=true){
                button.ClearValue(Control.ForegroundProperty);
                return;
            }
            bool held=button.Tag!=null;
            var c=state.ResolveTint(k,held);
            button.Background=PaintBrush(c.Customized||held ? c.Sample : Draw.Rgb(0xE1DDFF));
            button.Foreground=PaintBrush(c.Customized||held ? c.Label : Draw.Rgb(0x493BB5));
            button.BorderBrush=PaintBrush(c.Customized||held ? c.Side : Draw.Rgb(0xABA2F0));
        }
        void Hint()
        {
            Get<TextBlock>("PreviewHint").Text=petPage?"点击 Lunar，和它打个招呼":
                (!state.KeysOn?"按键显示已关闭":(layout.Mapped.Count==0?"点击右侧键帽选择按键":"试试按下选中的键"));
        }
        internal void Preview(Pose pose,LiveKeys lights)
        {
            foreach(var p in buttons){
                string value=lights.Lit(p.Key)?"held":null;
                if((string)p.Value.Tag!=value){p.Value.Tag=value;ApplyTint(p.Key,p.Value);}
            }
            double scale=Math.Min(1.0,Math.Min(234.0/layout.Width,322.0/layout.Height));
            double dpi=Window.IsLoaded?VisualTreeHelper.GetDpi(Window).DpiScaleX:1;
            double factor=scale*Math.Max(1,dpi);
            int width=(int)Math.Ceiling(layout.Width*factor),height=(int)Math.Ceiling(layout.Height*factor);
            if(previewBitmap==null||previewBitmap.PixelWidth!=width||previewBitmap.PixelHeight!=height){
                previewBitmap=new WriteableBitmap(width,height,96,96,PixelFormats.Pbgra32,null);
                preview.Source=previewBitmap; preview.Width=scale*layout.Width; preview.Height=scale*layout.Height;
            }
            preview.Opacity=state.Opacity/100.0;
            previewBitmap.Lock();
            try{
                using(var b=new Gdi.Bitmap(width,height,previewBitmap.BackBufferStride,Imaging.PixelFormat.Format32bppPArgb,previewBitmap.BackBuffer))
                using(var g=Gdi.Graphics.FromImage(b)){
                    g.Clear(Gdi.Color.Transparent);g.ScaleTransform((float)factor,(float)factor);
                    layout.Paint(g,art,pose,lights);
                }
                previewBitmap.AddDirtyRect(new Int32Rect(0,0,width,height));
            }finally{previewBitmap.Unlock();}
        }
    }
}
