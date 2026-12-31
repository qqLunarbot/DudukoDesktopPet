using System;
using System.Drawing;

namespace Yuetuan
{
    internal struct Pose : IEquatable<Pose>
    {
        internal int Row,Col,Float,Light,OrbitTick;
        internal int GazeX,GazeY,LeanX,LeanY,Blink,Dream,Drift;
        internal Pose(int row,int col,int lift=0,int light=0) { Row=row; Col=col; Float=lift; Light=light; OrbitTick=0; GazeX=GazeY=LeanX=LeanY=Blink=Dream=Drift=0; }
        public bool Equals(Pose p) {return Row==p.Row && Col==p.Col && Float==p.Float && Light==p.Light && OrbitTick==p.OrbitTick &&
            GazeX==p.GazeX && GazeY==p.GazeY && LeanX==p.LeanX && LeanY==p.LeanY && Blink==p.Blink && Dream==p.Dream && Drift==p.Drift;}
    }

    internal sealed class Motion
    {
        static readonly int[][] Frames={
            new[]{280,110,110,140,140,320},
            new[]{120,120,120,120,120,120,120,220},
            new[]{120,120,120,120,120,120,120,220},
            new[]{140,140,140,280}, new[]{140,140,140,140,280},
            new[]{140,140,140,140,140,140,140,240},
            new[]{150,150,150,150,150,260},
            new[]{120,120,120,120,120,220},
            new[]{150,150,150,150,150,280}
        };
        static int At(int row,long elapsed){
            for(int i=0;i<Frames[row].Length;i++){
                elapsed-=Frames[row][i]; if(elapsed<0) return i;
            }
            return -1;
        }

        long actionAt=-10000,dragAt,changedAt,lastXAt,lookAt=-10000;
        int action=0, direction=1, lastX, lookIndex;
        bool dragging;
        internal const int SleepAfter=60000, BreathPeriod=4320;
        internal int Aim=-1;
        long guideAt=-1, wakeAt=-10000, settledAt=-10000;
        int lastAim=-1, sleepStage=-1, wakeStage=-1;
        double eyeX,eyeY,leanX,leanY;
        internal bool Sleeping {get{return sleepStage>=0;}}
        long orbitLast=-1, orbitRest;
        internal int PlanetTick(long now)
        {
            if(Sleeping&&orbitLast>=0)orbitRest+=Math.Max(0,now-orbitLast);
            orbitLast=now;
            return Orbit.Time(now-orbitRest/2);
        }
        internal static bool IsDirection(Key k)
        {
            switch(k.Name){
                case "A":case "S":case "D":case "W":case "Up":case "Down":case "Left":case "Right":return true;
                default:return false;
            }
        }
        // Two cascaded, damped responses. Move the eyes first, then the head.
        // The exact exponential step is independent of the keyboard event rate.
        static void Follow(double target,double dt,ref double eye,ref double lean)
        {
            double e=Math.Exp(-dt/53.0),l=Math.Exp(-dt/86.0);
            lean=target+(lean-target)*l+(eye-target)*(53.0/33.0)*(l-e);
            eye=target+(eye-target)*e;
        }
        static int Unit(double x){return Math.Max(-100,Math.Min(100,(int)Math.Round(x*100)));}
        bool Steering(long now,out Pose pose)
        {
            double dt=guideAt<0?0:Math.Max(0,now-guideAt);
            double angle=lastAim*Math.PI/8.0;
            if(lastAim>=0||Math.Abs(eyeX)+Math.Abs(eyeY)+Math.Abs(leanX)+Math.Abs(leanY)>.0005){
                Follow(lastAim<0?0:Math.Sin(angle),dt,ref eyeX,ref leanX);
                Follow(lastAim<0?0:-Math.Cos(angle),dt,ref eyeY,ref leanY);
            }
            guideAt=now;lastAim=Aim;
            pose=new Pose(0,0){GazeX=Unit(eyeX),GazeY=Unit(eyeY),LeanX=Unit(leanX),LeanY=Unit(leanY)};
            if(Aim>=0&&action==7)action=0;
            return Aim>=0||pose.GazeX!=0||pose.GazeY!=0||pose.LeanX!=0||pose.LeanY!=0;
        }
        Pose Doze(long elapsed)
        {
            wakeAt=-10000;
            sleepStage=elapsed<210?0:elapsed<455?1:elapsed<690?2:elapsed<1020?3:4;
            if(sleepStage<4)return new Pose(5,sleepStage);
            long rest=elapsed-1020;
            int tick=(int)(rest%BreathPeriod)/40;
            double breath=.5-.5*Math.Cos(tick*40*2*Math.PI/BreathPeriod);
            return new Pose(5,4){Dream=tick+1,Drift=(int)Math.Round(-225*breath)};
        }
        internal static int Direction(int dx,int dy){return (int)Math.Round(Math.Atan2(dx,-dy)*8/Math.PI+16)%16;}
        internal void Wave(long now) {Play(3,now);}
        internal void Type(Key k,long now)
        {
            if(dragging || (now-actionAt<650 && (action==3 || action==4 || action==11))) return;
            if(k.Name=="Space") Play(4,now);
            else if(action!=7 || now-actionAt>690) Play(7,now);
        }
        void Play(int row,long now) {action=row;actionAt=now;lookAt=-10000;}
        internal void StartDrag(Point cursor,long now)
        {
            dragging=true; dragAt=changedAt=lastXAt=now;lastX=cursor.X;
        }
        internal void Move(Point cursor,long now)
        {
            int dx=cursor.X-lastX;
            if(Math.Abs(dx)>=3){
                int next=dx>0 ? 1:2;
                if(next!=direction||now-lastXAt>175) changedAt=now;
                direction=next;lastXAt=now;lastX=cursor.X;
            }
        }
        internal void Drop(long now){dragging=false;Play(11,now);}
        internal void LookAt(int dx,int dy,long now)
        {
            if(dx*dx+dy*dy<144) {lookAt=-10000;return;}
            lookIndex=Direction(dx,dy);
            lookAt=now;
        }

