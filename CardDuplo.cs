using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

// Card aberto: ao passar o mouse mostra o Spotify e, com um vídeo aberto, o vídeo embaixo.
internal sealed partial class DesktopBar {
    const float DualWidth=340,DualHeight=180,SingleHeight=96,RowHeight=76,RowGap=8;
    // O painel inteiro surge de uma vez: aparece aos poucos e desce alguns pixels.
    void FadeIn(Graphics g,RectangleF area,Action<Graphics> paint){
        float t=CoverProgress();
        if(t>=1){paint(g);return;}
        var bounds=RectangleF.Inflate(area,2,2);
        using var sheet=new Bitmap((int)Math.Ceiling(bounds.Width*ratio),(int)Math.Ceiling(bounds.Height*ratio),PixelFormat.Format32bppPArgb);
        using(var s=Graphics.FromImage(sheet)){
            s.SmoothingMode=g.SmoothingMode;s.InterpolationMode=g.InterpolationMode;s.TextRenderingHint=g.TextRenderingHint;
            s.ScaleTransform(ratio,ratio);s.TranslateTransform(-bounds.X,-bounds.Y);
            paint(s);
        }
        using var fade=new ImageAttributes();
        fade.SetColorMatrix(new ColorMatrix{Matrix33=t});
        float y=bounds.Y-7*(1-t),width=sheet.Width/ratio,height=sheet.Height/ratio;
        g.DrawImage(sheet,new PointF[]{new(bounds.X,y),new(bounds.X+width,y),new(bounds.X,y+height)},
            new RectangleF(0,0,sheet.Width,sheet.Height),GraphicsUnit.Pixel,fade);
    }

    sealed record Line(bool Video,bool YouTube,bool Open,bool Active,string Title,string Artist,bool Playing,
        Bitmap? Cover,Color Tint,(float Fraction,TimeSpan Position,TimeSpan Duration)? Time,string App="");

    // Texto da linha de um app de música fechado: o play do card abre e já toca.
    string OpenHint(string app)=>startingApp==app?"Abrindo o "+app+"…":"Aperte o play para tocar";

    void DrawDualRows(Graphics g,RectangleF panel,Color ink,Color pale){
        bool video=spotify.Browser,ready=spotify.State.Ready;
        var main=new Line(video,spotify.YouTube,video||spotify.HasSession,true,
            ready?spotify.State.Title:spotify.Service,ready?spotify.State.Artist:spotify.HasSession?"Escolha uma faixa":OpenHint(spotify.Service),
            spotify.State.Playing,spotify.Cover,spotify.Tint,spotify.Timeline(),video?"":spotify.Service);
        // Um app só e sem vídeo aberto é uma linha, com o álbum junto do artista.
        if(!spotify.Dual){
            var track=spotify.State;
            bool album=!string.IsNullOrWhiteSpace(track.Album)&&!string.Equals(track.Artist,track.Album,StringComparison.OrdinalIgnoreCase);
            DrawLine(g,album?main with{Artist=track.Artist+" · "+track.Album}:main,new(panel.X+10,panel.Y+10,panel.Width-20,RowHeight),ink,pale);
            return;
        }
        // O outro app de música, quando está fechado.
        string closed=spotify.Service=="Deezer"?"Spotify":"Deezer";
        var second=spotify.Other is {} o
            ?new Line(o.Video,o.YouTube,true,false,o.Title,o.Artist,o.Playing,spotify.OtherCover,spotify.OtherTint,spotify.OtherTimeline(),o.App)
            :spotify.HasVideo
            ?new Line(!video,false,false,false,video?spotify.Service:"Vídeo",video?OpenHint(spotify.Service):"Sem informação",false,null,Color.Gray,null,video?spotify.Service:"")
            :new Line(false,false,false,false,closed,OpenHint(closed),false,null,Color.Gray,null,closed);
        // Ordem fixa, para as linhas não trocarem de lugar ao escolher: Spotify, Deezer e vídeo.
        bool secondFirst=spotify.HasVideo?video:main.App=="Deezer";
        Line[] lines=secondFirst?[second,main]:[main,second];
        for(int i=0;i<2;i++)DrawLine(g,lines[i],new(panel.X+10,panel.Y+10+i*(RowHeight+RowGap),panel.Width-20,RowHeight),ink,pale);
    }

