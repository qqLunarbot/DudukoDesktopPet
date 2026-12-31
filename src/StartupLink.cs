using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace Lunar
{
    // An ordinary shortcut in the current user's Startup folder. The shortcut
    // itself is the setting. Reading preferences or starting the pet never writes it.
    internal sealed class StartupLink
    {
        internal const string Argument="--startup";
        const string Label="Lunar 桌宠（登录启动）";
        readonly string exe=Assembly.GetExecutingAssembly().Location;
        readonly string folder;
        internal string FileName {get{return Path.Combine(folder,Label+".lnk");}}
#if TEST
        internal StartupLink(string testFolder=null)
        {
            folder=testFolder??Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"test-login");
        }
#else
        internal StartupLink(){folder=Environment.GetFolderPath(Environment.SpecialFolder.Startup);}
#endif
        [ComImport,Guid("00021401-0000-0000-C000-000000000046")]
        class ShellLink {}
        [ComImport,Guid("000214F9-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ILink
        {
            void GetPath([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder path,int max,IntPtr data,uint flags);
            void GetIDList(out IntPtr id);
            void SetIDList(IntPtr id);
            void GetDescription([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder text,int max);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string text);
            void GetWorkingDirectory([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder text,int max);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string text);
            void GetArguments([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder text,int max);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string text);
            void GetHotkey(out short code);
            void SetHotkey(short code);
            void GetShowCmd(out int n);
            void SetShowCmd(int n);
            void GetIconLocation([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder text,int max,out int index);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string text,int index);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string text,uint reserved);
            void Resolve(IntPtr owner,uint flags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string text);
        }
        bool Read()
        {
            if(String.IsNullOrWhiteSpace(folder))throw new DirectoryNotFoundException();
            if(!File.Exists(FileName))return false;
            if((File.GetAttributes(FileName)&FileAttributes.ReparsePoint)!=0)throw new IOException();
            var link=(ILink)new ShellLink();
            try{
                ((IPersistFile)link).Load(FileName,0);
                var path=new StringBuilder(1024);var args=new StringBuilder(256);
                link.GetPath(path,path.Capacity,IntPtr.Zero,4);
                link.GetArguments(args,args.Capacity);
                if(!String.Equals(path.ToString(),exe,StringComparison.OrdinalIgnoreCase)||args.ToString()!=Argument)
                    throw new IOException("Different shortcut");
                return true;
            }finally{Marshal.FinalReleaseComObject(link);}
        }
        void Create()
        {
            Directory.CreateDirectory(folder);
            var link=(ILink)new ShellLink();
            string temp=Path.Combine(folder,"."+Guid.NewGuid().ToString("N")+".tmp");
            try{
                link.SetPath(exe);link.SetArguments(Argument);
                link.SetWorkingDirectory(Path.GetDirectoryName(exe));
                link.SetDescription("登录 Windows 时启动 Lunar 桌宠");
                ((IPersistFile)link).Save(temp,true);
                File.Move(temp,FileName);
            }finally{
                Marshal.FinalReleaseComObject(link);
                if(File.Exists(temp))File.Delete(temp);
            }
        }
        // null means inspect only. Never replace or delete unrelated entries.
        internal bool Update(bool? desired,out bool enabled)
        {
            enabled=false;
            try{
                enabled=Read();
                if(desired.HasValue && enabled!=desired.Value){
                    if(desired.Value)Create();else File.Delete(FileName);
                    enabled=Read();
                }
                return !desired.HasValue||desired.Value==enabled;
            }catch(UnauthorizedAccessException){}catch(IOException){}catch(COMException){}
            catch(ArgumentException){}catch(System.Security.SecurityException){}
            return false;
        }
    }
}
