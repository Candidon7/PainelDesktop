using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

// Tema em relevo (opcional): placa única, blocos saltados e leituras afundadas.
// Com Settings.Relevo = 0 nada daqui é usado e o painel fica como sempre foi.
internal sealed record Relief(Color Base,Color Light,Color Dark,Color Ink,Color Muted,Color Accent){
    // Só alguns temas usam: placa de outra cor que os blocos, e um brilho colorido no lugar da sombra.
    public Color? Board{get;init;} public Color? Glow{get;init;}
    static readonly Color orange=Color.FromArgb(242,106,60);
    static readonly Relief clear=new(Color.FromArgb(231,234,240),Color.FromArgb(255,255,255,255),
        Color.FromArgb(185,158,170,192),Color.FromArgb(43,47,56),Color.FromArgb(106,114,132),orange);
    static readonly Relief night=new(Color.FromArgb(39,43,52),Color.FromArgb(150,82,92,110),
        Color.FromArgb(210,10,12,16),Color.FromArgb(232,235,241),Color.FromArgb(146,154,172),orange);
    static readonly Relief graphite=new(Color.FromArgb(32,35,36),Color.FromArgb(135,80,88,86),
        Color.FromArgb(220,3,5,5),Color.FromArgb(236,240,240),Color.FromArgb(142,150,152),Color.FromArgb(118,185,0));
    static readonly Relief amber=new(Color.FromArgb(26,26,28),Color.FromArgb(135,76,76,82),
        Color.FromArgb(225,0,0,0),Color.FromArgb(242,242,242),Color.FromArgb(148,148,154),Color.FromArgb(245,224,24));
    static readonly Relief crimson=new(Color.FromArgb(29,27,28),Color.FromArgb(135,84,76,78),
        Color.FromArgb(225,4,2,2),Color.FromArgb(242,240,240),Color.FromArgb(152,146,148),Color.FromArgb(237,40,46));
    // O claro, um pouco mais acinzentado.
    static readonly Relief gray=clear with{Base=Color.FromArgb(221,224,230),Dark=Color.FromArgb(190,147,158,178),Muted=Color.FromArgb(96,104,122)};
    static readonly Relief blue=new(Color.FromArgb(26,30,36),Color.FromArgb(135,74,86,102),
        Color.FromArgb(225,0,2,6),Color.FromArgb(238,242,248),Color.FromArgb(144,154,170),Color.FromArgb(0,184,248));
    static readonly Relief purple=new(Color.FromArgb(31,28,37),Color.FromArgb(135,88,76,106),
        Color.FromArgb(225,4,0,8),Color.FromArgb(242,238,248),Color.FromArgb(154,146,170),Color.FromArgb(172,104,255));
    static readonly Relief sand=new(Color.FromArgb(238,230,218),Color.FromArgb(255,255,253,248),
        Color.FromArgb(185,178,158,134),Color.FromArgb(62,50,40),Color.FromArgb(138,122,106),Color.FromArgb(196,94,54));
    static readonly Relief red=new(Color.FromArgb(214,24,38),Color.FromArgb(150,255,120,120),Color.FromArgb(215,110,0,12),
        Color.White,Color.FromArgb(255,206,208),Color.White);
    static readonly Relief whiteBlue=new(Color.FromArgb(242,245,250),Color.FromArgb(255,255,255,255),Color.FromArgb(165,130,160,205),
        Color.FromArgb(12,30,72),Color.FromArgb(86,104,146),Color.FromArgb(0,102,230)){Glow=Color.FromArgb(200,0,112,255)};
    static readonly Relief blueWhite=whiteBlue with{Light=Color.FromArgb(70,255,255,255),Dark=Color.FromArgb(150,0,24,82),Board=Color.FromArgb(0,86,200),Glow=null};
    static readonly Relief water=new(Color.FromArgb(134,206,210),Color.FromArgb(215,214,248,248),Color.FromArgb(175,56,132,144),
        Color.FromArgb(5,44,54),Color.FromArgb(34,88,98),Color.FromArgb(0,98,118));
    internal static Relief? Of(Settings s)=>s.Relevo switch{1=>clear,2=>night,3=>graphite,4=>amber,5=>crimson,6 or 7=>gray,8=>blue,9=>purple,10=>sand,11=>red,12=>whiteBlue,13=>blueWhite,14=>water,_=>null};

    // As sombras são calculadas ponto a ponto, então ficam guardadas por tamanho.
    static readonly Dictionary<(int W,int H,int Radius,int Dx,int Dy,int Blur,int Color,bool Inner),Bitmap> cache=[];
    const float Detail=2;

    static double Sdf(double x,double y,double halfW,double halfH,double radius){
        double qx=Math.Abs(x)-(halfW-radius),qy=Math.Abs(y)-(halfH-radius);
        double ox=Math.Max(qx,0),oy=Math.Max(qy,0);
        return Math.Sqrt(ox*ox+oy*oy)+Math.Min(Math.Max(qx,qy),0)-radius;
    }
    static double Smooth(double v){v=Math.Clamp(v,0,1);return v*v*(3-2*v);}