    // Fundo do card aberto: a cor do painel, mais clara em cima e mais funda embaixo, com sombra.
    static void DrawDualPanel(Graphics g,RectangleF panel,Color bg,int finish,double transparency){
        bool crystal=finish==2;
        // Transparência 0 é quase fechado; 80 deixa o fundo aparecer bem. Os 20% de fábrica são o cristal aprovado.
        int Alpha0(int solid)=>Math.Clamp((int)(solid*(1-transparency/100d)),0,255);
        static Color Shade(Color c,int alpha,int red,int green,int blue)
            =>Color.FromArgb(alpha,Math.Clamp(c.R+red,0,255),Math.Clamp(c.G+green,0,255),Math.Clamp(c.B+blue,0,255));
        for(int spread=7;spread>=1;spread--){
            var shadow=RectangleF.Inflate(panel,spread,spread);shadow.Y+=4;
            Fill(g,shadow,24+spread,Color.FromArgb(7,4,10,22));
        }
        using(var shape=Rounded(panel,24))
        using(var fill=new LinearGradientBrush(RectangleF.Inflate(panel,1,1),Color.White,Color.White,75f)){
            fill.InterpolationColors=new ColorBlend{
                Colors=finish switch{
                    2=>[Shade(bg,Alpha0(235),88,112,142),Shade(bg,Alpha0(255),6,10,18),Shade(bg,Alpha0(255),-2,-2,0)],
                    1=>[Shade(bg,Alpha0(255),58,72,92),Shade(bg,Alpha0(255),2,2,6),Shade(bg,Alpha0(255),-6,-9,-9)],
                    _=>[Shade(bg,Alpha0(255),10,12,16),Shade(bg,Alpha0(255),0,0,0),Shade(bg,Alpha0(255),-6,-9,-9)]},
                Positions=[0,.55f,1]};
            g.FillPath(fill,shape);
        }
        if(crystal)DrawGloss(g,panel);
        DrawRim(g,panel);
    }

    // Vidro cristal: brilho no alto, um reflexo atravessando e uma linha de luz por dentro da borda.
    static void DrawGloss(Graphics g,RectangleF panel){
        using var shape=Rounded(panel,24);
        var top=new RectangleF(panel.X,panel.Y,panel.Width,panel.Height*.42f);
        var state=g.Save();
        g.SetClip(shape,CombineMode.Intersect);
        using(var sheen=new LinearGradientBrush(RectangleF.Inflate(top,0,1),Color.FromArgb(78,255,255,255),Color.FromArgb(0,255,255,255),90f))
            g.FillRectangle(sheen,top);
        var band=new[]{new PointF(panel.X+panel.Width*.52f,panel.Y),new PointF(panel.X+panel.Width*.70f,panel.Y),
            new PointF(panel.X+panel.Width*.42f,panel.Bottom),new PointF(panel.X+panel.Width*.24f,panel.Bottom)};
        using(var glint=new SolidBrush(Color.FromArgb(17,255,255,255)))g.FillPolygon(glint,band);
        g.Restore(state);
        Stroke(g,RectangleF.Inflate(panel,-2.2f,-2.2f),21.8f,Color.FromArgb(46,255,255,255));
    }

    // Borda de vidro: clara em cima à esquerda, quase some no meio e volta embaixo.
    static void DrawRim(Graphics g,RectangleF panel){
        using var edge=Rounded(RectangleF.Inflate(panel,-.6f,-.6f),23.4f);
        using var shine=new LinearGradientBrush(RectangleF.Inflate(panel,1,1),Color.White,Color.White,55f);
        shine.InterpolationColors=new ColorBlend{
            Colors=[Color.FromArgb(205,255,255,255),Color.FromArgb(34,255,255,255),Color.FromArgb(18,255,255,255),Color.FromArgb(115,255,255,255)],
            Positions=[0,.35f,.65f,1]};
        using var pen=new Pen(shine,1.2f);
        g.DrawPath(pen,edge);
    }

