using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.Principal;
using System.Threading;
using System.Windows.Threading;

namespace Lunar
{
    // A one-time, random identifier only acknowledges startup. No commands or input data are exchanged.
    internal sealed class Handover : IDisposable
    {
        internal readonly string Id;
        readonly EventWaitHandle ready,accept;
        internal Handover()
        {
            Id=Guid.NewGuid().ToString("N");
            bool created;
            ready=new EventWaitHandle(false,EventResetMode.ManualReset,Name(Id),out created);
            if(!created){ready.Dispose();throw new InvalidOperationException();}
            try{
                accept=new EventWaitHandle(false,EventResetMode.ManualReset,Name(Id)+"_Accepted",out created);
                if(!created){accept.Dispose();throw new InvalidOperationException();}
            }catch{ready.Dispose();throw;}
        }
        Handover(string id,EventWaitHandle e){Id=id;ready=e;accept=EventWaitHandle.OpenExisting(Name(id)+"_Accepted");}
        static string Name(string id){return @"Local\Lunar_Startup_"+id;}
        internal static Handover Receive(string id)
        {
            Guid token;
            if(!Guid.TryParseExact(id,"N",out token))return null;
            try{
                var pending=EventWaitHandle.OpenExisting(Name(id));
                try{return new Handover(id,pending);}catch{pending.Dispose();throw;}
            }
            catch(WaitHandleCannotBeOpenedException){}
            catch(UnauthorizedAccessException){}
            catch(IOException){}
            return null;
        }
        // If the old app has already timed out or quit, a late replacement must exit.
        internal bool Confirm(int ms=3500){ready.Set();return accept.WaitOne(ms);}
        internal void Accept(){accept.Set();}
        internal bool Ready(int ms){return ready.WaitOne(ms);}
        public void Dispose(){ready.Dispose();accept.Dispose();}
    }

    // The mode is the current process token. It never depends on a game name, HWND or persisted option.
    internal sealed class GameMode:IDisposable
    {
        internal static bool IsAdministrator()
        {
            using(var me=WindowsIdentity.GetCurrent())
                return new WindowsPrincipal(me).IsInRole(WindowsBuiltInRole.Administrator);
        }
        internal readonly bool Enabled;
        internal bool Busy {get;private set;}
        internal string Info {get;private set;}
        internal Action Updated;
        internal Action Replaced;
        readonly Dispatcher dispatcher;
        volatile bool disposed;
        internal GameMode(bool admin)
        {
            dispatcher=Dispatcher.CurrentDispatcher;
            Enabled=admin;
            Info=admin?"已开启，退出 Lunar 后结束。":"游戏模式尚未开启。";
        }
        internal void Launch()
        {
            if(Enabled || Busy || disposed)return;
            Busy=true;
            SetStatus("请在 Windows 授权窗口中确认。");
            var worker=new Thread(StartElevated);
            worker.IsBackground=true;
            worker.SetApartmentState(ApartmentState.STA);
            worker.Start();
        }
        void SetStatus(string s)
        {
            Info=s;
            if(Updated!=null)Updated();
        }
        void Post(Action a)
        {
            if(!disposed&&!dispatcher.HasShutdownStarted)
                dispatcher.BeginInvoke(new Action(()=>{if(!disposed)a();}));
        }
        void Failure(string error)
        {
            Post(()=>{Busy=false;SetStatus(error);});
        }
        void StartElevated()
        {
            try{
                using(var signal=new Handover()){
                    var file=Assembly.GetExecutingAssembly().Location;
                    // Only the current executable is launched and only on an explicit button click.
                    var request=new ProcessStartInfo(file,"--game-mode "+signal.Id){
                        UseShellExecute=true,Verb="runas",WorkingDirectory=Path.GetDirectoryName(file),
                        WindowStyle=ProcessWindowStyle.Normal
                    };
                    using(var next=Start(request)){
                        if(next==null){Failure("未能启动管理员版本，Lunar 仍在普通模式下运行。");return;}
                        Post(()=>SetStatus("Windows 已授权，正在启动 Lunar…"));
                        var time=Stopwatch.StartNew();
                        while(!disposed && time.ElapsedMilliseconds<12000){
                            if(signal.Ready(100)){
                                if(disposed)return;
                                signal.Accept();
                                Post(()=>{if(Replaced!=null)Replaced();});
                                return;
                            }
                            try{
                                if(next.HasExited&&!signal.Ready(0)){
                                    Failure("管理员版本已退出。普通模式已保留，可以重试。");return;
                                }
                            }catch(Win32Exception){}catch(InvalidOperationException){}
                        }
                        if(!disposed)Failure("启动超时，普通模式已保留。请重试。");
                    }
                }
            }catch(Win32Exception e){
                Failure(e.NativeErrorCode==1223?"已取消授权，继续使用普通模式。":
                    "Windows 未能启动游戏模式（"+e.NativeErrorCode+"），可重试。");
            }catch(Exception){Failure("本次启动未完成，普通模式已保留。请重试。");}
        }
#if TEST
        internal Func<ProcessStartInfo,Process> TestLaunch;
#endif
        Process Start(ProcessStartInfo request)
        {
#if TEST
            if(TestLaunch!=null)return TestLaunch(request);
            throw new InvalidOperationException("No administrator launch in tests.");
#else
            return Process.Start(request);
#endif
        }
        public void Dispose(){disposed=true;Updated=null;Replaced=null;}
    }
}