    static void Shade(Graphics g,RectangleF box,float radius,float dx,float dy,float blur,Color color,bool inner){
        radius=Math.Min(radius,Math.Min(box.Width,box.Height)/2);
        float pad=MathF.Ceiling(blur+Math.Max(Math.Abs(dx),Math.Abs(dy)));
        int w=(int)Math.Ceiling(box.Width*Detail),h=(int)Math.Ceiling(box.Height*Detail);
        var key=(w,h,(int)(radius*Detail),(int)(dx*Detail),(int)(dy*Detail),(int)(blur*Detail),color.ToArgb(),inner);
        if(!cache.TryGetValue(key,out var image)){
            if(cache.Count>=96){foreach(var old in cache.Values)old.Dispose();cache.Clear();}
            cache[key]=image=Create(w,h,key.Item3,key.Item4,key.Item5,Math.Max(1,key.Item6),(int)(pad*Detail),color,inner);
        }
        g.DrawImage(image,box.X-pad,box.Y-pad,image.Width/Detail,image.Height/Detail);
    }
    static Bitmap Create(int w,int h,int radius,int dx,int dy,int blur,int pad,Color color,bool inner){
        var bitmap=new Bitmap(w+2*pad,h+2*pad,PixelFormat.Format32bppPArgb);
        var bits=bitmap.LockBits(new Rectangle(0,0,bitmap.Width,bitmap.Height),ImageLockMode.WriteOnly,bitmap.PixelFormat);
        try{
            var data=new byte[bitmap.Height*bits.Stride];
            double halfW=w/2.0,halfH=h/2.0;
            for(int y=0;y<bitmap.Height;y++)for(int x=0;x<bitmap.Width;x++){
                double px=x+.5-pad-halfW,py=y+.5-pad-halfH,strength;
                if(inner){
                    double mask=Math.Clamp(.5-Sdf(px,py,halfW,halfH,radius),0,1);
                    if(mask<=0)continue;
                    strength=mask*Smooth(.5+Sdf(px-dx,py-dy,halfW,halfH,radius)/blur);
                }else strength=Smooth(.5-Sdf(px-dx,py-dy,halfW,halfH,radius)/blur);
                int alpha=(int)(strength*color.A),o=y*bits.Stride+x*4;
                data[o]=(byte)(color.B*alpha/255);data[o+1]=(byte)(color.G*alpha/255);
                data[o+2]=(byte)(color.R*alpha/255);data[o+3]=(byte)alpha;
            }
            Marshal.Copy(data,0,bits.Scan0,data.Length);
        }finally{bitmap.UnlockBits(bits);}
        return bitmap;
    }

    internal static GraphicsPath Round(RectangleF r,float radius){
        var path=new GraphicsPath();
        float size=Math.Max(.1f,Math.Min(radius*2,Math.Min(r.Width,r.Height)));
        path.AddArc(r.Left,r.Top,size,size,180,90);path.AddArc(r.Right-size,r.Top,size,size,270,90);
        path.AddArc(r.Right-size,r.Bottom-size,size,size,0,90);path.AddArc(r.Left,r.Bottom-size,size,size,90,90);
        path.CloseFigure();return path;
    }
    static Color Mix(Color a,Color b,double t)=>Color.FromArgb((int)(a.R+(b.R-a.R)*t),(int)(a.G+(b.G-a.G)*t),(int)(a.B+(b.B-a.B)*t));
    internal Color Sunken=>Mix(Base,Dark,.06);

    // Placa de fundo: uma sombra macia por fora e a cor cheia.
    internal void Plate(Graphics g,RectangleF box,float radius,float spread=18){
        Shade(g,box,radius,0,Glow==null?5:2,spread,Glow??Color.FromArgb(120,0,0,0),false);
        using var path=Round(box,radius);using var fill=new SolidBrush(Board??Base);g.FillPath(fill,path);
    }
    internal void Raised(Graphics g,RectangleF box,float radius,float depth=2.5f){
        Shade(g,box,radius,-depth,-depth,depth*2.6f,Light,false);
        Shade(g,box,radius,depth,depth,depth*2.6f,Dark,false);
        using var path=Round(box,radius);
        using var fill=new LinearGradientBrush(RectangleF.Inflate(box,1,1),Mix(Base,Light,.22),Mix(Base,Dark,.07),45f);
        g.FillPath(fill,path);
    }
    internal void Inset(Graphics g,RectangleF box,float radius,float depth=2){
        using(var path=Round(box,radius))using(var fill=new SolidBrush(Sunken))g.FillPath(fill,path);
        Shade(g,box,radius,depth,depth,depth*2.4f,Dark,true);
        Shade(g,box,radius,-depth,-depth,depth*2.4f,Light,true);
    }
}
