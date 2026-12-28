using System.Diagnostics;
using System.Drawing.Drawing2D;

internal sealed partial class DesktopBar {
    long artStart,heartStart;
    static float MediaProgress(long start)=>start==0?1:Math.Min(1,(float)Stopwatch.GetElapsedTime(start).TotalMilliseconds/240);
    void StartMediaEffect(ref long start){
        if(!SystemInformation.IsMenuAnimationEnabled)return;
        start=Stopwatch.GetTimestamp();
        if(shortcutMotion.Enabled)return;
        lastShortcutFrame=start;shortcutMotion.Start();
    }
    bool ExpandedPlayer=>spotify.State.Ready && spotify.State.Playing;
    RectangleF waveBox;
    Point layerPosition;
    void RenderPeaks(){
        if(waveBox.IsEmpty||IsDisposed||!IsHandleCreated||!spotify.State.Playing)return;
        PaintWave();
        layer.Present(Handle,layerPosition.X,layerPosition.Y);
    }
    Color waveInk=green;
    void PaintWave(){
        using var g=layer.RestoreWave(ratio);
        float low=peaks.Min(),range=Math.Max(.12f,peaks.Max()-low);
        using var pen=new Pen(waveInk,1.4f){StartCap=LineCap.Round,EndCap=LineCap.Round};
        for(int i=0;i<peaks.Length;i++){
            float peak=Math.Clamp(peaks[i],0,1);
            float half=spotify.State.Playing ? .45f+3.5f*peak+4*(peak-low)/range : .45f;
            float x=waveBox.X+2+i*20.8f/(peaks.Length-1),y=waveBox.Y+11;
            g.DrawLine(pen,x,y-half,x,y+half);
        }
    }
    bool savingTrack;
    (string Title,string Artist)? likedTrack;
    (string Title,string Artist)? checkedTrack;
    long lastCheck;
    int libraryRequest;
    async void CheckFavorite(bool save=false){
        if(savingTrack||!spotify.State.Ready||IsDisposed)return;
        var track=(spotify.State.Title,spotify.State.Artist);
        if(!save && checkedTrack==track && Stopwatch.GetElapsedTime(lastCheck).TotalSeconds<30)return;
        int request=++libraryRequest;
        checkedTrack=track;lastCheck=Stopwatch.GetTimestamp();
        if(save){savingTrack=true;Render();}
        var result=await SpotifyLibrary.Check(track.Title,track.Artist,save);
        if(IsDisposed||request!=libraryRequest)return;
        savingTrack=false;
        if(result==null)checkedTrack=null;
        likedTrack=result==true?track:null;
        if(save&&result==true&&cover)StartMediaEffect(ref heartStart);
        Render();
        if(!save)return;
        var message=result==true?"Em Músicas curtidas":"Não foi possível confirmar. Confira Músicas curtidas no Spotify.";
        if(cover && track==(spotify.State.Title,spotify.State.Artist))
            tips.Show(message,this,PointToClient(Cursor.Position)+new Size(0,22),3200);
        else tray.ShowBalloonTip(3000,track.Title,message,ToolTipIcon.Info);
    }
    static void OpenSpotify(){
        try{
            Process.Start(new ProcessStartInfo(@"shell:AppsFolder\SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify"){UseShellExecute=true})?.Dispose();
        }catch(System.ComponentModel.Win32Exception e){MessageBox.Show(e.Message,"Abrir Spotify");}
    }
    static string Stamp(TimeSpan t)=>$"{(int)t.TotalMinutes}:{t.Seconds:00}";
    void DrawSpotify(Graphics g,RectangleF box,Color ink){
        bool light=ink.GetBrightness()<.4f;
        var pale=light?Color.FromArgb(27,67,100):DesktopBar.pale;
        var green=waveInk=light?Color.FromArgb(9,89,61):DesktopBar.green;
        float reveal=1-MathF.Pow(1-MediaProgress(artStart),3);
        if(ExpandedPlayer&&spotify.Cover!=null){
            using var tint=new LinearGradientBrush(box,Alpha(spotify.Tint,(int)(55*reveal)),Color.Transparent,0f);
            using var mask=Rounded(RectangleF.Inflate(box,-1,-1),20);
            g.FillPath(tint,mask);
        }
        var open=new RectangleF(box.X+10,box.Y+5,47,32);
        DrawText(g,"Spotify",bold,green,open);
        hits.Add(new(box,"Spotify",spotify.State.Ready?ShowAlbum:null,IsMedia:true));
        hits.Add(new(open,"Abrir Spotify",OpenSpotify,IsMedia:true));
        waveBox=new(box.X+57,box.Y+10,25,22);
        float titleLeft=box.X+87;
        float controlsLeft=box.Right-84;
        if(ExpandedPlayer){
            if(spotify.Cover is { } thumbnail){
                titleLeft+=SpotifyArtworkGap;
                var art=new RectangleF(titleLeft,box.Y+7,28,28);
                art.Inflate(-3*(1-reveal),-3*(1-reveal));
                g.DrawImage(thumbnail,art);
                titleLeft+=36;
            }
            float textWidth=controlsLeft-titleLeft-5;
            DrawText(g,spotify.State.Title,bold,ink,new(titleLeft,box.Y+6,textWidth,18));
            DrawText(g,spotify.State.Artist,small,pale,new(titleLeft,box.Y+21,textWidth,16));
        }else{
            string label=spotify.State.Ready?spotify.State.Title:startingPlayback?"Iniciando…":"Reproduzir";
            DrawText(g,label,body,ink,new(titleLeft,box.Y,controlsLeft-titleLeft-4,box.Height));
        }
        var timeline=spotify.Timeline();
        if(ExpandedPlayer && !cover && timeline is {} playback){
            float progress=playback.Fraction;
            float length=controlsLeft-titleLeft-6;
            var rail=new RectangleF(titleLeft,box.Bottom-5,length,2);
            Fill(g,rail,1,Alpha(ink,55));
            if(progress>0)Fill(g,new(rail.X,rail.Y,Math.Max(1,length*progress),2),1,green);
        }
        string[] commands=["Anterior","Reproduzir ou pausar","Próxima"];
        for(int i=0;i<3;i++){
            int index=i;
            var control=new RectangleF(controlsLeft+i*25,box.Y+5,25,32);
            bool enabled=spotify.State.Ready||i==1;
            bool focus=enabled&&hovered==commands[i];
            float x=control.X+12.5f,centerY=control.Y+16;
            if(i==1){
                float radius=pressed==commands[i]?10:focus?12:11;
                using var button=new SolidBrush(focus?Color.White:green);
                g.FillEllipse(button,x-radius,centerY-radius,2*radius,2*radius);
            }else if(focus)Fill(g,new(x-10,centerY-10,20,20),10,Alpha(green,48));
            if(pressed==commands[i])centerY+=1;
            using var glyph=new SolidBrush(i==1?(light&&!focus?Color.White:Color.FromArgb(15,42,48)):focus?green:enabled?ink:Alpha(ink,110));
            if(i==1&&spotify.State.Playing){
                g.FillRectangle(glyph,x-4,centerY-5,3,10);
                g.FillRectangle(glyph,x+1,centerY-5,3,10);
            }else{
                int direction=i==0?-1:1;
                float start=x-4*direction;
                g.FillPolygon(glyph,new PointF[]{new(start,centerY-5),new(start,centerY+5),new(x+5*direction,centerY)});
                if(i!=1)g.FillRectangle(glyph,x+5*direction-1,centerY-5,2,10);
            }
            if(enabled)hits.Add(new(control,commands[i],()=>_=RefreshMedia(commands[index]),IsMedia:true));

        }
        if(!cover||!spotify.State.Ready)return;
        var preview=new RectangleF(box.X,box.Bottom+8+6*(1-CoverProgress()),box.Width,108);
        var bridge=RectangleF.FromLTRB(box.X,box.Bottom,box.Right,preview.Bottom);
        hits.Add(new(bridge,"Spotify",null,IsMedia:true));
        using(var transparent=new SolidBrush(Color.FromArgb(1,24,39,59)))
            g.FillRectangle(transparent,bridge);
        var style=current.Overrides.GetValueOrDefault("Spotify")??Finish.From(current);
        var bg=SafeColor(style.Color,Color.FromArgb(26,42,63));
        if(style.Style!=0)DrawGlass(g,preview,16,bg,(float)style.Opacity,190,style.Style==2);
        else{
            Fill(g,preview,16,Color.FromArgb(247,bg));
            Stroke(g,RectangleF.Inflate(preview,-.5f,-.5f),16,Color.FromArgb(100,118,155,196));
        }
        using(var wash=new LinearGradientBrush(preview,Alpha(spotify.Tint,68),Alpha(spotify.Tint,0),0f))
        using(var mask=Rounded(RectangleF.Inflate(preview,-1,-1),15))g.FillPath(wash,mask);
        if(timeline is {} time){
            float railY=preview.Bottom-14;
            var rail=new RectangleF(preview.X+47,railY-1.5f,preview.Width-94,3);
            Fill(g,rail,1.5f,Alpha(ink,45));
            if(time.Fraction>0)Fill(g,new(rail.X,rail.Y,Math.Max(3,rail.Width*time.Fraction),3),1.5f,green);
            DrawText(g,Stamp(time.Position),small,ink,new(preview.X+6,railY-8,40,16),true);
            DrawText(g,Stamp(time.Duration),small,ink,new(preview.Right-46,railY-8,40,16),true);
        }
        float textLeft=preview.X+14;
        if(spotify.Cover is { } artwork){
            const float artSize=72;
            var art=new RectangleF(preview.X+12,preview.Y+12,artSize,artSize);
            g.DrawImage(artwork,art);
            textLeft=art.Right+12;
        }
        var favorite=new RectangleF(preview.Right-49,preview.Y+26,40,40);
        string hint=likedTrack==(spotify.State.Title,spotify.State.Artist)?"Em Músicas curtidas":"Adicionar a Músicas curtidas";
        bool highlighted=hovered==hint;

        bool liked=likedTrack==(spotify.State.Title,spotify.State.Artist);
        Fill(g,RectangleF.Inflate(favorite,-3,-3),17,Alpha(green,pressed==hint?92:highlighted||savingTrack?56:22));
        float cx=favorite.X+20,cy=favorite.Y+20;
        using var heart=new GraphicsPath();
        heart.AddBezier(cx,cy-5,cx-5,cy-13,cx-17,cy-4,cx,cy+8);
        heart.AddBezier(cx,cy+8,cx+17,cy-4,cx+5,cy-13,cx,cy-5);
        heart.CloseFigure();
        if(liked&&MediaProgress(heartStart)<1){
            float k=1+.28f*MathF.Sin(MathF.PI*MediaProgress(heartStart));
            using var pulse=new Matrix(k,0,0,k,cx*(1-k),cy*(1-k));heart.Transform(pulse);
        }
        using var outline=new Pen(savingTrack?pale:liked||highlighted?green:ink,1.65f){LineJoin=LineJoin.Round};
        if(liked){using var fill=new SolidBrush(green);g.FillPath(fill,heart);}
        g.DrawPath(outline,heart);
        hits.Add(new(favorite,hint,()=>CheckFavorite(true),IsMedia:true));
        float previewTextWidth=favorite.Left-textLeft-6;
        var track=spotify.State;
        bool hasAlbum=!string.IsNullOrWhiteSpace(track.Album) &&
            !string.Equals(track.Artist,track.Album,StringComparison.OrdinalIgnoreCase);
        if(g.MeasureString(track.Title,coverTitle,1000,left).Width>previewTextWidth){
            using var wrap=new StringFormat(left){FormatFlags=StringFormatFlags.LineLimit,LineAlignment=StringAlignment.Near};
            float start=preview.Y+(hasAlbum?8:16);
            using var titleBrush=new SolidBrush(ink);
            g.DrawString(track.Title,coverTitle,titleBrush,new RectangleF(textLeft,start,previewTextWidth,40),wrap);
            DrawText(g,track.Artist,body,pale,new(textLeft,start+41,previewTextWidth,19));
            if(hasAlbum)DrawText(g,track.Album,small,Alpha(ink,180),new(textLeft,start+59,previewTextWidth,17));
            return;
        }
        float y=preview.Y+(hasAlbum?15:24);
        DrawText(g,spotify.State.Title,coverTitle,ink,new(textLeft,y,previewTextWidth,22));
        DrawText(g,spotify.State.Artist,body,pale,new(textLeft,y+22,previewTextWidth,19));
        if(hasAlbum)DrawText(g,spotify.State.Album,small,Alpha(ink,175),new(textLeft,y+41,previewTextWidth,17));
    }
}





