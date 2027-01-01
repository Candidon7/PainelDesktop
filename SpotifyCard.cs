using System.Diagnostics;
using System.Drawing.Drawing2D;

internal sealed partial class DesktopBar {
    long artStart;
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
    // Abre o app de música do card, ou o da outra linha.
    void OpenSpotify()=>OpenApp(spotify.Service);
    void OpenApp(string name){
        var app=name!="Deezer"?"SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify"
            :spotify.MusicId.Contains("Deezer",StringComparison.OrdinalIgnoreCase)?spotify.MusicId:"com.deezer.deezer-desktop";
        try{
            Process.Start(new ProcessStartInfo(@"shell:AppsFolder\"+app){UseShellExecute=true})?.Dispose();
        }catch(System.ComponentModel.Win32Exception e){MessageBox.Show(e.Message,"Abrir "+name);}
    }

    static string Stamp(TimeSpan t)=>$"{(int)t.TotalMinutes}:{t.Seconds:00}";
    // Luz na cor do álbum: halo por fora do bloco e borda acesa. Surge junto com a capa nova.
    void DrawCoverGlow(Graphics g,RectangleF box,float reveal){
        // No vídeo, vermelho puro e discreto: clarear o tom deixaria rosado.
        // Nos temas em relevo o contorno e o brilho seguem a cor do tema.
        var light=Relief.Of(current)?.Accent??(spotify.YouTube?Color.FromArgb(229,9,20):Vivid(spotify.Tint));
        int halo=spotify.YouTube?7:15;
        var state=g.Save();
        using(var inside=Rounded(box,21))g.SetClip(inside,CombineMode.Exclude);
        for(int spread=9;spread>=1;spread--){
            using var ring=Rounded(RectangleF.Inflate(box,spread,spread),21+spread);
            using var soft=new SolidBrush(Alpha(light,(int)(halo*reveal)));
            g.FillPath(soft,ring);
        }
        g.Restore(state);
        using var edge=Rounded(RectangleF.Inflate(box,-.7f,-.7f),20.3f);
        using var pen=new Pen(Alpha(light,(int)(190*reveal)),1.4f);
        g.DrawPath(pen,edge);
    }
    // Capas escuras ou apagadas ainda precisam gerar uma luz visível.
    static Color Vivid(Color color){
        float hue=color.GetHue(),saturation=color.GetSaturation();
        saturation=saturation<.12f?saturation:Math.Max(.7f,saturation);
        const float lightness=.62f;
        float chroma=(1-Math.Abs(2*lightness-1))*saturation,step=hue/60f;
        float x=chroma*(1-Math.Abs(step%2-1)),low=lightness-chroma/2;
        var (r,g,b)=(int)step switch{0=>(chroma,x,0f),1=>(x,chroma,0f),2=>(0f,chroma,x),3=>(0f,x,chroma),4=>(x,0f,chroma),_=>(chroma,0f,x)};
        return Color.FromArgb((int)((r+low)*255),(int)((g+low)*255),(int)((b+low)*255));
    }
    void DrawSpotify(Graphics g,RectangleF box,Color ink){
        bool light=ink.GetBrightness()<.4f;
        var relief=Relief.Of(current);
        var pale=relief?.Muted??(light?Color.FromArgb(27,67,100):DesktopBar.pale);
        var green=waveInk=relief!=null?relief.Accent:spotify.Browser?(light?Color.FromArgb(38,38,38):Color.FromArgb(244,246,248)):light?Color.FromArgb(9,89,61):DesktopBar.green;
        float reveal=1-MathF.Pow(1-MediaProgress(artStart),3);
        if(ExpandedPlayer&&spotify.Cover!=null&&!spotify.Browser){
            using var tint=new LinearGradientBrush(box,Alpha(spotify.Tint,(int)(55*reveal)),Color.Transparent,0f);
            using var mask=Rounded(RectangleF.Inflate(box,-1,-1),20);
            g.FillPath(tint,mask);
        }
        // Tocando, a palavra e as barrinhas somem para o nome da música caber; a capa abre o Spotify.
        // Em vídeo não há "Vídeo ·····": capa e nome ficam no lugar, tocando ou pausado.
        bool detailed=ExpandedPlayer||(spotify.Browser&&spotify.State.Ready);
        bool compact=detailed&&(spotify.Cover!=null||spotify.Browser);
        var open=new RectangleF(box.X+10,box.Y+5,compact?36:47,32);
        // YouTube: vermelho leve, tocando ou pausado. Outro vídeo: sem cor. A miniatura nunca pinta o card.
        if(spotify.YouTube||(!spotify.Browser&&current.LuzDaCapa&&ExpandedPlayer&&spotify.Cover!=null))DrawCoverGlow(g,box,reveal);
        if(!compact)DrawText(g,spotify.Browser?"Vídeo":spotify.Service,bold,green,open);
        hits.Add(new(box,"Spotify",spotify.State.Ready||spotify.Dual||spotify.HasMusicApp?ShowAlbum:null,IsMedia:true));
        if(!spotify.Browser)hits.Add(new(open,"Abrir "+spotify.Service,OpenSpotify,IsMedia:true));
        waveBox=compact?RectangleF.Empty:new(box.X+57,box.Y+10,25,22);
        float titleLeft=box.X+(!compact?87:spotify.Cover!=null?8:16);
        float controlsLeft=box.Right-84;
        coverArea=previewCoverArea=previewRailArea=RectangleF.Empty;
        shownRow=otherRow=otherSeekArea=previewRingArea=otherRingArea=RectangleF.Empty;
        bool showSeek=Environment.TickCount64<seekUntil;
        bool showVolume=showSeek||Environment.TickCount64<spotifyVolumeUntil;
        if(showSeek)DrawSeek(g,new(titleLeft+(spotify.Cover!=null&&detailed?SpotifyArtworkGap+36:0),box.Y,controlsLeft-titleLeft-5-(spotify.Cover!=null&&detailed?SpotifyArtworkGap+36:0),box.Height),ink,green);
        else if(showVolume)DrawSpotifyVolume(g,new(titleLeft,box.Y,controlsLeft-titleLeft-5,box.Height),ink,green);
        if(showSeek&&detailed&&spotify.Cover is {} small1){
            coverArea=new(titleLeft+SpotifyArtworkGap,box.Y+7,28,28);
            g.DrawImage(small1,coverArea);
        }
        if(!showVolume&&detailed){
            if(spotify.Cover is { } thumbnail){
                titleLeft+=SpotifyArtworkGap;
                var art=new RectangleF(titleLeft,box.Y+7,28,28);
                coverArea=art;
                art.Inflate(-3*(1-reveal),-3*(1-reveal));
                g.DrawImage(thumbnail,art);
                titleLeft+=36;
            }
            float textWidth=controlsLeft-titleLeft-5;
            var titleArea=new RectangleF(titleLeft,box.Y+(string.IsNullOrWhiteSpace(spotify.State.Artist)?12:6),textWidth,18);
            if(!PrepareMarquee(g,spotify.State.Title,titleArea,ink))DrawText(g,spotify.State.Title,bold,ink,titleArea);
            DrawText(g,spotify.State.Artist,small,pale,new(titleLeft,box.Y+21,textWidth,16));
        }else if(!showVolume){
            string label=spotify.State.Ready?spotify.State.Title:startingPlayback?"Iniciando…":"Reproduzir";
            DrawText(g,label,body,ink,new(titleLeft,box.Y,controlsLeft-titleLeft-4,box.Height));
        }
        var timeline=spotify.Timeline();
        if(detailed && !showVolume && !cover && timeline is {} playback){
            float progress=playback.Fraction;
            float length=controlsLeft-titleLeft-6;
            var rail=new RectangleF(titleLeft,box.Bottom-5,length,2);
            Fill(g,rail,1,Alpha(ink,55));
            if(progress>0)Fill(g,new(rail.X,rail.Y,Math.Max(1,length*progress),2),1,relief==null&&spotify.YouTube?spotify.Tint:green);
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
                var disc=new RectangleF(x-radius,centerY-radius,2*radius,2*radius);
                // No relevo o play é um botão saltado, que afunda ao clicar.
                if(relief!=null){
                    if(focus||pressed==commands[i])relief.Inset(g,disc,radius);else relief.Raised(g,disc,radius,1.6f);
                }else{
                    using var button=new SolidBrush(focus?Color.White:green);
                    g.FillEllipse(button,disc);
                }
            }else if(focus){
                if(relief!=null)relief.Inset(g,new(x-10,centerY-10,20,20),10);else Fill(g,new(x-10,centerY-10,20,20),10,Alpha(green,48));
            }
            if(pressed==commands[i])centerY+=1;
            using var glyph=new SolidBrush(i==1?(relief!=null?green:light&&!focus?Color.White:Color.FromArgb(15,42,48)):focus?green:enabled?ink:Alpha(ink,110));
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
        if(!cover||(!spotify.State.Ready&&!spotify.Dual&&!spotify.HasMusicApp))return;
        // O card aberto é mais largo que o da barra: centralizado nele, sem sair da janela.
        float wide=Math.Min(DualWidth,g.VisibleClipBounds.Right-4);
        float edge=Math.Clamp(box.X+(box.Width-wide)/2,2,Math.Max(2,g.VisibleClipBounds.Right-wide-2));
        var preview=new RectangleF(edge,box.Bottom+8,wide,spotify.Dual?DualHeight:SingleHeight);
        var bridge=RectangleF.FromLTRB(Math.Min(box.X,preview.X),box.Bottom,Math.Max(box.Right,preview.Right),preview.Bottom);
        hits.Add(new(bridge,"Spotify",null,IsMedia:true));
        using(var transparent=new SolidBrush(Color.FromArgb(1,24,39,59)))
            g.FillRectangle(transparent,bridge);
        var style=current.Overrides.GetValueOrDefault("Spotify")??Finish.From(current);
        var bg=SafeColor(style.Color,Color.FromArgb(26,42,63));
        FadeIn(g,preview,sheet=>{
            if(relief!=null)relief.Plate(sheet,preview,24,14);
            else DrawDualPanel(sheet,preview,bg,current.VidroMusica,current.TransparenciaMusica);
            DrawDualRows(sheet,preview,ink,pale);
        });
    }
}
