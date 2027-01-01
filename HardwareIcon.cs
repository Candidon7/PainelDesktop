using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

internal sealed class HardwareIcon : IDisposable {
    internal enum Kind { Processor, GraphicsCard, Controller, Memory }
    readonly Dictionary<(Kind Icon,int Color,bool Light,bool Glow,int Level),Bitmap> images=[];

    internal void Draw(Graphics graphics,RectangleF area,Color color,Kind kind,bool light,bool glow,int level=0){
        level=Math.Clamp(level,0,100);
        var key=(kind,color.ToArgb(),light,glow,level);
        if(!images.TryGetValue(key,out var image)){
            image=Create(color,kind,light,glow,level);
            images.Add(key,image);
        }
        const float width=34,height=40;
        float scale=kind==Kind.GraphicsCard?.92f:1f;
        var target=new RectangleF(area.Left-2+width*(1-scale)/2,
            area.Top+(area.Height-height*scale)/2,width*scale,height*scale);
        graphics.DrawImage(image,target);
    }

    static Bitmap Create(Color color,Kind kind,bool light,bool glow,int level){
        var bitmap=new Bitmap(68,80,PixelFormat.Format32bppPArgb);
        using var surface=Graphics.FromImage(bitmap);
        surface.SmoothingMode=SmoothingMode.AntiAlias;
        surface.ScaleTransform(2,2);
        using var icon=kind switch{
            Kind.Processor=>ProcessorPath(),
            Kind.GraphicsCard=>GraphicsCardPath(),
            Kind.Memory=>MemoryPath(),
            _=>ControllerPath()
        };

        if(glow){
            Stroke(8,light?8:15);
            Stroke(6,light?11:22);
            Stroke(4.5f,light?14:34);
            Stroke(3,light?21:48);
        }
        if(kind==Kind.Memory){
            // Os quatro blocos do pente acendem da esquerda para a direita conforme o uso.
            using var full=new SolidBrush(color);
            using var empty=new SolidBrush(Color.FromArgb(55,color));
            for(int i=0;i<4;i++){
                var block=new RectangleF(6.3f+i*5.3f,15.6f,3.5f,5.8f);
                surface.FillRectangle(empty,block);
                float part=Math.Clamp(level/25f-i,0,1);
                if(part>0)surface.FillRectangle(full,block.X,block.Y,block.Width*part,block.Height);
            }
        }
        Stroke(kind==Kind.Controller?1.6f:1.35f,255);
        return bitmap;

        void Stroke(float width,int alpha){
            using var pen=new Pen(Color.FromArgb(alpha,color),width){
                StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round
            };
            surface.DrawPath(pen,icon);
        }
    }

    static GraphicsPath ControllerPath(){
        var path=new GraphicsPath();
        path.AddBezier(6,25,7,12,9,13,17,14);
        path.AddBezier(17,14,25,13,27,12,28,25);
        path.AddBezier(28,25,28,31,23,26,22,24);
        path.AddLine(22,24,12,24);
        path.AddBezier(12,24,11,26,6,31,6,25);
        path.CloseFigure();
        AddLine(path,10,19,14,19);
        AddLine(path,12,17,12,21);
        path.AddEllipse(20,20,1,1);
        path.AddEllipse(23,17,1,1);
        return path;
    }

    static GraphicsPath ProcessorPath(){
        var path=new GraphicsPath();
        path.AddRectangle(new RectangleF(8,13,13,13));
        path.AddRectangle(new RectangleF(11.5f,16.5f,6,6));
        for(int pin=0;pin<4;pin++){
            float across=10+pin*3;
            float vertical=15+pin*3;
            AddLine(path,across,10,across,13);
            AddLine(path,across,26,across,29);
            AddLine(path,5,vertical,8,vertical);
            AddLine(path,21,vertical,24,vertical);
        }
        return path;
    }

    static GraphicsPath GraphicsCardPath(){
        var path=new GraphicsPath();
        path.AddPolygon([
            new PointF(5,13),new(26,13),new(29,16),new(29,23),new(26,26),new(5,26)
        ]);
        AddLine(path,3.5f,11,3.5f,28);
        path.StartFigure();
        path.AddLines([new PointF(9,26),new(9,29),new(20,29),new(20,26)]);
        AddLine(path,16,27,16,29);
        AddFan(11.5f);
        AddFan(22f);
        return path;

        void AddFan(float x){
            path.AddEllipse(x-3.7f,15.8f,7.4f,7.4f);
            path.AddEllipse(x-.75f,18.75f,1.5f,1.5f);
        }
    }

    // Pente de memória: placa com os recortes laterais, o entalhe embaixo e os contatos curtos.
    static GraphicsPath MemoryPath(){
        var path=new GraphicsPath();
        path.AddPolygon([
            new PointF(3.5f,12.5f),new(28.5f,12.5f),new(28.5f,17),new(27.2f,18.2f),new(28.5f,19.4f),new(28.5f,24.5f),
            new(17.3f,24.5f),new(17.3f,23),new(15,23),new(15,24.5f),new(3.5f,24.5f),new(3.5f,19.4f),new(4.8f,18.2f),new(3.5f,17)
        ]);
        foreach(float x in new[]{6f,8.7f,11.4f,20f,22.7f,25.4f})AddLine(path,x,25.2f,x,26.6f);
        return path;
    }

    static void AddLine(GraphicsPath path,float x1,float y1,float x2,float y2){
        path.StartFigure();
        path.AddLine(x1,y1,x2,y2);
    }

    public void Dispose(){
        foreach(var image in images.Values)image.Dispose();
        images.Clear();
    }
}
