using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;

namespace Yuetuan
{
    internal static class Draw
    {
        internal static Color Rgb(int hex){return Color.FromArgb(255,(hex>>16)&255,(hex>>8)&255,hex&255);}
        internal static GraphicsPath Round(RectangleF rect,float r)
        {
            var path=new GraphicsPath();
            float d=2*r;
            path.AddArc(rect.X,rect.Y,d,d,180,90);
            path.AddArc(rect.Right-d,rect.Y,d,d,270,90);
            path.AddArc(rect.Right-d,rect.Bottom-d,d,d,0,90);
            path.AddArc(rect.X,rect.Bottom-d,d,d,90,90);
            path.CloseFigure();
            return path;
        }
        internal static void Box(Graphics g,RectangleF rect,float r, Color color)
        {
            using(var path=Round(rect,r))using(var b=new SolidBrush(color))g.FillPath(b,path);
        }
        internal static void Label(Graphics g, string label,Font font, RectangleF rect, Color color, bool center=true)
        {
            using(var b=new SolidBrush(color))
            using(var fmt=new StringFormat{Alignment=center?StringAlignment.Center:StringAlignment.Near,
                     LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap}){
                g.DrawString(label,font,b,rect,fmt);
            }
        }
        internal static void Configure(Graphics g)
        {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.PixelOffsetMode=PixelOffsetMode.HighQuality;
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            g.CompositingQuality=CompositingQuality.HighQuality;
        }
        internal static void Spark(Graphics g,float x,float y,float r,int alpha)
        {
            PointF[] points={new PointF(x,y-r*1.27f),new PointF(x+r*.27f,y-r*.3f),
              new PointF(x+r,y),new PointF(x+r*.27f,y+r*.3f),new PointF(x,y+r*1.27f),
              new PointF(x-r*.27f,y+r*.3f),new PointF(x-r,y),new PointF(x-r*.27f,y-r*.3f)};
            using(var b=new SolidBrush(Color.FromArgb(alpha,255,216,108)))
            using(var p=new Pen(Color.FromArgb(alpha,255,248,204),1.15f)){
                g.FillPolygon(b,points);g.DrawPolygon(p,points);
            }
        }
    }

