using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Media.Control;

// O tocador que não está no card, mostrado na outra linha do card duplo.
internal sealed record OtherPlayer(string Title,string Artist,bool Playing,bool Video,bool YouTube,string App);

// O card de música também pode controlar o que toca no navegador (YouTube, por exemplo).
internal sealed partial class Spotify {
    // Identificação do navegador no Windows e o nome do processo dele. O Firefox usa um código.
    static readonly (string Id,string Process)[] browsers=[("chrome","chrome"),("msedge","msedge"),("firefox","firefox"),
        ("308046B0AF4A39CB","firefox"),("brave","brave"),("opera","opera"),("vivaldi","vivaldi")];
    string sourceId="";
    public bool AllowBrowser {get;set;}
    public bool Browser=>sourceId!="" && !IsMusicId(sourceId);
    // O app de música do card: Spotify, ou Deezer quando é ele que está em uso.
    public string Service {get;private set;}="Spotify";
    string musicId="";
    // Identificação do app no Windows, para o clique no card abrir o mesmo.
    public string MusicId=>musicId;
    // Processo que recebe o volume pela roda do mouse.
    public string Player=>Browser?browsers.FirstOrDefault(b=>sourceId.Contains(b.Id,StringComparison.OrdinalIgnoreCase)).Process??Service:Service;

    static bool IsSpotifyId(string? id)=>id?.Contains("Spotify",StringComparison.OrdinalIgnoreCase)==true;
    static bool IsDeezerId(string? id)=>id?.Contains("Deezer",StringComparison.OrdinalIgnoreCase)==true;
    static bool IsMusicId(string? id)=>IsSpotifyId(id)||IsDeezerId(id);
    static bool IsMusic(GlobalSystemMediaTransportControlsSession s)=>IsMusicId(s.SourceAppUserModelId);
    // Com os dois abertos vale o que está tocando; parados, o escolhido no card ou o último usado.
    string pinned="";
    HashSet<string> playingApps=[];
    GlobalSystemMediaTransportControlsSession? PickMusic(List<GlobalSystemMediaTransportControlsSession> apps){
        var playingNow=apps.Where(IsPlaying).Select(s=>s.SourceAppUserModelId).ToHashSet();
        // Outro app recebeu play: a escolha feita no card deixa de valer.
        if(playingNow.Any(id=>id!=pinned&&!playingApps.Contains(id)))pinned="";
        playingApps=playingNow;
        var music=apps.FirstOrDefault(s=>s.SourceAppUserModelId==pinned)
            ??apps.FirstOrDefault(s=>s.SourceAppUserModelId==musicId&&IsPlaying(s))
            ??apps.FirstOrDefault(IsPlaying)
            ??apps.FirstOrDefault(s=>s.SourceAppUserModelId==musicId)
            ??apps.FirstOrDefault(s=>IsSpotifyId(s.SourceAppUserModelId))
            ??apps.FirstOrDefault();
        bothOpen=apps.Select(s=>AppName(s.SourceAppUserModelId)).Distinct().Count()>1;
        if(music!=null){musicId=music.SourceAppUserModelId??"";Service=AppName(musicId);}
        // Nada aberto: quem só tem o Deezer vê o nome dele, e não o do Spotify.
        else{_=TwoApps;if(onlyDeezer)Service="Deezer";else if(!bothInstalled)Service="Spotify";}
        return music;
    }
    static string AppName(string? id)=>IsDeezerId(id)?"Deezer":"Spotify";
    static GlobalSystemMediaTransportControlsSession? OtherApp(List<GlobalSystemMediaTransportControlsSession> apps,
        GlobalSystemMediaTransportControlsSession? music)
        =>music==null?null:apps.FirstOrDefault(s=>AppName(s.SourceAppUserModelId)!=AppName(music.SourceAppUserModelId));

