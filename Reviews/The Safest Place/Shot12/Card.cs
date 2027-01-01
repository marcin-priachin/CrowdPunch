using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Drawing.Imaging;
using static System.Math;

// Run from the project root. Only the hat version needs the Unity Hat 06 renders.
static class Card
{
    const string Src="Reviews/The Safest Place/Shot12/";
    const string Work="Library/SafestPlace/12/";
    const int W=1080,H=1920;
    static readonly Color Ink=Color.FromArgb(22,14,42);
    static double Sat(double t)=>Clamp(t,0,1);
    static double Ease(double t){t=Sat(t);return t*t*(3-2*t);}
    static double Mix(double x,double y,double t)=>x+(y-x)*Sat(t);
    static double Segment(double x,double a,double b)=>Ease((x-a)/(b-a));
    static int Channel(double x)=>(int)Clamp(x+.5,0,255);

    // Flat ink rays, a radial colour ramp, screen dots on a rotated grid and fine print grain.
    static unsafe Bitmap Burst(int frame,bool withHat)
    {
        // Rotate the ink beneath a stationary halftone screen. The landing gives
        // the rays a small push and sends a broad wave of light out from the logo.
        // Spread the same total turn evenly across the alternate card.
        double extraTurn=withHat?Segment(frame,40,69):frame/119d;
        double turn=(frame*.12+3*extraTurn)*PI/180;
        double waveRadius=250+20*(frame-40);
        double waveStrength=withHat?Segment(frame,40,46)*(1-Segment(frame,73,92)):0;
        var image=new Bitmap(W,H,PixelFormat.Format32bppArgb);
        var data=image.LockBits(new Rectangle(0,0,W,H),ImageLockMode.WriteOnly,image.PixelFormat);
        var rng=new Random(232);
        for(int y=0;y<H;y++)
        {
            int* row=(int*)((byte*)data.Scan0+y*data.Stride);
            for(int x=0;x<W;x++)
            {
                double u=x-535,v=y-870;
                double r=Sqrt(u*u*1.21+v*v);
                double a=Atan2(v,u)-turn;
                double t=a*21+.43*Sin(7*a+.7)+.25*Sin(13*a)+.19*Sin(a*3);
                double beam=Sat(.5+(Sin(t)-.05)*r/48);
                double thin=Sat(.5+(Cos(2*t+.7)-.84)*r/37)*.27;
                double mix=Segment(r,130,670)*(beam+thin);
                double d=Sat((r-90)/1060);
                double red=Mix(255,235,Segment(d,.43,1))-mix*24;
                double green=Mix(250,61,Segment(d,.06,.94))-mix*37;
                double blue=Mix(155,57,Segment(d,0,.53))-mix*24;
                double far=Segment(r,580,1190);
                red-=24*far;green-=12*far;
                double light=waveStrength*(1-Segment(Abs(r-waveRadius),0,330));
                red+=light*15;green+=light*33;blue+=light*18;
                double sx=(.8575*x+.5145*y)/16.5,sy=(.8575*y-.5145*x)/16.5;
                sx-=Round(sx);sy-=Round(sy);
                double spot=Segment(r,330,1050);
                double dot=Sat((.33*spot-Sqrt(sx*sx+sy*sy))*15+.5)*spot;
                double grain=(rng.NextDouble()+rng.NextDouble()-1)*6.5;
                int R=Channel(red-52*dot+grain),G=Channel(green-34*dot+grain),B=Channel(blue-14*dot+grain);
                row[x]=unchecked((int)0xff000000)|(R<<16)|(G<<8)|B;
            }
        }
        image.UnlockBits(data);
        return image;
    }
    static void Quality(Graphics g)
    {
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode=PixelOffsetMode.HighQuality;
    }
    static void Shadow(Graphics g,Image image,Rectangle rect,float alpha,int dx,int dy)
    {
        var cm=new ColorMatrix();
        cm.Matrix00=cm.Matrix11=cm.Matrix22=0;
        cm.Matrix40=.30f;cm.Matrix41=.04f;cm.Matrix42=.09f;cm.Matrix33=alpha;
        using var paint=new ImageAttributes();
        paint.SetColorMatrix(cm);
        rect.Offset(dx,dy);
        g.DrawImage(image,rect,0,0,image.Width,image.Height,GraphicsUnit.Pixel,paint);
    }
    static void Type(Graphics g,FontFamily font,string text,float left,float right,Color color)
    {
        using var path=new GraphicsPath();
        float pen=0;
        foreach(char ch in text)
        {
            if(ch==' '){pen+=21;continue;}
            using var glyph=new GraphicsPath();
            glyph.AddString(ch.ToString(),font,(int)FontStyle.Regular,120,new Point(0,0),StringFormat.GenericTypographic);
            using var shear=new Matrix(1,0,.118f,1,0,0);
            glyph.Transform(shear);
            var extent=glyph.GetBounds();
            using var place=new Matrix(1,0,-.118f,1,pen-extent.Left,0);
            glyph.Transform(place);
            path.AddPath(glyph,false);
            pen+=extent.Width+4;
        }
        var b=path.GetBounds();
        float sx=(right-left)/b.Width,sy=92/b.Height;
        using var tr=new Matrix(sx,0,0,sy,left-b.Left*sx,-48-b.Top*sy);
        path.Transform(tr);
        using var brush=new SolidBrush(color);
        g.FillPath(brush,path);
    }
    static void Banner(Graphics g)
    {
        using var fonts=new PrivateFontCollection();
        fonts.AddFontFile(Path.GetFullPath("Assets/CrowdPunch/UI/Bangers/Bangers-Regular.ttf"));
        using var face=fonts.Families.First();
        var state=g.Save();
        g.TranslateTransform(540,1314);
        g.RotateTransform(-5.3f);
        Point[] slab={new(-413,78),new(-387,-79),new(420,-79),new(389,78)};
        using var dark=new SolidBrush(Ink);
        using var edge=new SolidBrush(Color.FromArgb(210,69,26));
        g.FillPolygon(edge,slab.Select(p=>new Point(p.X+3,p.Y+14)).ToArray());
        g.FillPolygon(dark,slab);
        Type(g,face,"WISHLIST ON",-351,87,Color.FromArgb(255,250,231));
        Type(g,face,"STEAM",110,348,Color.FromArgb(255,221,68));
        g.Restore(state);
    }
    static Bitmap Title(int frame,bool withHat)
    {
        using var logo=new Bitmap(Src+"Crowd Punch.png");
        var plate=Burst(frame,withHat);
        using var g=Graphics.FromImage(plate); Quality(g);
        var rect=new Rectangle(-97,485,1280,720);
        Shadow(g,logo,rect,.38f,4,22);
        g.DrawImageUnscaled(logo,rect.Location);
        Banner(g);
        return plate;
    }
    static void Glint(Graphics g,float x,float y,float size)
    {
        if(size<1)return;
        var state=g.Save();
        g.TranslateTransform(x,y);g.RotateTransform(14);
        using var path=new GraphicsPath();
        float b=size*.74f,k=size*.08f;
        path.AddBezier(0,-size,k,-k,k,-k,b,0);
        path.AddBezier(b,0,k,k,k,k,0,size);
        path.AddBezier(0,size,-k,k,-k,k,-b,0);
        path.AddBezier(-b,0,-k,-k,-k,-k,0,-size);
        using var pen=new Pen(Color.FromArgb(254,182,32),3){LineJoin=LineJoin.Round};
        g.DrawPath(pen,path);g.FillPath(Brushes.White,path);g.Restore(state);
    }
    static void DrawHat(Bitmap pic,int f)
    {
        if(f<7)return;
        using var g=Graphics.FromImage(pic);
        Quality(g);
        using var hat=new Bitmap(Work+"hat/"+Min(65,f).ToString("000")+".png");
        double t=Sat((f-7)/33d);
        double x=Mix(392,196,t)+9*Sin(t*2*PI);
        double y=Mix(-187,508,.13*t+.87*t*t);
        if(f>40)
        {
            double h=Sat((f-40)/14d),j=Sat((f-54)/8d);
            y+=-72*4*h*(1-h)-13*4*j*(1-j);
            x+=-11*Sin(PI*h)+3*Sin(PI*j);
        }
        var box=new Rectangle((int)Round(x-261),(int)Round(y-261),522,522);
        Shadow(g,hat,box,(float)(.43*Segment(y,376,508)),3,14);
        g.DrawImage(hat,box);
        Glint(g,213,495,(float)(36*Sin(PI*Sat((f-56)/15d))));
    }
    static void Main(string[] args)
    {
        bool withHat=!args.Contains("--no-hat");
        args=args.Where(arg=>arg!="--no-hat").ToArray();
        string folder=Work+(withHat?"frames":"no-hat/frames");
        Directory.CreateDirectory(folder);
        var frames=args.Length==0?Enumerable.Range(0,120):args.Select(int.Parse);
        Parallel.ForEach(frames,new ParallelOptions{MaxDegreeOfParallelism=6},f=>
        {
            using var pic=Title(f,withHat);
            if(withHat) DrawHat(pic,f);
            pic.Save(Path.Combine(folder,f.ToString("000")+".png"),ImageFormat.Png);
        });
    }
}
