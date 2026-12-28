using System.Drawing.Drawing2D;

internal static class MenuSurface {
    // Only the region covered by the popup is sampled, before the window is visible.
    internal static Bitmap Create(Rectangle bounds,Color tint,int style,double transparency){
        var image=new Bitmap(bounds.Width,bounds.Height);
        using var g=Graphics.FromImage(image);
        g.Clear(tint);
        if(transparency>0){
            try{
                g.CopyFromScreen(bounds.Location,Point.Empty,bounds.Size);
                if(style!=0){
                    int factor=style==1?16:9;
                    using var small=new Bitmap(Math.Max(1,bounds.Width/factor),Math.Max(1,bounds.Height/factor));
                    using(var reduced=Graphics.FromImage(small)){
                        reduced.InterpolationMode=InterpolationMode.HighQualityBilinear;
                        reduced.DrawImage(image,new Rectangle(Point.Empty,small.Size));
                    }
                    g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                    g.DrawImage(small,new Rectangle(-factor,-factor,bounds.Width+2*factor,bounds.Height+2*factor));
                }
            }catch(System.ComponentModel.Win32Exception){g.Clear(tint);}
            using var wash=new SolidBrush(Color.FromArgb((int)Math.Round(255*(1-transparency/100)),tint));
            g.FillRectangle(wash,0,0,image.Width,image.Height);
        }
        if(style!=0){
            var rect=new Rectangle(Point.Empty,image.Size);
            using var sheen=new LinearGradientBrush(rect,Color.White,Color.Transparent,90f){
                InterpolationColors=new ColorBlend{
                    Positions=[0,.12f,.58f,.93f,1],
                    Colors=[Color.FromArgb(style==2?72:32,Color.White),Color.FromArgb(9,Color.White),
                        Color.Transparent,Color.FromArgb(9,Color.LightBlue),Color.FromArgb(style==2?41:14,Color.White)]
                }};
            g.FillRectangle(sheen,rect);
        }
        return image;
    }
}