    // Quem tem os dois apps de música vê os dois no card aberto, mesmo com um deles fechado.
    long installedCheck; bool bothInstalled,bothOpen,onlyDeezer,anyInstalled;
    public bool TwoApps{get{
        if(Environment.TickCount64>=installedCheck){
            installedCheck=Environment.TickCount64+30000;
            bool spotifyHere=HasSpotifyApp(),deezerHere=HasDeezerApp();
            bothInstalled=spotifyHere&&deezerHere;
            onlyDeezer=deezerHere&&!spotifyHere;
            anyInstalled=spotifyHere||deezerHere;
        }
        return bothInstalled||bothOpen;
    }}
    // O card aberto tem duas linhas: música e vídeo, ou os dois apps de música.
    public bool Dual=>HasVideo||TwoApps;
    // Com um app de música no PC o card abre mesmo com ele fechado, para o play sair dali.
    public bool HasMusicApp{get{_=TwoApps;return anyInstalled;}}
    // O app já se apresentou ao Windows? Então o play comum resolve.
    GlobalSystemMediaTransportControlsSession? AppSession(string name)
        =>manager?.GetSessions().FirstOrDefault(s=>s!=null&&IsMusic(s)&&AppName(s.SourceAppUserModelId)==name);
    public bool HasAppSession(string name){try{return AppSession(name)!=null;}catch(COMException){return false;}}
    // Manda tocar e só confirma quando o app está mesmo tocando.
    public async Task<bool> PlayAppSession(string name){
        try{
            var target=AppSession(name);
            if(target==null)return false;
            if(IsPlaying(target))return true;
            await target.TryPlayAsync().AsTask().WaitAsync(TimeSpan.FromMilliseconds(900));
            await Task.Delay(400);
            return IsPlaying(target);
        }catch(Exception e) when(e is COMException or TimeoutException or InvalidOperationException){return false;}
    }
    static string Folder(Environment.SpecialFolder folder)=>Environment.GetFolderPath(folder);
    static bool HasSpotifyApp()
        =>File.Exists(Path.Combine(Folder(Environment.SpecialFolder.ApplicationData),"Spotify","Spotify.exe"))
        ||Directory.Exists(Path.Combine(Folder(Environment.SpecialFolder.LocalApplicationData),"Packages","SpotifyAB.SpotifyMusic_zpdnekdrzrea0"));
    static bool HasDeezerApp(){
        var local=Folder(Environment.SpecialFolder.LocalApplicationData);
        if(File.Exists(Path.Combine(local,"Programs","deezer-desktop","Deezer.exe")))return true;
        try{return Directory.EnumerateDirectories(Path.Combine(local,"Packages"),"Deezer.*").Any();}
        catch(Exception e) when(e is IOException or UnauthorizedAccessException){return false;}
    }

    static bool IsBrowser(GlobalSystemMediaTransportControlsSession s)
        =>browsers.Any(b=>s.SourceAppUserModelId?.Contains(b.Id,StringComparison.OrdinalIgnoreCase)==true);
    static bool IsPlaying(GlobalSystemMediaTransportControlsSession s){
        try{return s.GetPlaybackInfo()?.PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;}
        catch(Exception e) when(e is COMException or InvalidOperationException){return false;}
    }
    // O Windows não diz de que site é o vídeo. Só é tratado como YouTube quando uma janela do
    // navegador mostra esse título seguido de "YouTube"; o resultado fica guardado.
    readonly HashSet<string> youtubeTitles=[];
    public bool YouTube {get;private set;}
    delegate bool WindowCallback(nint window,nint data);
    [DllImport("user32.dll")] static extern bool EnumWindows(WindowCallback callback,nint data);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(nint window,System.Text.StringBuilder text,int max);
    bool IsYouTube(string title){
        if(string.IsNullOrWhiteSpace(title))return false;
        if(youtubeTitles.Contains(title))return true;
        bool found=false;
        var text=new System.Text.StringBuilder(512);
        EnumWindows((window,_)=>{
            text.Clear();GetWindowText(window,text,text.Capacity);
            string name=text.ToString();
            found=name.Contains(title,StringComparison.Ordinal)&&name.Contains("YouTube",StringComparison.Ordinal);
            return !found;
        },0);
        if(found){if(youtubeTitles.Count>200)youtubeTitles.Clear();youtubeTitles.Add(title);}
        else SearchTabs(title);
        return found;
    }
    // Aba escondida: procura entre todas as abas, fora da tela principal, poucas vezes por vídeo.
    readonly Dictionary<string,(int Tries,long Next)> tabSearch=[];
    async void SearchTabs(string title){
        var (tries,next)=tabSearch.GetValueOrDefault(title);
        if(tries>=4||Environment.TickCount64<next)return;
        if(tabSearch.Count>200)tabSearch.Clear();
        tabSearch[title]=(tries+1,Environment.TickCount64+5000);
        bool found=await Task.Run(()=>AbasDoNavegador.TemNoYouTube(title));
        if(!found||disposed)return;
        youtubeTitles.Add(title);
        PlaybackChanged?.Invoke();
    }