    // Cada linha é iluminada pela sua fonte: cor da capa no Spotify, vermelho leve no YouTube.
    void DrawLight(Graphics g,Line line,RectangleF row){
        bool cover=!line.Video&&line.Cover!=null&&current.LuzDaCapa;
        var shine=line.YouTube?Color.FromArgb(229,9,20):cover?Vivid(line.Tint):Color.White;
        bool neutral=!line.YouTube&&!cover;
        // No relevo a linha salta (ou afunda, se apagada); o vermelho do YouTube e a luz da capa continuam.
        if(Relief.Of(current) is {} relief){
            if(line.Active)relief.Raised(g,row,17,3);else relief.Inset(g,row,17);
            // Sem luz colorida, o relevo já basta: nada de contorno branco por cima.
            if(neutral)return;
        }
        using(var shape=Rounded(row,17))
        using(var wash=new LinearGradientBrush(RectangleF.Inflate(row,1,0),Color.White,Color.White,0f)){
            wash.InterpolationColors=new ColorBlend{
                Colors=[Alpha(shine,neutral?34:line.YouTube?132:112),Alpha(shine,neutral?12:line.YouTube?38:28),Color.FromArgb(line.Active?26:9,255,255,255)],
                Positions=[0,.55f,1]};
            g.FillPath(wash,shape);
        }
        // O vermelho do YouTube brilha sempre; o Spotify brilha quando está no card.
        if(line.YouTube||line.Active)
            for(int spread=9;spread>=1;spread--)Stroke(g,RectangleF.Inflate(row,spread,spread),17+spread,Alpha(shine,(10-spread)*(neutral?2:line.YouTube?6:5)));
        Stroke(g,RectangleF.Inflate(row,-.5f,-.5f),17,line.YouTube?Color.FromArgb(175,255,70,70):Alpha(shine,line.Active?165:neutral?38:75));
    }

    void DrawLine(Graphics g,Line line,RectangleF row,Color ink,Color pale){
        bool deezer=line.App=="Deezer";
        var accent=!line.Video?(deezer?Color.FromArgb(162,56,255):Color.FromArgb(30,215,96)):line.YouTube?Color.FromArgb(255,48,48):Color.FromArgb(232,240,248);
        bool light=ink.GetBrightness()<.4f;
        var glass=light?ink:Color.White;
        DrawLight(g,line,row);
        // Clicar na linha apagada leva aquele tocador para o card.
        hits.Add(new(row,line.Video?"Levar o vídeo para o card":"Levar o "+line.App+" para o card",
            !line.Active?SelectLine(line):line.Open?null:()=>OpenApp(line.App),IsMedia:true));

        var art=new RectangleF(row.X+11,row.Y+11,54,54);
        Fill(g,new(art.X,art.Y+5,art.Width,art.Height),14,Color.FromArgb(70,0,0,0));
        if(line.Cover!=null){
            using var shape=Rounded(art,13);
            using var picture=new TextureBrush(line.Cover);
            picture.TranslateTransform(art.X,art.Y);
            picture.ScaleTransform(art.Width/line.Cover.Width,art.Height/line.Cover.Height);
            g.FillPath(picture,shape);
        }else Fill(g,art,13,Color.FromArgb(40,glass));
        var badge=g.Save();
        g.TranslateTransform(art.Right-4,art.Bottom-5);g.ScaleTransform(1.2f,1.2f);
        if(deezer)DrawNoteLogo(g,PointF.Empty,accent);
        else if(!line.Video)DrawSpotifyLogo(g,PointF.Empty,255);
        else if(line.YouTube)DrawYouTubeLogo(g,PointF.Empty,255);
        else DrawVideoLogo(g,PointF.Empty,255);
        g.Restore(badge);

        if(line.Active)shownRow=row;else otherRow=row;

        var button=new RectangleF(row.Right-52,row.Y+17,42,42);
        float textX=art.Right+13,textWidth=button.X-10-textX;
        // A roda sobre a barra ou o anel avança; no resto da linha, inclusive a capa, muda o volume.
        if(line.Time!=null){
            var bar=new RectangleF(textX-4,row.Y+44,textWidth+8,26);
            if(line.Active){previewRailArea=bar;previewRingArea=button;}
            else{otherSeekArea=bar;otherRingArea=button;}
        }
        if(Environment.TickCount64<rowVolumeUntil&&rowVolumeOther!=line.Active)
            DrawSpotifyVolume(g,new(textX,row.Y+12,textWidth,52),ink,accent,rowVolume);
        else{
            // Sem nome de canal, o título desce para o meio do espaço.
            DrawText(g,line.Title,coverTitle,ink,new(textX,row.Y+(string.IsNullOrWhiteSpace(line.Artist)?20:10),textWidth,20));
            DrawText(g,line.Artist,body,pale,new(textX,row.Y+30,textWidth,18));
            if(line.Time is {} t)DrawTime(g,t,new(textX,row.Y+52,textWidth,14),ink,accent);
        }
        DrawRingButton(g,line,button,ink,glass,accent);
    }

