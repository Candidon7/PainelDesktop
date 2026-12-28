using System.Drawing.Imaging;
using System.Runtime.InteropServices;

internal sealed class ShadowCache : IDisposable {
    readonly Dictionary<(int width,int height),Bitmap> cache=[];
    (int blur,int opacity,int color) style;
    public void Draw(Graphics graphics,RectangleF box,Settings settings){
        if(settings.Sombra<=0)return;
        Color color;
        try{color=ColorTranslator.FromHtml(settings.CorSombra);}
        catch(ArgumentException){color=Color.Black;}
        int blur=(int)Math.Round(settings.Alcance);
        var key=(blur,(int)Math.Round(settings.Sombra*255),color.ToArgb());
        if(style!=key){Clear();style=key;}
        var size=((int)Math.Ceiling(box.Width),(int)Math.Ceiling(box.Height));
        if(!cache.TryGetValue(size,out var image)){
            if(cache.Count>=24)Clear();
            cache[size]=image=Create(size.Item1,size.Item2,blur,key.Item2,color);
        }
        graphics.DrawImage(image,box.X-blur+(float)settings.SombraHorizontal,
            box.Y-blur+(float)settings.Distancia,image.Width,image.Height);
    }
    static Bitmap Create(int width,int height,int blur,int opacity,Color ink){
        var bitmap=new Bitmap(width+blur*2,height+blur*2,PixelFormat.Format32bppPArgb);
        var bits=bitmap.LockBits(new Rectangle(0,0,bitmap.Width,bitmap.Height),ImageLockMode.WriteOnly,bitmap.PixelFormat);
        try{
            int stride=bits.Stride;
            var data=new byte[bitmap.Height*stride];
            double radius=height/2.0;
            for(int y=0;y<bitmap.Height;y++){
                double cy=Math.Abs(y+.5-bitmap.Height/2.0);
                for(int x=0;x<bitmap.Width;x++){
                    double cx=Math.Abs(x+.5-bitmap.Width/2.0)-(width/2.0-radius);
                    double distance=Math.Sqrt(Math.Max(0,cx)*Math.Max(0,cx)+cy*cy)-radius;
                    double edge=blur==0?(distance<=0?1:0):Math.Clamp(.5-distance/blur,0,1);
                    int alpha=(int)(edge*edge*(3-2*edge)*opacity);
                    int offset=y*stride+x*4;
                    data[offset]=(byte)(ink.B*alpha/255);
                    data[offset+1]=(byte)(ink.G*alpha/255);
                    data[offset+2]=(byte)(ink.R*alpha/255);
                    data[offset+3]=(byte)alpha;
                }
            }
            Marshal.Copy(data,0,bits.Scan0,data.Length);
        }finally{bitmap.UnlockBits(bits);}
        return bitmap;
    }
    void Clear(){foreach(var bitmap in cache.Values)bitmap.Dispose();cache.Clear();}
    public void Dispose()=>Clear();
}