    // Há sites que mandam título com quebra de linha e emoji, que o card não consegue desenhar.
    static string OneLine(string? text){
        if(string.IsNullOrEmpty(text))return "";
        var clean=new System.Text.StringBuilder(text.Length);
        foreach(var rune in text.EnumerateRunes()){
            if(rune.Value is (>=0x1F000 and <=0x1FAFF) or 0xFE0F)continue;
            clean.Append(System.Text.Rune.IsWhiteSpace(rune)||System.Text.Rune.IsControl(rune)?" ":rune.ToString());
        }
        // Links colados no título (comuns em vídeos do X) não dizem nada no card.
        return string.Join(' ',clean.ToString().Split(' ',StringSplitOptions.RemoveEmptyEntries)
            .Where(word=>!word.StartsWith("http",StringComparison.OrdinalIgnoreCase)));
    }

    // O card começa sempre no Spotify. Só muda quando um vídeo recebe play ou é escolhido.
    bool showVideo,observed,musicWasPlaying,videoWasPlaying;
    string videoId="";
    public bool HasVideo {get;private set;}
    public void SwitchPlayer(){
        // Sem vídeo, a outra linha é o outro app de música: ele passa para o card.
        if(!HasVideo&&other!=null){pinned=musicId=other.SourceAppUserModelId;return;}
        showVideo=!Browser;
    }
    // Ouve o play de todos os tocadores, para o card trocar na hora.
    readonly List<GlobalSystemMediaTransportControlsSession> watched=[];
    void Watch(IEnumerable<GlobalSystemMediaTransportControlsSession> all){
        foreach(var s in watched){try{s.PlaybackInfoChanged-=OnAnyPlayback;}catch(COMException){}}
        watched.Clear();
        foreach(var s in all){if(s==null)continue;s.PlaybackInfoChanged+=OnAnyPlayback;watched.Add(s);}
    }
    void OnAnyPlayback(GlobalSystemMediaTransportControlsSession sender,PlaybackInfoChangedEventArgs args)=>PlaybackChanged?.Invoke();
    GlobalSystemMediaTransportControlsSession? Pick(IReadOnlyList<GlobalSystemMediaTransportControlsSession>? all){
        if(all==null)return null;
        var apps=all.Where(s=>s!=null&&IsMusic(s)).ToList();
        var music=PickMusic(apps);
        if(!AllowBrowser){Watch(apps.Count>1?apps:[]);HasVideo=showVideo=observed=false;other=OtherApp(apps,music);return music;}
        Watch(all);
        var web=all.Where(s=>s!=null&&IsBrowser(s)).ToList();
        HasVideo=web.Count>0;
        var playing=web.FirstOrDefault(IsPlaying);
        bool musicPlaying=music!=null&&IsPlaying(music);
        // O que já estava tocando ao abrir o painel não conta como um play novo.
        if(!observed){observed=true;videoWasPlaying=playing!=null;musicWasPlaying=musicPlaying;}
        if(playing!=null&&!videoWasPlaying)showVideo=true;
        if(musicPlaying&&!musicWasPlaying)showVideo=false;
        musicWasPlaying=musicPlaying;videoWasPlaying=playing!=null;
        var video=playing??web.FirstOrDefault(s=>s.SourceAppUserModelId==videoId)??web.FirstOrDefault();
        videoId=video?.SourceAppUserModelId??"";
        if(video==null)showVideo=false;
        other=!HasVideo?OtherApp(apps,music):showVideo?music:video;
        return showVideo?video:music;
    }

