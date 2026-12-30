using System.Drawing.Drawing2D;
using System.Drawing.Text;

// Nome de música que não cabe no card passa como letreiro, com uma pausa no começo de cada volta.
internal sealed partial class DesktopBar {
    const float MarqueeGap=36,MarqueeSpeed=28,MarqueePause=2000;
    RectangleF marqueeArea;
    Color marqueeInk;
    string marqueeText="";
    float marqueeWidth,marqueeShown;
    long marqueeStart;
    System.Windows.Forms.Timer? marqueeTimer;

    // Devolve true quando o nome não cabe e passa a rolar.
    bool PrepareMarquee(Graphics g,string text,RectangleF area,Color ink){
        float width=g.MeasureString(text,bold).Width+2;
        if(width<=area.Width)return false;
        if(text!=marqueeText){marqueeText=text;marqueeStart=Environment.TickCount64;}
        marqueeWidth=width;marqueeArea=area;marqueeInk=ink;
        return true;
    }
    // O texto é desenhado 2 px acima do retângulo, como em DrawText.
    RectangleF MarqueeClip=>new(marqueeArea.X,marqueeArea.Y-2,marqueeArea.Width,marqueeArea.Height);
    float MarqueeOffset(){
        float cycle=marqueeWidth+MarqueeGap;
        float time=(Environment.TickCount64-marqueeStart)%(long)(MarqueePause+cycle/MarqueeSpeed*1000);
        return time<MarqueePause?0:(time-MarqueePause)/1000*MarqueeSpeed;
    }
    // Chamado depois de desenhar a barra: guarda o fundo e liga ou desliga a animação.
    void StartMarquee(){
        if(marqueeArea.IsEmpty){marqueeTimer?.Stop();return;}
        if(marqueeTimer==null){
            marqueeTimer=new System.Windows.Forms.Timer{Interval=33};
            marqueeTimer.Tick+=(_,_)=>{
                if(IsDisposed||marqueeArea.IsEmpty||MarqueeOffset()==marqueeShown)return;
                PaintMarquee();
                layer.Present(Handle,layerPosition.X,layerPosition.Y);
            };
            Disposed+=(_,_)=>marqueeTimer.Dispose();
        }
        layer.CaptureTitle(MarqueeClip,ratio);
        PaintMarquee();
        marqueeTimer.Start();
    }
    void PaintMarquee(){
        using var g=layer.RestoreTitle(ratio);
        g.TextRenderingHint=TextRenderingHint.AntiAlias;
        g.SetClip(MarqueeClip);
        marqueeShown=MarqueeOffset();
        for(int i=0;i<2;i++){
            float x=marqueeArea.X-marqueeShown+i*(marqueeWidth+MarqueeGap);
            DrawText(g,marqueeText,bold,marqueeInk,new(x,marqueeArea.Y,marqueeWidth+8,marqueeArea.Height));
        }
    }
}

internal sealed partial class Layer {
    Bitmap? titleBackground;
    Rectangle titlePixels;
    public void CaptureTitle(RectangleF box,float scale){
        titlePixels=Rectangle.FromLTRB((int)Math.Floor(box.Left*scale),(int)Math.Floor(box.Top*scale),
            (int)Math.Ceiling(box.Right*scale),(int)Math.Ceiling(box.Bottom*scale));
        if(titleBackground?.Size!=titlePixels.Size){
            titleBackground?.Dispose();
            titleBackground=new Bitmap(titlePixels.Width,titlePixels.Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        }
        using var g=Graphics.FromImage(titleBackground);
        g.CompositingMode=CompositingMode.SourceCopy;
        g.DrawImage(bitmap!,new Rectangle(Point.Empty,titlePixels.Size),titlePixels,GraphicsUnit.Pixel);
    }
    public Graphics RestoreTitle(float scale){
        var g=Graphics.FromImage(bitmap!);
        g.CompositingMode=CompositingMode.SourceCopy;
        g.DrawImageUnscaled(titleBackground!,titlePixels.Location);
        g.CompositingMode=CompositingMode.SourceOver;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.ScaleTransform(scale,scale);
        return g;
    }
}
