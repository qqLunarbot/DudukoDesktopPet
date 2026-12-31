using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace Yuetuan
{
    // Keep the original forward-facing head. The eye, blinks and mouth below
    // come from the pet's own idle cells and move independently of the hat.
    internal sealed class Expression:IDisposable
    {
        internal readonly Bitmap Head;
        internal readonly Orbit Rings;
        readonly Bitmap[] eyes=new Bitmap[4];
        readonly Bitmap mouth;
        static Color Tone(Bitmap b,int left,int right,int x,int y)
        {
            Color a=b.GetPixel(left,y),c=b.GetPixel(right,y);
            double t=(x-left)/(double)(right-left);
            return Color.FromArgb((int)(a.R+(c.R-a.R)*t),(int)(a.G+(c.G-a.G)*t),(int)(a.B+(c.B-a.B)*t));
        }
        void Separate(Bitmap b,int x,int y,int w,int h)
        {
            for(int i=0;i<w;i++)for(int j=0;j<h;j++){
                Color color=Tone(b,x,x+w-1,x+i,y+j);
                if(b.GetPixel(x+i,y+j).R<color.R-6)Head.SetPixel(x+i,y+j,color);
            }
        }
        static Bitmap Mark(Bitmap source,int x,int y,int w,int h,int rgb)
        {
            var glyph=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
            Color ink=Draw.Rgb(rgb);
            for(int i=0;i<w;i++)for(int j=0;j<h;j++){
                Color paper=Tone(source,x,x+w-1,x+i,y+j);
                Color color=source.GetPixel(x+i,y+j);
                int alpha=Math.Min(255,Math.Max(0,(paper.R-color.R)*255/Math.Max(1,paper.R-ink.R)));
                if(alpha>14)glyph.SetPixel(i,j,alpha>237?color:Color.FromArgb(alpha,ink));
            }
            return glyph;
        }
        internal Expression(Art art)
        {
            Bitmap neutral=art.Frame(0,0);
            Head=neutral.Clone(new Rectangle(0,0,192,208),PixelFormat.Format32bppPArgb);
            Separate(neutral,107,124,16,16);
            Separate(neutral,92,135,14,9);
            Rings=new Orbit(Head,0,0);
            mouth=Mark(neutral,92,135,14,9,0x694235);
            eyes[0]=Mark(neutral,106,124,18,16,0x3B241F);
            for(int i=1;i<4;i++)eyes[i]=Mark(art.Frame(0,1+i),106,124+(i==3?1:0),18,16,0x412820);
        }
        internal void DrawFace(Graphics g,Pose p)
        {
            g.DrawImage(mouth,new RectangleF(92+p.GazeX*.017f,135+p.GazeY*.012f,14,9));
            g.DrawImage(eyes[p.Blink],new RectangleF(106+p.GazeX*.040f,124+p.GazeY*.025f,18,16));
        }
        public void Dispose(){Rings.Dispose();Head.Dispose();mouth.Dispose();foreach(var b in eyes)b.Dispose();}
    }

    internal static class Dream
    {
        static void Letter(Graphics g,float x,float y,float size,float tilt,int alpha)
        {
            var saved=g.Save();
            g.TranslateTransform(x,y);g.RotateTransform(tilt);g.ScaleTransform(size,size);
            var points=new[]{new PointF(-.40f,-.45f),new PointF(.39f,-.45f),
                new PointF(-.39f,.42f),new PointF(.43f,.42f)};
            using(var outline=new Pen(Color.FromArgb(alpha*4/5,68,64,143),.46f))
            using(var fill=new Pen(Color.FromArgb(alpha,244,239,255),.25f)){
                outline.StartCap=outline.EndCap=fill.StartCap=fill.EndCap=LineCap.Round;
                outline.LineJoin=fill.LineJoin=LineJoin.Round;
                g.DrawLines(outline,points);g.DrawLines(fill,points);
            }
            g.Restore(saved);
        }
        internal static void DrawRest(Graphics g,float center,int tick)
        {
            int elapsed=(tick-1)*40;
            for(int i=0;i<3;i++){
                double t=(elapsed-i*760)/2700.0;
                if(t<=0||t>=1)continue;
                float fade=(float)Math.Min(1,Math.Min(t*5,(1-t)*3.9));
                float x=center+11+(float)(t*45+Math.Sin(t*6.28)*1.5);
                float y=63-49*(float)t;
                float size=6.3f+5.2f*(float)t;
                Letter(g,x,y,size,-14+12*(float)Math.Sin(t*6.28),(int)(248*fade));
            }
            float light=(float)Math.Sin(Math.PI*elapsed/Motion.BreathPeriod);
            if(light>.05f)Draw.Spark(g,center+8,35,2.6f*light,(int)(190*light));
        }
    }
}
