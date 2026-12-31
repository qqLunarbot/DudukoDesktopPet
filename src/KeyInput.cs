using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Yuetuan
{
    // RIDEV_INPUTSINK gives the non-activating layer keyboard make/break messages.
    // It does not block foreground input, register shortcuts, or install hooks.
    internal sealed class KeyInput:IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Device {internal ushort Page, Usage; internal uint Flags; internal IntPtr Window;}
        [StructLayout(LayoutKind.Sequential)]
        struct Header {internal uint Kind, Bytes; internal IntPtr Device, Tag;}
        [StructLayout(LayoutKind.Sequential)]
        struct Packet {
            internal Header Header;
            internal ushort Scan, Flags, Reserved, Virtual;
            internal uint Message, Extra;
            internal uint Padding1, Padding2;
        }
        [DllImport("user32.dll",SetLastError=true)]
        static extern bool RegisterRawInputDevices(ref Device device,uint count,uint size);
        [DllImport("user32.dll")]
        static extern uint GetRawInputData(IntPtr data,uint command,out Packet result,ref uint bytes,uint headerBytes);
        [DllImport("user32.dll")] static extern short GetKeyState(int vKey);

        const uint Sink=0x100, Notify=0x2000, Remove=1, ReadInput=0x10000003;
        const int Break=1, Extended=2;
        static readonly uint headerSize=(uint)Marshal.SizeOf(typeof(Header)), packetSize=(uint)Marshal.SizeOf(typeof(Packet));
        readonly Key[] selected=new Key[256];
        readonly byte[] heldSides=new byte[256];
        readonly LiveKeys lights;
        readonly Action<Key> changed;
        IntPtr window;
        List<Key> mapped=new List<Key>();
        internal bool Registered {get{return window!=IntPtr.Zero;}}
        internal KeyInput(LiveKeys lights,Action<Key> changed){this.lights=lights;this.changed=changed;}

        static bool Register(IntPtr target)
        {
            var d=new Device{Page=1,Usage=6,Flags=target==IntPtr.Zero?Remove:(Sink|Notify),Window=target};
            return RegisterRawInputDevices(ref d,1,(uint)Marshal.SizeOf(typeof(Device)));
        }
        internal void Configure(IntPtr hwnd,List<Key> keys)
        {
            if(Keyboard.Join(mapped)!=Keyboard.Join(keys)){
                Reset();
                Array.Clear(selected,0,selected.Length);
                foreach(Key k in keys)selected[k.Virtual]=k;
            }
            mapped=keys;
            var next=keys.Count==0?IntPtr.Zero:hwnd;
            if(window==next)return;
            if(window!=IntPtr.Zero)Register(IntPtr.Zero);
            window=next!=IntPtr.Zero && Register(next)?next:IntPtr.Zero;
        }
        internal void Reset()
        {
            Array.Clear(heldSides,0,heldSides.Length);
            lights.Reset();
        }
        internal void Receive(IntPtr raw)
        {
            if(!Registered || mapped.Count==0)return;
            uint size=packetSize;
            Packet p;
            uint bytes=GetRawInputData(raw,ReadInput,out p,ref size,headerSize);
            if(bytes==UInt32.MaxValue || bytes<headerSize+16 || p.Header.Kind!=1)return;
            int vk=p.Virtual;
            if((p.Flags&Extended)==0 && ((vk>=33 && vk<=40)||vk==45||vk==46||vk==12)
                && (GetKeyState(144)&1)!=0){
                switch(p.Scan){
                    case 0x47:vk=103;break;case 0x48:vk=104;break;case 0x49:vk=105;break;
                    case 0x4B:vk=100;break;case 0x4C:vk=101;break;case 0x4D:vk=102;break;
                    case 0x4F:vk=97;break;case 0x50:vk=98;break;case 0x51:vk=99;break;
                    case 0x52:vk=96;break;case 0x53:vk=110;break;
                }
            }
            Transition(vk,p.Scan,p.Flags);
        }
        internal void Transition(int vk,int scan,int flags)
        {
            if(vk<=0||vk>=255||scan==255)return;
            int bit=1;
            bool extended=(flags&Extended)!=0;
            // Some keyboards report sides separately, others share the generic virtual key.
            switch(vk){
                case 16:case 160:case 161:
                    if(extended)return;
                    bit=(vk==161||scan==0x36)?2:1;vk=16;break;
                case 17:case 162:case 163:bit=(vk==163||extended)?2:1;vk=17;break;
                case 18:case 164:case 165:bit=(vk==165||extended)?2:1;vk=18;break;
                case 92:vk=91;bit=2;break;
                case 13:bit=extended?2:1;break;
            }
            Key key=selected[vk];
            if(key==null)return;
            bool down=(flags&Break)==0;
            byte state=heldSides[vk];
            state=(byte)(down?(state|bit):(state&~bit));
            heldSides[vk]=state;
            // A key repeat is not a new press. Release redraws immediately, including in held-only mode.
            if(lights.Set(key,state!=0))changed(state!=0?key:null);
        }

        // Backup for virtual keyboards and systems where raw input is unavailable.
        // A background GetAsyncKeyState returning zero must never cancel a real physical hold.
        internal void Reconcile(Func<int,bool> read)
        {
            if(mapped.Count==0)return;
            Key start=null;
            bool altered=false;
            foreach(Key k in mapped){
                int vk=k.Virtual;
                if(heldSides[vk]!=0 && vk!=19)continue;
                bool down=read(vk)||(vk==91 && read(92));
                if(!down && vk==19)heldSides[vk]=0;
                if(!lights.Set(k,down))continue;
                altered=true;
                if(down && (start==null||k.Name=="Space"))start=k;
            }
            if(altered)changed(start);
        }
        public void Dispose()
        {
            if(Registered)Register(IntPtr.Zero);
            window=IntPtr.Zero;
            Reset();
        }
    }
}
