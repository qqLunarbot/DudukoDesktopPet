using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Xml.Serialization;

namespace Yuetuan
{
    public sealed class KeyTint
    {
        [XmlAttribute]public string Name="";
        [XmlAttribute]public string Normal="";
        [XmlAttribute]public string Pressed="";
        internal bool Empty {get{return String.IsNullOrEmpty(Normal)&&String.IsNullOrEmpty(Pressed);}}
        internal static string Normalize(string value)
        {
            string s=(value??"").Trim();
            if(s.StartsWith("#"))s=s.Substring(1);
            int color;
            return s.Length==6 && Int32.TryParse(s,NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture,out color)?
                "#"+color.ToString("X6"):"";
        }
        internal void Validate(){Normal=Normalize(Normal);Pressed=Normalize(Pressed);}
        internal string Get(bool active){return active?Pressed:Normal;}
        internal void Set(bool active,string value)
        {
            if(active)Pressed=Normalize(value);else Normal=Normalize(value);
        }
    }

    public sealed partial class Options
    {
        public KeyTint DefaultColors=new KeyTint();
        [XmlArrayItem("Key")]public List<KeyTint> KeyColors=new List<KeyTint>();
        internal void CleanColors()
        {
            if(DefaultColors==null)DefaultColors=new KeyTint();
            DefaultColors.Validate();DefaultColors.Name="";
            if(KeyColors==null)KeyColors=new List<KeyTint>();
            var keep=new List<KeyTint>();var names=new HashSet<string>();
            foreach(var t in KeyColors){
                if(t==null||String.IsNullOrEmpty(t.Name)||!Keyboard.Keys.ContainsKey(t.Name))continue;
                t.Validate();
                if(!t.Empty && names.Add(t.Name))keep.Add(t);
            }
            KeyColors=keep;
        }
        internal KeyTint Tint(Key k)
        {
            return k==null ? DefaultColors : KeyColors.FirstOrDefault(t=>t.Name==k.Name);
        }
        internal void SetTint(Key k,bool pressed,string value)
        {
            var t=Tint(k);
            if(t==null){t=new KeyTint{Name=k.Name};KeyColors.Add(t);}
            t.Set(pressed,value);
            if(k!=null&&t.Empty)KeyColors.Remove(t);
        }
        internal void ClearTint(Key k)
        {
            if(k==null)DefaultColors=new KeyTint();
            else KeyColors.RemoveAll(t=>t.Name==k.Name);
        }
        internal CapColors ResolveTint(Key k,bool down)
        {
            KeyTint specific=Tint(k);
            string hex=specific==null ? "" : specific.Get(down);
            if(String.IsNullOrEmpty(hex))hex=DefaultColors.Get(down);
            return String.IsNullOrEmpty(hex)?CapColors.Preset(Theme,down):CapColors.Custom(hex);
        }
    }

    // Compute these once per change, not in the input loop.
    internal struct CapColors
    {
        internal Color High,Low,Side,Label,Sample;
        internal bool Customized;
        internal string Hex {get{return "#"+(Sample.ToArgb()&0xFFFFFF).ToString("X6");}}
        internal static CapColors Preset(int theme,bool active)
        {
            if(active)return Built(0xFFF6BC,0xFFCE69,0xD89148,0x60391B,0xFFE294);
            switch(theme){
                case 1:return Built(0xFFFFFF,0xE4E8FA,0xADB4D4,0x363B64,0xF2F4FC);
                case 2:return Built(0x8977EC,0x634EBC,0x45368B,0xFFFFFF,0x7663D4);
                default:return Built(0x404567,0x262B4B,0x14172F,0xFFFFFF,0x333859);
            }
        }
        static CapColors Built(int high,int low,int side,int label,int sample)
        {
            return new CapColors{High=Draw.Rgb(high),Low=Draw.Rgb(low),Side=Draw.Rgb(side),Label=Draw.Rgb(label),Sample=Draw.Rgb(sample)};
        }
        static double Linear(byte c)
        {
            double n=c/255.0;
            return n<=.04045?n/12.92:Math.Pow((n+.055)/1.055,2.4);
        }
        internal static Color Foreground(Color c)
        {
            double l=.2126*Linear(c.R)+.7152*Linear(c.G)+.0722*Linear(c.B);
            return l>.179?Color.Black:Color.White;
        }
        internal static CapColors Custom(string hex)
        {
            var c=Draw.Rgb(Int32.Parse(hex.Substring(1),NumberStyles.HexNumber,CultureInfo.InvariantCulture));
            var edge=Color.FromArgb(c.R*69/100,c.G*69/100,c.B*69/100);
            return new CapColors{Customized=true,High=c,Low=c,Side=edge,Sample=c,Label=Foreground(c)};
        }
    }
}
