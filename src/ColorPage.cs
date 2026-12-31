using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using D=System.Drawing;

namespace Yuetuan
{
    internal sealed partial class PanelWindow
    {
        bool colorPage,editingDown=true,inPicker,internalUpdate;
        Key colorTarget;
        string scopeKey;
        double hue=45,saturation,value;
        readonly Dictionary<string,Border> swatches=new Dictionary<string,Border>();
        readonly List<ToggleButton> scopeButtons=new List<ToggleButton>();
        static readonly string[] names={"Normal","Pressed"};
        static readonly string[] colors={
            "FFFFFF","E6ECFF","9AA6CD","626B92","333859","121325",
            "FFC6DE","FF7589","F95657","FF9F57","FFE294","FEF5BD",
            "D3F99D","66E6AF","15BB92","5FE7E9","68C8FF","4476E8",
            "B5B3FF","8876FA","6748D6","B379FA","E689F1","F955AD"
        };
        static SolidColorBrush PaintBrush(D.Color c)
        {
            var b=new SolidColorBrush(Color.FromRgb(c.R,c.G,c.B));b.Freeze();return b;
        }
        static string ToHex(D.Color c){return "#"+(c.ToArgb()&0xFFFFFF).ToString("X6");}
        static D.Color FromHsv(double h,double s,double v)
        {
            h=h%360/60;
            var sector=(int)h;double t=h-sector;
            double low=v*(1-s),left=v*(1-s*t),right=v*(1-s*(1-t));
            double r,g,b;
            switch(sector){
                case 0:r=v;g=right;b=low;break;
                case 1:r=left;g=v;b=low;break;
                case 2:r=low;g=v;b=right;break;
                case 3:r=low;g=left;b=v;break;
                case 4:r=right;g=low;b=v;break;
                default:r=v;g=low;b=left;break;
            }
            return D.Color.FromArgb((int)Math.Round(r*255),(int)Math.Round(g*255),(int)Math.Round(b*255));
        }
        void SetHsv(D.Color c)
        {
            int max=Math.Max(c.R,Math.Max(c.G,c.B)),min=Math.Min(c.R,Math.Min(c.G,c.B));
            if(max!=min)hue=c.GetHue();
            saturation=max==0?0:1-min/(double)max;
            value=max/255.0;
        }
        void DrawPicker()
        {
            var pure=PaintBrush(FromHsv(hue,1,1));
            Get<Grid>("ColorPlane").Background=pure;
            var mark=Get<Border>("TintMarker");
            Canvas.SetLeft(mark,Math.Max(0,Math.Min(331,348*saturation-8.5)));
            Canvas.SetTop(mark,Math.Max(0,Math.Min(112,129*(1-value)-8.5)));
            var slider=Get<Border>("HueMarker");
            slider.Background=pure;
            Canvas.SetLeft(slider,Math.Max(0,Math.Min(328,348*hue/360-10)));
        }
        void AttachPicker(string id,bool strip)
        {
            var panel=Get<Grid>(id);
            Action<Point> update=pt=>{
                double x=Math.Max(0,Math.Min(1,pt.X/panel.ActualWidth));
                if(strip)hue=x*360;
                else {saturation=x;value=1-Math.Max(0,Math.Min(1,pt.Y/panel.ActualHeight));}
                inPicker=true;
                try{
                    DrawPicker();
                    Commit(ToHex(FromHsv(hue,saturation,value)));
                }finally{inPicker=false;}
            };
            panel.MouseLeftButtonDown+=(s,e)=>{
                ClearHexFocus();panel.CaptureMouse();update(e.GetPosition(panel));e.Handled=true;
            };
            panel.MouseMove+=(s,e)=>{if(panel.IsMouseCaptured && e.LeftButton==MouseButtonState.Pressed)update(e.GetPosition(panel));};
            panel.MouseLeftButtonUp+=(s,e)=>{if(panel.IsMouseCaptured){update(e.GetPosition(panel));panel.ReleaseMouseCapture();}};
        }
        void ClearHexFocus()
        {
            if(System.Windows.Input.Keyboard.FocusedElement is TextBox){
                Get<Grid>("ColorPage").Focusable=true;Get<Grid>("ColorPage").Focus();
            }
        }
        void Commit(string hex)
        {
            var existing=state.Tint(colorTarget);
            if(existing!=null && existing.Get(editingDown)==hex)return;
            state.SetTint(colorTarget,editingDown,hex);change();
        }
        void InitColors()
        {
            Get<ToggleButton>("ColorTab").Click+=(s,e)=>ShowColors(colorTarget);
            Get<Button>("EditColors").Click+=(s,e)=>ShowColors(null);
            Get<Button>("ResetTint").Click+=(s,e)=>{state.ClearTint(colorTarget);change();};
            Get<Button>("ResetOne").Click+=(s,e)=>{state.SetTint(colorTarget,editingDown,"");change();};
            for(int i=0;i<2;i++){
                bool down=i==1;string name=names[i];
                var box=Get<TextBox>(name+"Hex");
                Get<Border>(name+"Card").MouseLeftButtonDown+=(s,e)=>{
                    if(e.OriginalSource is TextBox || box.IsMouseOver)return;
                    ClearHexFocus();editingDown=down;RefreshColors();
                };
                box.GotKeyboardFocus+=(s,e)=>{editingDown=down;RefreshColors();box.SelectAll();};
                box.PreviewMouseLeftButtonDown+=(s,e)=>{if(!box.IsKeyboardFocused){box.Focus();box.SelectAll();e.Handled=true;}};
                box.LostKeyboardFocus+=(s,e)=>{if(colorPage)RefreshColors();};
                box.TextChanged+=(s,e)=>{
                    if(internalUpdate || !box.IsKeyboardFocused)return;
                    string hex=KeyTint.Normalize(box.Text);
                    if(hex.Length>0){editingDown=down;Commit(hex);}
                    else Get<TextBlock>("ColorHelp").Text="请输入六位十六进制颜色，例如 #69D8FF。未完成的输入不会保存。";
                };
                box.PreviewKeyDown+=(s,e)=>{
                    if(e.Key==System.Windows.Input.Key.Enter){ClearHexFocus();e.Handled=true;}
                };
            }
            foreach(string code in colors){
                string hex="#"+code;
                var c=CapColors.Custom(hex);
                var chip=new Border{CornerRadius=new CornerRadius(8),BorderThickness=new Thickness(1),Background=PaintBrush(c.Sample),
                                      BorderBrush=PaintBrush(Draw.Rgb(0xDFE2F0)),Cursor=Cursors.Hand,Margin=new Thickness(4),ToolTip=hex};
                chip.MouseLeftButtonDown+=(s,e)=>{ClearHexFocus();Commit(hex);e.Handled=true;};
                swatches.Add(hex,chip);
                Get<UniformGrid>("QuickColors").Children.Add(chip);
            }
            var scroll=Get<ScrollViewer>("TintScroll");
            scroll.PreviewMouseWheel+=(s,e)=>{
                if(scroll.ScrollableWidth>0){scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset-(e.Delta>0?112:-112));e.Handled=true;}
            };
            AttachPicker("ColorPlane",false);AttachPicker("HueStrip",true);
        }
        void ScopeButtons(List<Key> list)
        {
            var key=Keyboard.Join(list);
            if(key==scopeKey)return;
            scopeKey=key;
            var panel=Get<StackPanel>("TintScope");
            panel.Children.Clear();scopeButtons.Clear();
            var choices=new List<Key>{null};choices.AddRange(list);
            foreach(Key choice in choices){
                Key local=choice;
                string label=local==null?"全局配色":local.Label;
                var b=new ToggleButton{
                    Tag=local,Style=(Style)Window.Resources["Pill"],Content=label,Margin=new Thickness(0,0,7,0),
                    Width=local==null?96:Math.Max(48,26+label.Length*9), Height=33,FontSize=13};
                b.Click+=(s,e)=>{colorTarget=local;RefreshColors();};
                scopeButtons.Add(b);panel.Children.Add(b);
            }
        }
        internal void ShowColors(Key k)
        {
            Page(false,true);
            colorTarget=k;
            RefreshColors();
            var button=scopeButtons.FirstOrDefault(b=>b.Tag==k);
            if(button!=null)button.BringIntoView();
        }
        void RefreshColors()
        {
            if(!colorPage)return;
            internalUpdate=true;
            try{
                var selected=state.Selected();
                if(colorTarget!=null && !selected.Contains(colorTarget))colorTarget=null;
                ScopeButtons(selected);
                var target=state.Tint(colorTarget);
                foreach(var b in scopeButtons){
                    var k=b.Tag as Key;
                    b.IsChecked=k==colorTarget;
                    bool own=k!=null && state.Tint(k)!=null;
                    b.BorderBrush=own?accent:PaintBrush(Draw.Rgb(0xDDDFEE));
                    b.ToolTip=own?"已单独配色":null;
                }
                Get<Button>("ResetTint").Content=colorTarget==null?"恢复主题配色":"跟随全局配色";
                Get<Button>("ResetTint").IsEnabled=target!=null && !target.Empty;
                Get<Button>("ResetOne").IsEnabled=target!=null&&!String.IsNullOrEmpty(target.Get(editingDown));
                string label=colorTarget==null ? (selected.Count==0?"W":selected[0].Label):colorTarget.Label;
                for(int i=0;i<2;i++){
                    string name=names[i];bool down=i==1;
                    var style=state.ResolveTint(colorTarget,down);
                    var card=Get<Border>(name+"Card");
                    card.BorderBrush=down==editingDown?accent:PaintBrush(Draw.Rgb(0xE4E6F1));
                    var box=Get<TextBox>(name+"Hex");
                    if(!box.IsKeyboardFocused || inPicker)box.Text=style.Hex;
                    Get<Border>(name+"Shadow").Background=PaintBrush(style.Side);
                    Get<Border>(name+"Key").Background=PaintBrush(style.Sample);
                    var text=Get<TextBlock>(name+"Label");text.Text=label;text.Foreground=PaintBrush(style.Label);
                }
                var current=state.ResolveTint(colorTarget,editingDown);
                Get<TextBlock>("EditingTint").Text=(colorTarget==null?"全局":colorTarget.Label)+"  ·  "+(editingDown?"按下":"常态");
                foreach(var pair in swatches){
                    if(pair.Key!=current.Hex)pair.Value.Child=null;
                    else pair.Value.Child=new TextBlock{FontFamily=new FontFamily("Segoe MDL2 Assets"),Text="\uE73E",FontSize=15,
                        VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center,Foreground=PaintBrush(CapColors.Foreground(current.Sample))};
                }
                Get<TextBlock>("ColorHelp").Text=colorTarget==null?
                    "点选颜色卡，再拖动调色板或输入色值。单键配色优先于全局配色。":
                    "此键的配色随键位保留，切换预设也会生效。未修改的颜色沿用全局配色。";
                if(!inPicker)SetHsv(current.Sample);
                DrawPicker();
            }finally{internalUpdate=false;}
        }
    }
}