    internal sealed class Art: IDisposable
    {
        readonly Bitmap sheet;
        Expression expression;
        readonly Font main=new Font("Segoe UI",13.6f,FontStyle.Bold,GraphicsUnit.Pixel);
        readonly Font narrow=new Font("Segoe UI",11.7f,FontStyle.Bold,GraphicsUnit.Pixel);
        readonly Font symbol=new Font("Segoe UI Symbol",15f,FontStyle.Regular,GraphicsUnit.Pixel);
        readonly Orbit[,] rings=new Orbit[11,8];
        readonly Bitmap[,] cache=new Bitmap[11,8];
        internal Art()
        {
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Yuetuan.png"))
            using(var src=new Bitmap(stream)){
                if(src.Width!=1536||src.Height!=2288) throw new InvalidOperationException("图集尺寸异常");
                sheet=src.Clone(new Rectangle(0,0,1536,2288),PixelFormat.Format32bppPArgb);
            }
        }
        internal Bitmap Frame(int row,int col)
        {
            if(cache[row,col]==null) cache[row,col]=sheet.Clone(new Rectangle(col*192,row*208,192,208),PixelFormat.Format32bppPArgb);
            return cache[row,col];
        }
        internal void Sprite(Graphics g, Pose pose,float mid)
        {
            int r=pose.Row,c=pose.Col;
            bool gazing=r==0&&c==0&&(pose.GazeX!=0||pose.GazeY!=0||pose.Blink!=0);
            if(gazing&&expression==null)expression=new Expression(this);
            var state=g.Save();
            if(pose.LeanX!=0 || pose.LeanY!=0 || pose.Dream!=0){
                g.TranslateTransform(mid+.009f*pose.LeanX,127+.016f*pose.LeanY);
                g.RotateTransform(.020f*pose.LeanX+.004f*pose.Drift*(pose.Dream>0?1:0));
                g.TranslateTransform(-mid,-127);
            }
            var dest=new RectangleF(mid-78,5+pose.Float+pose.Drift*.01f,156,169);
            if(pose.OrbitTick==0){
                g.DrawImage(gazing?expression.Head:Frame(r,c),dest);
                if(gazing){
                    g.TranslateTransform(dest.X,dest.Y);g.ScaleTransform(156f/192f,169f/208f);
                    expression.DrawFace(g,pose);
                }
            }else {
                if(!gazing&&rings[r,c]==null)rings[r,c]=new Orbit(Frame(r,c),r,c);
                (gazing?expression.Rings:rings[r,c]).Render(g,pose,dest,gazing?expression:null);
            }
            g.Restore(state);
            if(pose.Dream!=0)Dream.DrawRest(g,mid,pose.Dream);
            if(pose.Light!=0){
                float t=pose.Light/8f;
                int a=(int)(255*Math.Sin(t*Math.PI));
                Draw.Spark(g,mid+51+15*t,47-27*t,6.5f,a);
                Draw.Spark(g,mid+37+10*t,27-18*t,3.8f,a);
                Draw.Spark(g,mid-47-18*t,55-17*t,4,a);
            }
        }
        // The hat can move at 31 fps while the keys remain unchanged. Reuse the
        // separate keyboard surface at device resolution until a transition occurs.
        Bitmap strip;
        Layout stripLayout;
        long stripRevision;
        float stripZoom;
        internal void KeyboardStrip(Graphics g,Layout layout,LiveKeys lights,float zoom)
        {
            int y=Math.Max(0,(int)Math.Floor(Layout.Foot*zoom)-2);
            int width=(int)Math.Ceiling(layout.Width*zoom),height=(int)Math.Ceiling(layout.Height*zoom)-y;
            if(strip==null||strip.Width!=width||strip.Height!=height){
                if(strip!=null)strip.Dispose();
                strip=new Bitmap(width,height,PixelFormat.Format32bppPArgb);
                stripLayout=null;
            }
            if(stripLayout!=layout||stripRevision!=lights.Revision||stripZoom!=zoom){
                using(var canvas=Graphics.FromImage(strip)){
                    canvas.Clear(Color.Transparent);Draw.Configure(canvas);
                    canvas.TranslateTransform(0,-y);canvas.ScaleTransform(zoom,zoom);
                    layout.PaintKeys(canvas,this,lights);
                }
                stripLayout=layout;stripRevision=lights.Revision;stripZoom=zoom;
            }
            var state=g.Save();
            g.ResetTransform();g.DrawImageUnscaled(strip,0,y);
            g.Restore(state);
        }
        internal void Cap(Graphics g,Key key,float x,float y,float width,CapColors colors,bool lit)
        {
            bool arrow=key.Label=="←"||key.Label=="↑"||key.Label=="↓"||key.Label=="→"||key.Label=="⌫";
            var rect=new RectangleF(x+.5f,y+.5f+(lit?2:0),width-1,23);
            Draw.Box(g,new RectangleF(x-.25f,y+1,width+.5f,26.1f),6.7f,Color.FromArgb(42,7,9,28));
            Draw.Box(g,new RectangleF(x,y,width,26.5f),6.5f,colors.Side);
            using(var path=Draw.Round(rect,6))
            using(var fill=new LinearGradientBrush(rect,colors.High,colors.Low,90f))
            using(var line=new Pen(Color.FromArgb(115,255,255,255),1)){
                g.FillPath(fill,path);g.DrawPath(line,path);
            }
            var font=arrow?symbol:(key.Label.Length<=2?main:narrow);
            rect.Y-=arrow?1.0f:.5f;
            Draw.Label(g,key.Label,font,rect,colors.Label);
        }
        public void Dispose()
        {
            if(expression!=null)expression.Dispose();
            if(strip!=null)strip.Dispose();
            sheet.Dispose(); main.Dispose();narrow.Dispose();symbol.Dispose();
            foreach(Orbit ring in rings) if(ring!=null) ring.Dispose();
            foreach(Bitmap frame in cache) if(frame!=null) frame.Dispose();
        }
    }

