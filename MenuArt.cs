using System.Drawing.Drawing2D;
internal static class MenuArt {
    public static void Ribbon(Graphics g,float x,float y,float w,float strength=1){
        var state=g.Save();
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using var colors=new LinearGradientBrush(new RectangleF(x,y-25,w,50),Color.Transparent,Color.Transparent,0f){
            InterpolationColors=new ColorBlend{
                Positions=[0,.23f,.51f,.76f,1],
                Colors=[Color.Transparent,Color.FromArgb((int)(110*strength),100,170,255),Color.FromArgb((int)(192*strength),105,241,226),Color.FromArgb((int)(160*strength),171,138,255),Color.Transparent]
            }};
        using var pen=new Pen(colors,1.15f);
        for(int i=0;i<12;i++){
            float a=i/11f;
            g.DrawBeziers(pen,new PointF[]{new(x,y),new(x+w*.26f,y+5),new(x+w*.31f,y-42+51*a),new(x+w*.49f,y-6+16*a),
                new(x+w*.71f,y+40-70*a),new(x+w*.75f,y-29+42*a),new(x+w,y)});
        }
        g.Restore(state);
    }
}