    void DrawTime(Graphics g,(float Fraction,TimeSpan Position,TimeSpan Duration) time,RectangleF area,Color ink,Color accent){
        DrawText(g,Stamp(time.Position),small,Alpha(ink,190),new(area.X-4,area.Y,32,14),true);
        var rail=new RectangleF(area.X+30,area.Y+5.25f,Math.Max(10,area.Width-62),3.5f);
        Fill(g,rail,1.75f,Alpha(ink,52));
        float done=rail.Width*time.Fraction;
        if(done>0)Fill(g,new(rail.X,rail.Y,Math.Max(3.5f,done),3.5f),1.75f,accent);
        float x=rail.X+done,y=rail.Y+1.75f;
        using(var halo=new SolidBrush(Alpha(accent,75)))g.FillEllipse(halo,x-6,y-6,12,12);
        using(var knob=new SolidBrush(Color.White))g.FillEllipse(knob,x-3.6f,y-3.6f,7.2f,7.2f);
        DrawText(g,Stamp(time.Duration),small,Alpha(ink,190),new(rail.Right+3,area.Y,32,14),true);
    }

    // Play dentro de um anel que mostra quanto da faixa já passou.
    void DrawRingButton(Graphics g,Line line,RectangleF button,Color ink,Color glass,Color accent){
        var ring=RectangleF.Inflate(button,-1.5f,-1.5f);
        using(var track=new Pen(Color.FromArgb(46,glass),3))g.DrawEllipse(track,ring);
        if(line.Time is {Fraction:>0} t){
            // No relevo só o anel toma a cor do tema; o card segue com a cor da fonte.
            using var done=new Pen(Relief.Of(current)?.Accent??accent,3){StartCap=LineCap.Round,EndCap=LineCap.Round};
            // Arco quase zero (comeco da faixa) faz o Windows falhar no desenho: minimo de meio grau.
            g.DrawArc(done,ring,-90,Math.Max(.5f,360*t.Fraction));
        }
        // App de música fechado: o play abre e já toca.
        bool start=!line.Open&&line.App!="";
        string hint=line.Video?"Tocar ou pausar o vídeo":(start?"Tocar no ":"Tocar ou pausar o ")+line.App;
        bool focus=hovered==hint;
        // Os dois botões são iguais; só a cor do anel muda.
        var face=RectangleF.Inflate(button,-6,-6);
        if(Relief.Of(current) is {} relief){
            if(focus||pressed==hint)relief.Inset(g,face,face.Width/2);else relief.Raised(g,face,face.Width/2,1.8f);
        }else{using var back=new SolidBrush(Color.FromArgb(focus?90:38,glass));g.FillEllipse(back,face);}
        float x=button.X+button.Width/2,y=button.Y+button.Height/2;
        using(var glyph=new SolidBrush(ink)){
            if(line.Playing){g.FillRectangle(glyph,x-4,y-5,3,10);g.FillRectangle(glyph,x+1,y-5,3,10);}
            else g.FillPolygon(glyph,new PointF[]{new(x-3,y-5.5f),new(x-3,y+5.5f),new(x+5.5f,y)});
        }
        Action press=start?()=>_=PlayApp(line.App)
            :line.Active?(line.Open?()=>_=RefreshMedia("Reproduzir ou pausar"):()=>OpenApp(line.App))
            :line.Open?()=>_=ToggleOtherPlayer():SelectLine(line);
        hits.Add(new(button,hint,press,IsMedia:true));
    }