    internal sealed class Layout
    {
        internal const int AnchorY=86, Foot=169;
        internal readonly List<Key> Mapped;
        readonly List<List<Key>> lines;
        readonly float factor;
        internal readonly int Width, Height;
        internal readonly bool OnlyHeld;
        readonly CapColors[,] paints=new CapColors[256,2];
        static int CapWidth(Key key)
        {
            if(key.Name=="Space")return 62;
            if(key.Name=="Back")return 37;
            if(key.Label.Length==1)return 28;
            return Math.Max(32,key.Label.Length*7+11);
        }
        static int Span(List<Key> row){return row.Sum(k=>CapWidth(k)+4)-4;}
        static List<List<Key>> Organize(List<Key> keys)
        {
            var result=new List<List<Key>>();
            if(keys.Count==0) return result;
            if(keys.Count>19 || (keys.Any(k=>k.Line>=6) && keys.Any(k=>k.Line<6))){
                var line=new List<Key>(); int count=0;
                foreach(Key key in keys){
                    int w=CapWidth(key)+4;
                    if(count+w>315) {result.Add(line);line=new List<Key>();count=0;}
                    line.Add(key);count+=w;
                }
                if(line.Count>0)result.Add(line);
                return result;
            }
            foreach(var group in keys.GroupBy(k=>k.Name=="Shift"?5:(k.Name=="Up"?4:k.Line)).OrderBy(group=>group.Key))
                result.Add(group.OrderBy(k=>k.Name=="Shift"?-1:0).ToList());
            return result;
        }
        internal Layout(Options options)
        {
            OnlyHeld=options.OnlyHeld;
            Mapped=options.KeysOn ? options.Selected() : new List<Key>();
            foreach(var k in Mapped){
                paints[k.Virtual,0]=options.ResolveTint(k,false);
                paints[k.Virtual,1]=options.ResolveTint(k,true);
            }
            lines=Organize(Mapped);
            int longest=lines.Count==0 ? 0:lines.Max(row=>Span(row));
            factor=Math.Min(1f,300f/Math.Max(longest,1));
            Width=Math.Max(170,(int)Math.Ceiling(longest*factor)+10);
            if(Width%2!=0) Width++;
            Height=Foot+5+(int)Math.Ceiling(lines.Count*30*factor);
        }

        internal void Paint(Graphics g,Art art,Pose pose,LiveKeys lights,float deviceZoom=0)
        {
            Draw.Configure(g);
            art.Sprite(g,pose,Width/2f);
            if(lines.Count==0 || (OnlyHeld && lights.Count==0))return;
            if(deviceZoom>0)art.KeyboardStrip(g,this,lights,deviceZoom);
            else PaintKeys(g,art,lights);
        }
        internal void PaintKeys(Graphics g,Art art,LiveKeys lights)
        {
            var rows=OnlyHeld?Organize(Mapped.Where(k=>lights.Lit(k)).ToList()):lines;
            float y=0;
            var save=g.Save();
            g.TranslateTransform(Width/2f,Foot);
            float scale=factor;
            if(OnlyHeld){
                scale=Math.Min(scale, (Width-8f)/Math.Max(1,rows.Max(line=>Span(line))));
                scale=Math.Min(scale,(Height-Foot-3f)/(30*Math.Max(1,rows.Count)));
            }
            g.ScaleTransform(scale,scale);
            foreach(var line in rows){
                float x=-Span(line)/2f;
                foreach(Key k in line){
                    int width=CapWidth(k);
                    bool lit=lights.Lit(k);
                    art.Cap(g,k,x,y,width,paints[k.Virtual,lit?1:0],lit);
                    x+=width+4;
                }
                y+=30;
            }
            g.Restore(save);
        }
    }
}
