using Windows.Media.Control;
using System.Runtime.InteropServices.WindowsRuntime;

internal sealed record MediaState(string Title,string Artist,string Album,bool Playing,bool Ready);
internal sealed partial class Spotify : IDisposable {
    GlobalSystemMediaTransportControlsSessionManager? manager;
    GlobalSystemMediaTransportControlsSession? session;
    string coverKey="",coverMark="";
    bool disposed;
    public event Action? PlaybackChanged;
    public Color Tint {get;private set;}=Color.Teal;
    public (float Fraction,TimeSpan Position,TimeSpan Duration)? Timeline(){
        if(session==null||!State.Ready)return null;
        try{
            var timeline=session.GetTimelineProperties();
            if(timeline==null)return null;
            var duration=timeline.EndTime-timeline.StartTime;
            if(duration<=TimeSpan.Zero)return null;
            var position=timeline.Position-timeline.StartTime;
            if(State.Playing)position+=DateTimeOffset.UtcNow-timeline.LastUpdatedTime;
            position=Seeked(position);
            return (Math.Clamp((float)(position.TotalSeconds/duration.TotalSeconds),0,1),position<TimeSpan.Zero?TimeSpan.Zero:position>duration?duration:position,duration);
        }catch(System.Runtime.InteropServices.COMException){return null;}
    }
    void OnPlaybackChanged(GlobalSystemMediaTransportControlsSession sender,PlaybackInfoChangedEventArgs args)
        => PlaybackChanged?.Invoke();
    void OnTrackChanged(GlobalSystemMediaTransportControlsSession sender,MediaPropertiesChangedEventArgs args)
        => PlaybackChanged?.Invoke();
    void Detach(){
        if(session==null)return;
        try{session.PlaybackInfoChanged-=OnPlaybackChanged;session.MediaPropertiesChanged-=OnTrackChanged;}
        catch(System.Runtime.InteropServices.COMException){}
        session=null;
    }
    bool? ReadPlayback(){
        try{
            return session?.GetPlaybackInfo()?.PlaybackStatus switch{
                GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing=>true,
                GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused or
                GlobalSystemMediaTransportControlsSessionPlaybackStatus.Stopped=>false,
                _=>null
            };
        }catch(Exception e) when(e is System.Runtime.InteropServices.COMException or InvalidOperationException){return null;}
    }
    public bool UpdatePlayback(){
        if(ReadPlayback() is not bool playing || playing==State.Playing)return false;
        State=State with {Playing=playing};
        return true;
    }
    public bool ConfirmPlayback(bool play){
        if(ReadPlayback()!=play)return false;
        if(State.Playing!=play)State=State with {Playing=play};
        return true;
    }
    public MediaState State{get;private set;}=new("Abra o Spotify","","",false,false);
    string? failedKey; DateTime retryArt; public Bitmap? Cover{get;private set;}
    public async Task Refresh(){
        try{
            manager??=await GlobalSystemMediaTransportControlsSessionManager.RequestAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(2));
            if(disposed)return;
            var active=Pick(manager?.GetSessions());
            if(session!=active){
                Detach();
                session=active;sourceId=active?.SourceAppUserModelId??"";
                if(session!=null){session.PlaybackInfoChanged+=OnPlaybackChanged;session.MediaPropertiesChanged+=OnTrackChanged;}
            }
            await RefreshOther();
            if(disposed)return;
            if(session==null){State=new("Abra o "+Service,"","",false,false);ClearCover();return;}
            var info=await session.TryGetMediaPropertiesAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(2));
            if(disposed)return;
            if(info==null){State=new("Escolha uma faixa","","",false,false);ClearCover();return;}
            var playing=ReadPlayback()??State.Playing;
            State=new(string.IsNullOrWhiteSpace(info.Title)?"Escolha uma faixa":OneLine(info.Title),OneLine(info.Artist),OneLine(info.AlbumTitle),playing,!string.IsNullOrWhiteSpace(info.Title));
            YouTube=Browser&&IsYouTube(info.Title);
            var key=info.Title+"|"+info.Artist+"|"+info.AlbumTitle+"|"+YouTube;
            // O navegador troca o título antes da capa: em vídeo a imagem é conferida de novo a cada leitura.
            if(coverKey!=key){
                if(coverKey!="")ClearCover();
                if(key==failedKey && DateTime.UtcNow<retryArt)return;
                failedKey=key;retryArt=DateTime.UtcNow.AddSeconds(3);
            }else if(!Browser)return;
            var thumbnail=info.Thumbnail;if(thumbnail==null)return;
            using var source=await thumbnail.OpenReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(2));
            if(disposed||source==null||source.Size is 0 or >2097152)return;
            using var stream=source.AsStreamForRead();
            using var data=new MemoryStream();
            await stream.CopyToAsync(data).WaitAsync(TimeSpan.FromSeconds(2));
            if(disposed)return;
            var mark=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(data.ToArray()));
            if(coverKey==key && mark==coverMark)return;
            data.Position=0;
            using var image=Image.FromStream(data);
            const int size=220;
            using var scaled=new Bitmap(size,size,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            using(var g=Graphics.FromImage(scaled)){
                g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                float scale=Math.Min((float)size/image.Width,(float)size/image.Height);
                float width=image.Width*scale,height=image.Height*scale;
                if(Browser)FitWebArt(g,image,size);
                else g.DrawImage(image,(size-width)/2,(size-height)/2,width,height);
            }
            Cover?.Dispose();
            Cover=new Bitmap(size,size,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            using(var g=Graphics.FromImage(Cover))
            using(var shape=RoundedButton.Rounded(new Rectangle(0,0,size,size),20))
            using(var art=new TextureBrush(scaled)){
                g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.FillPath(art,shape);
            }
            failedKey=null;Tint=YouTube?Color.FromArgb(229,9,20):Browser?Color.Gray:Dominant(scaled);
            coverKey=key;coverMark=mark;
        }catch(Exception e) when(e is System.Runtime.InteropServices.COMException or TimeoutException or IOException or ArgumentException or InvalidOperationException){
            if(session==null){State=new("Abra o "+Service,"","",false,false);ClearCover();}
        }
    }
    // Cor que ocupa mais área na capa; detalhes pequenos e muito vivos não vencem o fundo.
    static Color Dominant(Bitmap art){
        var weight=new double[24];var red=new double[24];var green=new double[24];var blue=new double[24];
        int samples=0;double colored=0;
        for(int y=3;y<art.Height;y+=6)for(int x=3;x<art.Width;x+=6){
            var pixel=art.GetPixel(x,y);
            if(pixel.A<200)continue;
            samples++;
            float saturation=pixel.GetSaturation(),brightness=pixel.GetBrightness();
            if(saturation<.18f||brightness<.07f||brightness>.93f)continue;
            int bin=(int)(pixel.GetHue()/15f)%24;
            double w=Math.Min(saturation,.6f);
            colored++;weight[bin]+=w;red[bin]+=pixel.R*w;green[bin]+=pixel.G*w;blue[bin]+=pixel.B*w;
        }
        // Capa quase sem cor: luz neutra.
        if(samples==0||colored<samples*.08)return Color.FromArgb(176,184,192);
        // Soma os tons vizinhos para uma mesma cor não se dividir entre duas faixas.
        int best=Enumerable.Range(0,24).MaxBy(i=>weight[(i+23)%24]+weight[i]+weight[(i+1)%24]);
        double total=0,r=0,g=0,b=0;
        foreach(int i in new[]{(best+23)%24,best,(best+1)%24}){total+=weight[i];r+=red[i];g+=green[i];b+=blue[i];}
        return Color.FromArgb((int)(r/total),(int)(g/total),(int)(b/total));
    }
    public bool HasSession=>session!=null;
    public async Task<bool> Command(string action,bool play=false){
        var target=session;
        if(target==null)return false;
        try{
            var command=action switch{
                "Anterior"=>target.TrySkipPreviousAsync(),
                "Próxima"=>target.TrySkipNextAsync(),
                _=>play?target.TryPlayAsync():target.TryPauseAsync()
            };
            return await command.AsTask().WaitAsync(TimeSpan.FromMilliseconds(650));
        }catch(Exception e) when(e is System.Runtime.InteropServices.COMException or TimeoutException or InvalidOperationException or NullReferenceException){return false;}
    }
    void ClearCover(){ Tint=Color.Teal;Cover?.Dispose();Cover=null;coverKey=""; }
    public void Dispose(){disposed=true;Watch([]);Detach();ClearCover();ClearOther();}
}