    const string StuckVideo="O navegador travou o vídeo: feche a aba e reabra (Ctrl+W, Ctrl+Shift+T).";

    async Task ToggleOtherPlayer(){
        bool video=spotify.Other?.Video==true;
        if(!await spotify.ToggleOther()&&!IsDisposed)
            tips.Show(video?StuckVideo:"O tocador não confirmou o comando.",this,PointToClient(Cursor.Position),video?6000:1800);
        if(IsDisposed)return;
        nextMedia=DateTime.MinValue;
        await RefreshMedia();
    }

    // Clique na linha apagada: o app de música fechado abre; os outros vão para o card.
    Action SelectLine(Line line)=>!line.Open&&!spotify.HasVideo?()=>OpenApp(line.App):SwitchPlayer;

    void SwitchPlayer(){
        bool open=spotify.Browser&&spotify.Other==null;
        spotify.SwitchPlayer();
        if(open)OpenSpotify();
        nextMedia=DateTime.MinValue;
        _=RefreshMedia();
    }

    // Outro app de música: selo próprio (nota musical), sem copiar a marca de ninguém.
    static void DrawNoteLogo(Graphics g,PointF c,Color color){
        using(var disc=new SolidBrush(color))g.FillEllipse(disc,c.X-8.5f,c.Y-8.5f,17,17);
        using var white=new SolidBrush(Color.White);
        using var stem=new Pen(Color.White,1.6f){StartCap=LineCap.Round,EndCap=LineCap.Round};
        g.FillEllipse(white,c.X-4.4f,c.Y+1.2f,5,4);
        g.DrawLine(stem,c.X,c.Y+3,c.X,c.Y-4.6f);
        g.DrawBezier(stem,c.X,c.Y-4.6f,c.X+1.4f,c.Y-2.8f,c.X+4.2f,c.Y-2.8f,c.X+3.8f,c.Y+.2f);
    }
    static void DrawSpotifyLogo(Graphics g,PointF c,int alpha){
        using(var disc=new SolidBrush(Color.FromArgb(alpha,30,215,96)))g.FillEllipse(disc,c.X-8.5f,c.Y-8.5f,17,17);
        var wave=Color.FromArgb(alpha,18,18,18);
        void Wave(float width,float x1,float y1,float x2,float y2,float x3,float y3,float x4,float y4){
            using var pen=new Pen(wave,width){StartCap=LineCap.Round,EndCap=LineCap.Round};
            g.DrawBezier(pen,c.X+x1,c.Y+y1,c.X+x2,c.Y+y2,c.X+x3,c.Y+y3,c.X+x4,c.Y+y4);
        }
        Wave(1.9f,-5,-2.3f,-1.6f,-3.7f,2.4f,-3.1f,5,-1.4f);
        Wave(1.6f,-4.2f,.9f,-1.4f,-.2f,1.9f,.2f,4.1f,1.6f);
        Wave(1.3f,-3.5f,3.8f,-1.2f,2.9f,1.3f,3.1f,3.3f,4.2f);
    }
    static void DrawYouTubeLogo(Graphics g,PointF c,int alpha){
        using(var red=new SolidBrush(Color.FromArgb(alpha,255,0,0)))g.FillEllipse(red,c.X-8.5f,c.Y-8.5f,17,17);
        using var white=new SolidBrush(Color.FromArgb(alpha,255,255,255));
        g.FillPolygon(white,new PointF[]{new(c.X-2.6f,c.Y-4.2f),new(c.X-2.6f,c.Y+4.2f),new(c.X+4.6f,c.Y)});
    }
    // Vídeo de outro site: play neutro, sem marca.
    static void DrawVideoLogo(Graphics g,PointF c,int alpha){
        using(var disc=new SolidBrush(Color.FromArgb(alpha,232,240,248)))g.FillEllipse(disc,c.X-8.5f,c.Y-8.5f,17,17);
        using var dark=new SolidBrush(Color.FromArgb(alpha,20,52,70));
        g.FillPolygon(dark,new PointF[]{new(c.X-2.6f,c.Y-4.2f),new(c.X-2.6f,c.Y+4.2f),new(c.X+4.6f,c.Y)});
    }
}