    GlobalSystemMediaTransportControlsSession? other;
    string otherKey="",otherMark="";
    public OtherPlayer? Other {get;private set;}
    public Bitmap? OtherCover {get;private set;}
    public Color OtherTint {get;private set;}=Color.Gray;
    void ClearOther(){Other=null;OtherCover?.Dispose();OtherCover=null;otherKey="";}
    async Task RefreshOther(){
        var target=other;
        if(target==null){ClearOther();return;}
        try{
            var info=await target.TryGetMediaPropertiesAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(2));
            if(disposed)return;
            if(info==null||string.IsNullOrWhiteSpace(info.Title)){ClearOther();return;}
            bool video=!IsMusic(target);
            Other=new(OneLine(info.Title),OneLine(info.Artist),IsPlaying(target),video,video&&IsYouTube(info.Title),video?"":AppName(target.SourceAppUserModelId));
            var key=info.Title+"|"+info.Artist;
            if(key==otherKey&&OtherCover!=null&&!video)return;
            if(key!=otherKey){OtherCover?.Dispose();OtherCover=null;otherKey=key;}
            if(info.Thumbnail is not {} thumbnail)return;
            using var source=await thumbnail.OpenReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(2));
            if(disposed||source==null||source.Size is 0 or >2097152)return;
            using var stream=source.AsStreamForRead();
            using var data=new MemoryStream();
            await stream.CopyToAsync(data).WaitAsync(TimeSpan.FromSeconds(2));
            if(disposed)return;
            var mark=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(data.ToArray()));
            if(OtherCover!=null&&mark==otherMark)return;
            data.Position=0;
            using var image=Image.FromStream(data);
            OtherCover?.Dispose();OtherCover=Thumb(image,video);otherMark=mark;
            // Cor da capa só para o Spotify: a miniatura de vídeo nunca pinta nada.
            OtherTint=video?Color.Gray:Dominant(OtherCover);
        }catch(Exception e) when(e is COMException or TimeoutException or IOException or ArgumentException or InvalidOperationException){ClearOther();}
    }
    // Imagem do navegador aparece inteira: o que sobra do quadrado recebe a própria imagem desfocada.
    // Logo de fundo transparente (o site não mandou capa) fica menor, sobre um fundo claro.
    static void FitWebArt(Graphics g,Image image,int size){
        g.PixelOffsetMode=PixelOffsetMode.HighQuality;
        using var corners=new Bitmap(image);
        bool logo=corners.GetPixel(0,0).A<128&&corners.GetPixel(corners.Width-1,0).A<128;
        float scale=Math.Min((float)size/image.Width,(float)size/image.Height);
        if(logo){
            using var back=new SolidBrush(Color.FromArgb(46,255,255,255));
            g.FillRectangle(back,0,0,size,size);
            scale*=.66f;
        }else{
            using var tiny=new Bitmap(10,10);
            using(var t=Graphics.FromImage(tiny)){t.InterpolationMode=InterpolationMode.HighQualityBilinear;t.DrawImage(image,0,0,10,10);}
            using var edges=new System.Drawing.Imaging.ImageAttributes();
            edges.SetWrapMode(WrapMode.TileFlipXY);
            g.DrawImage(tiny,new Rectangle(0,0,size,size),0,0,10,10,GraphicsUnit.Pixel,edges);
            using var shade=new SolidBrush(Color.FromArgb(110,0,0,0));
            g.FillRectangle(shade,0,0,size,size);
        }
        float width=image.Width*scale,height=image.Height*scale;
        g.DrawImage(image,(size-width)/2,(size-height)/2,width,height);
    }
    // Miniatura quadrada de cantos redondos.
    static Bitmap Thumb(Image image,bool fill){
        const int size=132;
        using var scaled=new Bitmap(size,size,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using(var g=Graphics.FromImage(scaled)){
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            float x=(float)size/image.Width,y=(float)size/image.Height,scale=Math.Min(x,y);
            if(fill)FitWebArt(g,image,size);
            else g.DrawImage(image,(size-image.Width*scale)/2,(size-image.Height*scale)/2,image.Width*scale,image.Height*scale);
        }
        var result=new Bitmap(size,size,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using(var g=Graphics.FromImage(result))
        using(var shape=RoundedButton.Rounded(new Rectangle(0,0,size,size),28))
        using(var art=new TextureBrush(scaled)){
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.FillPath(art,shape);
        }
        return result;
    }
    public (float Fraction,TimeSpan Position,TimeSpan Duration)? OtherTimeline(){
        if(other==null||Other==null)return null;
        try{
            var timeline=other.GetTimelineProperties();
            if(timeline==null)return null;
            var duration=timeline.EndTime-timeline.StartTime;
            if(duration<=TimeSpan.Zero)return null;
            var position=timeline.Position-timeline.StartTime;
            if(Other.Playing)position+=DateTimeOffset.UtcNow-timeline.LastUpdatedTime;
            // Logo após avançar, o Windows ainda informa a posição antiga por um instante.
            var since=DateTimeOffset.UtcNow-otherSeekAt;
            if(otherSeekTitle==Other.Title&&since.TotalSeconds<2)position=Other.Playing?otherSeek+since:otherSeek;
            position=position<TimeSpan.Zero?TimeSpan.Zero:position>duration?duration:position;
            return (Math.Clamp((float)(position.TotalSeconds/duration.TotalSeconds),0,1),position,duration);
        }catch(COMException){return null;}
    }
    // Processo do tocador da outra linha, para a roda mexer no volume certo.
    public string? OtherProcess{get{
        try{
            var id=other?.SourceAppUserModelId;
            if(id==null)return null;
            return IsMusicId(id)?(IsDeezerId(id)?"Deezer":"Spotify"):browsers.FirstOrDefault(b=>id.Contains(b.Id,StringComparison.OrdinalIgnoreCase)).Process;
        }catch(COMException){return null;}
    }}
    TimeSpan otherSeek;
    DateTimeOffset otherSeekAt;
    string otherSeekTitle="";
    public async Task<bool> SeekOther(double seconds){
        var target=other;
        if(target==null||OtherTimeline() is not {} time)return false;
        var position=time.Position+TimeSpan.FromSeconds(seconds);
        var last=time.Duration-TimeSpan.FromSeconds(1);
        if(position>last)position=last;
        if(position<TimeSpan.Zero)position=TimeSpan.Zero;
        otherSeek=position;otherSeekAt=DateTimeOffset.UtcNow;otherSeekTitle=Other?.Title??"";
        try{
            var start=target.GetTimelineProperties().StartTime;
            return await target.TryChangePlaybackPositionAsync((start+position).Ticks).AsTask().WaitAsync(TimeSpan.FromMilliseconds(650));
        }catch(Exception e) when(e is COMException or TimeoutException or InvalidOperationException){return false;}
    }
    // Vídeo solto não tem próximo nem anterior; o navegador informa isso.
    public bool CanSkip(bool next){
        try{var controls=session?.GetPlaybackInfo()?.Controls;return controls==null||(next?controls.IsNextEnabled:controls.IsPreviousEnabled);}
        catch(COMException){return true;}
    }
    public async Task<bool> ToggleOther(){
        var target=other;
        if(target==null)return false;
        try{
            bool before=IsPlaying(target);
            if(!await target.TryTogglePlayPauseAsync().AsTask().WaitAsync(TimeSpan.FromMilliseconds(650)))return false;
            // Aceitar não basta: um vídeo travado no navegador responde "sim" e continua igual.
            for(int i=0;i<25&&!disposed;i++){
                if(IsPlaying(target)!=before)return true;
                await Task.Delay(65);
            }
            return false;
        }catch(Exception e) when(e is COMException or TimeoutException or InvalidOperationException){return false;}
    }
}
