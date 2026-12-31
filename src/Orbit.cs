using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace Yuetuan
{
    // These anchors are in the pet's original 192 x 208 frame coordinates. Each
    // frame has its own tilt and lift. Zero for the little bead means it is hidden.
    internal sealed class Orbit : IDisposable
    {
        static readonly int[][] Anchors={
            new[]{124,92,33,93, 124,88,34,88, 124,89,33,90, 124,89,34,90, 124,92,34,93, 124,92,33,93},
            new[]{135,112,43,103, 135,87,46,83, 134,111,43,103, 133,83,43,77, 135,112,44,105, 132,84,42,78, 134,112,43,106, 132,84,44,77},
            new[]{114,117,39,111, 120,85,47,83, 118,112,44,107, 119,83,46,78, 117,119,44,114, 120,84,47,80, 117,118,43,113, 121,83,47,79},
            new[]{123,95,32,99, 123,93,33,98, 124,93,36,94, 123,96,33,100},
            new[]{121,111,39,113, 121,88,40,90, 121,66,41,68, 121,89,39,90, 121,111,40,113},
            new[]{127,89,39,86, 126,95,43,90, 125,94,44,90, 126,103,0,0, 126,107,0,0, 125,107,0,0, 125,95,45,92, 126,89,39,86},
            new[]{121,99,28,105, 120,106,27,117, 120,86,27,101, 121,80,28,93, 121,99,28,106, 122,100,27,106},
            new[]{126,90,32,92, 125,96,31,102, 124,98,32,106, 124,95,31,100, 125,90,31,92, 125,91,30,92},
            new[]{125,87,34,87, 122,87,34,88, 111,103,26,114, 112,103,27,114, 120,86,31,88, 124,87,34,88},
            new[]{116,91,0,0, 116,92,0,0, 115,92,0,0, 116,93,0,0, 116,94,0,0, 117,96,0,0, 118,98,0,0, 120,101,0,0},
            new[]{116,92,0,0, 116,92,0,0, 117,92,0,0, 115,91,0,0, 115,91,0,0, 113,92,0,0, 114,90,0,0, 113,91,0,0}
        };
        internal const int Period=4480;
        internal static int Time(long ms){return 1+(int)(ms%Period)/32;}
        const double Pi=Math.PI;
        struct Track
        {
            readonly float left,top,w,tilt,depth;
            internal Track(float x,float y,float right,float ry,float height)
            { left=x;top=y;w=right-x;tilt=ry-y;depth=height; }
            internal PointF At(double t)
            {
                double u=.5+.5*Math.Cos(t);
                return new PointF((float)(left+w*u),(float)(top+tilt*u+depth*Math.Sin(t)));
            }
            internal void Trace(Graphics g,double start,double length,int opacity,float width)
            {
                int n=1+(int)(Math.Abs(length)*18);
                var points=new PointF[n+1];
                for(int i=0;i<=n;i++)points[i]=At(start+length*i/n);
                using(var line=new Pen(Color.FromArgb(opacity,255,201,255),width)){
                    line.StartCap=line.EndCap=LineCap.Round;g.DrawLines(line,points);
                }
            }
        }
        readonly Bitmap layer;
        readonly Track blue,mint;
        readonly bool missing;
        // Reconstruct the short section of brim under the fixed pearl from both
        // sides along its tangent. Only the in-memory animation layer is changed.
        static void Brim(Bitmap source,Bitmap layer,int cx,int cy,float slope)
        {
            const int span=8;
            for(int dx=-7;dx<=7;dx++)for(int dy=-7;dy<=7;dy++){
                double distance=Math.Sqrt((dx+.5)*(dx+.5)+(dy+.5)*(dy+.5));
                if(distance>=7.6)continue;
                int x=cx+dx,y=cy+dy;
                Color a=source.GetPixel(cx-span,(int)Math.Round(y-(dx+span)*slope));
                Color b=source.GetPixel(cx+span,(int)Math.Round(y+(span-dx)*slope));
                double weight=(span+dx)/(2.0*span);
                Color c=source.GetPixel(x,y);
                double f=Math.Min(1,(7.6-distance)/1.1),p=f*(1-weight),q=f*weight;
                layer.SetPixel(x,y,Color.FromArgb((int)(a.A*p+b.A*q+c.A*(1-f)),
                    (int)(a.R*p+b.R*q+c.R*(1-f)),(int)(a.G*p+b.G*q+c.G*(1-f)),(int)(a.B*p+b.B*q+c.B*(1-f))));
            }
        }
        internal Orbit(Bitmap art,int r,int col)
        {
            var data=Anchors[r];int i=col*4,x=data[i],y=data[i+1],sx=data[i+2],sy=data[i+3];
            missing=r>=9;
            bool low=r==1||r==2;
            bool steep=r==6||(r==8&&(col==2||col==3));
            float k=r==2?.89f:r==4?.93f:missing?.92f:1f;
            float rise=low?20:steep?39:33;
            float offset=r==2?7:r==6?-6:r==8&&steep?9:0;
            blue=new Track(x-103*k+offset,y+rise*k,x+33*k+(r==2?8:0),y-(r==2?21:low?25:31)*k,(low?14:16.2f)*k);
            float left=sx==0?x-94*k:sx-4;
            float ly=sy==0?y-5:sy-5;
            mint=new Track(left,ly,Math.Min(186,x+53*k),y+(low?26:steep?19:21)*k,15*k);
            layer=art.Clone(new Rectangle(0,0,192,208),PixelFormat.Format32bppPArgb);
            Brim(art,layer,x,y,low?-.45f:steep?-.73f:-.62f);
            if(sx!=0){
                using(var g=Graphics.FromImage(layer)){
                    Draw.Configure(g);g.CompositingMode=CompositingMode.SourceCopy;
                    g.FillEllipse(Brushes.Transparent,sx-4.4f,sy-4.4f,8.8f,8.8f);
                    g.CompositingMode=CompositingMode.SourceOver;
                    mint.Trace(g,Pi-.58,.59,248,1.95f);
                }
            }
            for(int j=0;j<blueBehind.Length;j++){
                double t,u;Phase(j,out t,out u);
                blueBehind[j]=Occluded(blue,t,7);mintBehind[j]=Occluded(mint,u,5);
            }
        }
        // Draw the far side underneath the hat, but over the pale line in clear air.
        // Precompute occlusion once, so a running animation never samples the display.
        readonly bool[] blueBehind=new bool[Period/32],mintBehind=new bool[Period/32];
        bool Occluded(Track route,double angle,int radius)
        {
            if(Math.Sin(angle)>=0)return false;
            PointF p=route.At(angle);
            for(int x=(int)p.X-radius;x<=p.X+radius;x+=3)
            for(int y=(int)p.Y-radius;y<=p.Y+radius;y+=3){
                if(x<0||x>=192||y<0||y>=208)continue;
                var pixel=layer.GetPixel(x,y);
                if(pixel.A>165&&(pixel.R<180||pixel.G<135||pixel.B<205))return true;
            }
            return false;
        }
        static void Phase(int index,out double t,out double u)
        {
            double theta=index*32*2*Pi/Period;
            t=theta+1.04;u=t+Pi+.44+.28*Math.Sin(theta+.4);
        }
        static void Pearl(Graphics g,Track route,double angle,bool large)
        {
            double z=Math.Sin(angle);
            PointF p=route.At(angle);
            float radius=(large?6.9f:5.1f)*(float)(.94+.16*z);
            var state=g.Save();
            Color edge=Draw.Rgb(large?0x544CA3:0x3975A5);
            Color sky=Draw.Rgb(large?0x9DCCFF:0x90FFEF);
            Color baseColor=Draw.Rgb(large?0x7469E4:0x2AA8D5);
            for(int i=1;i<=3;i++){
                PointF glitter=route.At(angle-.11-i*.053);
                float dot=1.55f-i*.27f;
                using(var brush=new SolidBrush(Color.FromArgb(211-i*39,sky)))
                    g.FillEllipse(brush,glitter.X-dot,glitter.Y-dot,2*dot,2*dot);
            }
            g.TranslateTransform(p.X,p.Y);g.ScaleTransform(radius,radius);
            using(var glow=new SolidBrush(Color.FromArgb(48,sky)))g.FillEllipse(glow,-1.30f,-1.30f,2.60f,2.60f);
            using(var body=new LinearGradientBrush(new PointF(.49f,-.93f),new PointF(-.59f,.98f),Color.White,baseColor)){
                body.InterpolationColors=new ColorBlend {Positions=new[]{0f,.38f,.78f,1f},
                    Colors=new[]{Draw.Rgb(0xF0FFFF),sky,baseColor,edge}};
                g.FillEllipse(body,-1,-1,2,2);
            }
            using(var rim=new Pen(Color.FromArgb(181,edge),.135f))g.DrawEllipse(rim,-1,-1,2,2);
            using(var rim=new Pen(Color.FromArgb(198,255,255,255),.1f))g.DrawArc(rim,-.9f,-.9f,1.8f,1.8f,191,128);
            g.FillEllipse(Brushes.White,.07f,-.69f,.5f,.43f);
            using(var spot=new SolidBrush(Color.FromArgb(184,255,255,255)))g.FillEllipse(spot,-.35f,-.51f,.23f,.23f);
            g.Restore(state);
        }
        internal void Render(Graphics g,Pose pose,RectangleF dest,Expression expression)
        {
            double t,u;int index=pose.OrbitTick-1;
            Phase(index,out t,out u);
            var state=g.Save();
            g.TranslateTransform(dest.Left,dest.Top);g.ScaleTransform(dest.Width/192,dest.Height/208);
            if(missing){blue.Trace(g,Pi,Pi,216,1.8f);mint.Trace(g,Pi,Pi,208,1.7f);}
            if(blueBehind[index])Pearl(g,blue,t,true);
            if(mintBehind[index])Pearl(g,mint,u,false);
            g.DrawImage(layer,new RectangleF(0,0,192,208));
            if(expression!=null)expression.DrawFace(g,pose);
            if(missing){blue.Trace(g,0,Pi,161,1.35f);mint.Trace(g,0,Pi,164,1.35f);}
            if(!blueBehind[index])Pearl(g,blue,t,true);
            if(!mintBehind[index])Pearl(g,mint,u,false);
            g.Restore(state);
        }
        public void Dispose(){layer.Dispose();}
    }
}
