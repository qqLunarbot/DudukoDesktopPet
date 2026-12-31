using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Collections.Generic;
using System.Globalization;
using System.Xml;
using System.Xml.Serialization;

namespace Lunar
{
    internal sealed class Key
    {
        internal readonly string Name, Label;
        internal readonly int Virtual, Line;
        internal readonly double Units;
        internal Key(string name, string label, int vk, int line, double units)
        {
            Name=name; Label=label; Virtual=vk; Line=line; Units=units;
        }
        public override string ToString() { return Name; }
    }

    internal static class Keyboard
    {
        internal static readonly Dictionary<string, Key> Keys = new Dictionary<string, Key>();
        internal static readonly List<List<Key>> MainRows=new List<List<Key>>();
        internal static readonly List<List<Key>> MoreRows=new List<List<Key>>();
        internal static readonly string[] Titles={"移动","射击","技能","方向键","音游","办公","自定义"};
        internal static readonly string[] Presets={
            "W A S D Shift Space",
            "1 2 3 Q W E R A S D F C Ctrl Shift Space",
            "1 2 3 4 Q W E R D F",
            "Up Left Down Right",
            "D F J K",
            "Tab S Enter Z X C V Ctrl Shift Alt"
        };
        internal const int UserSet=6;

        static Keyboard()
        {
            Row(false,"Esc:27:1.45 F1:112 F2:113 F3:114 F4:115 F5:116 F6:117 F7:118 F8:119 F9:120 F10:121 F11:122 F12:123");
            Row(false,"~:192 1 2 3 4 5 6 7 8 9 0 -:189 =:187 Back:8:2:⌫");
            Row(false,@"Tab:9:1.48 Q W E R T Y U I O P [:219 ]:221 \:220:1.52");
            Row(false,"Caps:20:1.8 A S D F G H J K L ;:186 ':222 Enter:13:2.2");
            Row(false,"Shift:16:2.32 Z X C V B N M ,:188 .:190 /:191 Up:38:1:↑ Del:46:1.68");
            Row(false,"Ctrl:17:1.72 Win:91:1.36 Alt:18:1.36 Space:32:7.56 Left:37:1:← Down:40:1:↓ Right:39:1:→");
            Row(true,"Num:144:1.2:Num N/:111:1:N/ N*:106:1:N* N-:109:1:N−");
            Row(true,"N7:103 N8:104 N9:105 N+:107");
            Row(true,"N4:100 N5:101 N6:102 N.:110");
            Row(true,"N1:97 N2:98 N3:99 N0:96");
            Row(true,"Ins:45 Home:36 PgUp:33");
            Row(true,"Pause:19 End:35 PgDn:34");
        }

        private static void Row(bool other, string names)
        {
            List<List<Key>> rows=other ? MoreRows : MainRows;
            var row=new List<Key>();
            foreach(string item in names.Split(' ')){
                string[] fields=item.Split(':');
                int vk=fields.Length>1?Int32.Parse(fields[1]):(int)item[0];
                double w=fields.Length>2?Double.Parse(fields[2],CultureInfo.InvariantCulture):1;
                string label=fields.Length>3?fields[3]:fields[0];
                var key=new Key(fields[0],label,vk,rows.Count+(other?6:0),w);
                row.Add(key); Keys.Add(key.Name,key);
            }
            rows.Add(row);
        }

        internal static List<Key> Resolve(string list)
        {
            var selected=new HashSet<string>((list??"").Split(' '));
            return MainRows.Concat(MoreRows).SelectMany(r=>r).Where(k=>selected.Contains(k.Name)).ToList();
        }
        internal static string Join(IEnumerable<Key> list){return String.Join(" ",list.Select(k=>k.Name));}
    }

    [XmlRoot("Lunar")]
    public sealed partial class Options
    {
        public bool Top=true, Through=false, KeysOn=true, OnlyHeld=false, Idle=true, React=true, Look=true, Aim=true, Orbit=true;
        public int Size=100, Opacity=100, Theme=0, Profile=0, X=0, Y=0;
        public bool Placed=false;
        public string Custom=Keyboard.Presets[0];