        internal Pose Get(long now,long inactive,bool idle,bool look)
        {
            Pose guide;
            bool steering=Steering(now,out guide);
            bool drowsy=idle && inactive>=SleepAfter && !dragging && !steering;
            if(Sleeping&&!drowsy){
                wakeStage=sleepStage; sleepStage=-1;
                wakeAt=idle&&!steering&&!dragging?now:-10000;
            }
            if(dragging){
                if(now-lastXAt<185 && now-dragAt>20)
                    return new Pose(direction,At(direction,(now-changedAt)%1060),-2);
                return new Pose(4,2,6+(int)(3*Math.Sin((now-dragAt)/188.0)));
            }
            long t=now-actionAt;
            if(action==11 && t<420){
                if(t<82) return new Pose(4,3,3);
                if(t<194) return new Pose(4,4,7);
                if(t<300) return new Pose(0,1,-1);
                return new Pose(0,0);
            }
            if(action!=0 && action<9 && t>=0 && t<1400 && (action!=7 || Aim<0)){
                int idx=At(action,t);
                if(idx>=0) return new Pose(action,idx,0,(action==3||action==4) && t<490 ? 1+(int)t/70 : 0);
            }
            if(steering){
                wakeAt=-10000;settledAt=now;lookAt=-10000;
                long blink=now%5200;
                if(idle && blink>=3860 && blink<4050)guide.Blink=blink<3900?1:blink<4000?2:3;
                if(idle)guide.Drift=(int)Math.Round(105*Math.Sin(now/930.0));
                return guide;
            }
            if(drowsy)return Doze(inactive-SleepAfter);
            long awake=now-wakeAt;
            if(idle&&awake>=0 && awake<330 && wakeStage>=1){
                settledAt=now;
                if(wakeStage>=3&&awake<80)return new Pose(5,3);
                if(wakeStage>=2&&awake<176)return new Pose(5,6);
                return new Pose(5,7);
            }
            if(look && now-lookAt<930) return new Pose(9+lookIndex/8,lookIndex%8);
            if(!idle) return new Pose(0,0);
            // The sprite owns the shape of every gesture. Only the gentle hover is procedural.
            long phase=(settledAt<0?now:now-settledAt+1220)%26000;
            int row=0;
            long at=phase%5200;
            if(phase>=10400 && phase<15600) row=6;
            if(phase>=20800) row=8;
            int f=At(row,at);
            int bob=(int)Math.Round(1.75*Math.Sin(now/930.0));
            return f<0?new Pose(0,0,bob):new Pose(row,f,bob);
        }
    }
}