        internal List<Key> Selected() {return Keyboard.Resolve(Profile==Keyboard.UserSet ? Custom : Keyboard.Presets[Profile]);}
        internal void Toggle(Key key)
        {
            var keys=Selected();
            if(!keys.Remove(key)) keys.Add(key);
            Custom=Keyboard.Join(keys);
            Profile=Keyboard.UserSet;
        }
        internal void Normalize()
        {
            if(Profile<0||Profile>Keyboard.UserSet) Profile=0;
            Size=Math.Max(60,Math.Min(180,Size));
            Opacity=Math.Max(25,Math.Min(100,Opacity));
            if(Theme<0||Theme>2) Theme=0;
            CleanColors();
            Custom=Keyboard.Join(Keyboard.Resolve(Custom));
            if(Math.Abs((long)X)>200000||Math.Abs((long)Y)>200000) Placed=false;
        }
    }

    internal sealed class Preferences
    {
        readonly string file;
        readonly string previous;
        // The original location and XML root are read only for pre-1.4.1 settings.
        const string LegacyName="Yuetuan";
        internal static Preferences ForUser(string localData)
        {
            return new Preferences(Path.Combine(localData,"LunarPet"),Path.Combine(localData,LegacyName+"Pet"));
        }
        internal Preferences(string folder)
        {
            file=Path.Combine(folder,"preferences.xml");
        }
        Preferences(string folder,string oldFolder):this(folder)
        {
            // An empty existing folder also counts as a deliberate reset.
            if(!Directory.Exists(folder))previous=Path.Combine(oldFolder,"preferences.xml");
        }
        internal Options Read()
        {
            try{
                bool import=previous!=null&&!Directory.Exists(Path.GetDirectoryName(file))&&File.Exists(previous);
                if(import||File.Exists(file)){
                    var settings=new XmlReaderSettings { DtdProcessing=DtdProcessing.Prohibit, XmlResolver=null, MaxCharactersInDocument=32768 };
                    using(var xml=XmlReader.Create(import?previous:file,settings)){
                        var serializer=xml.IsStartElement(LegacyName)
                            ?new XmlSerializer(typeof(Options),new XmlRootAttribute(LegacyName))
                            :new XmlSerializer(typeof(Options));
                        var state=(Options)serializer.Deserialize(xml);
                        if(state==null)return new Options();
                        state.Normalize();
                        if(import&&!File.Exists(file))Write(state);
                        return state;
                    }
                }
            } catch(IOException){} catch(InvalidOperationException){} catch(UnauthorizedAccessException){} catch(XmlException){}
            return new Options();
        }
        internal bool Write(Options state)
        {
            try{
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                string tmp=file+".new";
                using(var stream=new FileStream(tmp,FileMode.Create,FileAccess.Write,FileShare.None))
                    new XmlSerializer(typeof(Options)).Serialize(stream,state);
                if(File.Exists(file)) File.Replace(tmp,file,null); else File.Move(tmp,file);
                return true;
            } catch(IOException){} catch(UnauthorizedAccessException){} catch(InvalidOperationException){}
            return false;
        }
    }

    // Only the state currently needed to draw selected keys is kept. No release timer.
    internal sealed class LiveKeys
    {
        private readonly HashSet<Key> held=new HashSet<Key>();
        internal bool Lit(Key k) {return held.Contains(k);}
        internal int Count {get{return held.Count;}}
        internal long Revision {get;private set;}
        internal void Reset(){if(held.Count>0){held.Clear();Revision++;}}
        internal bool Set(Key key,bool on){
            bool changed=on?held.Add(key):held.Remove(key);
            if(changed)Revision++;
            return changed;
        }
        int Vector(string letter,string arrow){return (Lit(Keyboard.Keys[letter]) || Lit(Keyboard.Keys[arrow]))?1:0;}
        internal int Aim()
        {
            if(Count==0)return -1;
            int x=Vector("D","Right")-Vector("A","Left"),y=Vector("S","Down")-Vector("W","Up");
            return (x==0 && y==0) ? -1 : Motion.Direction(x,y);
        }
        internal bool Sample(List<Key> mapped, Func<int,bool> read, out Key started)
        {
            started=null;
            bool change=false;
            foreach(Key key in mapped){
                bool on=read(key.Virtual)||(key.Virtual==91 && read(92));
                if(!Set(key,on))continue;
                change=true;
                if(on && (started==null || key.Name=="Space")) started=key;
            }
            return change;
        }
    }
}
