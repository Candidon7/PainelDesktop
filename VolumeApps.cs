using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Text;

// Volume de cada programa, como no misturador do Windows, dentro da janela de Volume.

internal enum AppKind{Music,Browser,Game,Other}
internal sealed record AppVolume(string Key,string Name,AppKind Kind,int Volume,bool Muted,bool Active);

internal sealed partial class SystemAudio {
    readonly Dictionary<int,(string Key,string Name,AppKind Kind)> knownApps=[];

    // Uma entrada por programa: um navegador abre várias sessões e todas mudam juntas.
    internal List<AppVolume> ReadApps(){
        var found=new Dictionary<string,AppVolume>();
        ForEachApp((app,session,active)=>{
            if(session.GetMasterVolume(out float level)<0||session.GetMute(out bool muted)<0)return;
            var item=new AppVolume(app.Key,app.Name,app.Kind,(int)Math.Round(level*100),muted,active);
            found[app.Key]=found.TryGetValue(app.Key,out var old)
                ?old with{Volume=Math.Max(old.Volume,item.Volume),Muted=old.Muted&&muted,Active=old.Active||active}
                :item;
        });
        var list=found.Values.OrderBy(a=>a.Kind).ThenBy(a=>a.Name,StringComparer.OrdinalIgnoreCase).ToList();
        // Com um navegador só, o nome genérico é mais claro.
        if(list.Count(a=>a.Kind==AppKind.Browser)==1){
            int i=list.FindIndex(a=>a.Kind==AppKind.Browser);
            list[i]=list[i] with{Name="Navegador"};
        }
        return list;
    }

    // Muda o volume ou o mudo de um programa. Aumentar também tira do mudo, como no volume do sistema.
    internal void SetApp(string key,int? volume,bool? muted){
        ForEachApp((app,session,_)=>{
            if(app.Key!=key)return;
            var context=Guid.Empty;
            if(volume is int wanted){
                if(session.GetMasterVolume(out float before)>=0&&wanted>Math.Round(before*100))session.SetMute(false,ref context);
                session.SetMasterVolume(Math.Clamp(wanted,0,100)/100f,ref context);
            }
            if(muted is bool mute)session.SetMute(mute,ref context);
        });
    }

    void ForEachApp(Action<(string Key,string Name,AppKind Kind),ISimpleVolume,bool> visit){
        IDevice? device=null;
        object? manager=null;
        IListSessions? list=null;
        try{
            if(Enumerator.GetDefaultAudioEndpoint(0,1,out device)<0)return;
            if(device.Activate(typeof(ISessions).GUID,23,0,out manager)<0||manager is not ISessions sessions)return;
            sessions.GetSessionEnumerator(out list);if(list==null)return;
            list.GetCount(out int count);
            for(int i=0;i<count;i++){
                ISession? entry=null;
                try{
                    list.GetSession(i,out entry);
                    if(entry is not ISimpleVolume session)continue;
                    // Estado 2 = sessão encerrada.
                    if(entry.GetState(out int state)<0||state==2)continue;
                    entry.GetProcessId(out int pid);
                    // Processo 0 são os sons do sistema.
                    if(pid==0||pid==Environment.ProcessId||Describe(pid) is not {} app)continue;
                    visit(app,session,state==1);
                }catch(COMException){}
                finally{Release(entry);}
            }
        }catch(COMException){}finally{Release(list);Release(manager);Release(device);}
    }

    (string Key,string Name,AppKind Kind)? Describe(int pid){
        if(knownApps.TryGetValue(pid,out var known))return known;
        string process;
        try{using var found=Process.GetProcessById(pid);process=found.ProcessName;}
        catch(ArgumentException){return null;}
        catch(InvalidOperationException){return null;}
        var key=process.ToLowerInvariant();
        // O próprio painel não entra na lista, mesmo com outra cópia aberta.
        if(key=="paineldesktop")return null;
        var path=ImagePath(pid);
        var app=key switch{
            "spotify"=>(key,"Spotify",AppKind.Music),
            "deezer"=>(key,"Deezer",AppKind.Music),
            "chrome"=>(key,"Chrome",AppKind.Browser),
            "msedge"=>(key,"Edge",AppKind.Browser),
            "firefox"=>(key,"Firefox",AppKind.Browser),
            "brave"=>(key,"Brave",AppKind.Browser),
            "opera"=>(key,"Opera",AppKind.Browser),
            "vivaldi"=>(key,"Vivaldi",AppKind.Browser),
            "steamwebhelper"=>(key,"Steam",AppKind.Other),
            "discord"=>(key,"Discord",AppKind.Other),
            _=>(key,FriendlyName(path,process),IsGamePath(path)?AppKind.Game:AppKind.Other)
        };
        knownApps[pid]=app;
        return app;
    }

    static readonly string[] gameFolders=[@"\steamapps\common\",@"\Epic Games\",@"\XboxGames\",@"\Riot Games\",
        @"\Ubisoft Game Launcher\games\",@"\EA Games\",@"\GOG Galaxy\Games\",@"\Games\"];
    static bool IsGamePath(string path)=>gameFolders.Any(folder=>path.Contains(folder,StringComparison.OrdinalIgnoreCase));

    static string FriendlyName(string path,string process){
        try{
            if(path.Length>0){
                var description=FileVersionInfo.GetVersionInfo(path).FileDescription?.Trim();
                if(!string.IsNullOrEmpty(description)&&description.Length<=32)return description;
            }
        }catch(IOException){}catch(ArgumentException){}catch(UnauthorizedAccessException){}
        return process;
    }

    // Funciona também com jogos protegidos, em que o Process.MainModule dá acesso negado.
    static string ImagePath(int pid){
        nint handle=OpenProcess(0x1000,false,pid);
        if(handle==0)return "";
        try{
            var buffer=new StringBuilder(1024);
            int size=buffer.Capacity;
            return QueryFullProcessImageName(handle,0,buffer,ref size)?buffer.ToString():"";
        }finally{CloseHandle(handle);}
    }
    [DllImport("kernel32")]static extern nint OpenProcess(int access,bool inherit,int pid);
    [DllImport("kernel32",EntryPoint="QueryFullProcessImageNameW",CharSet=CharSet.Unicode)]static extern bool QueryFullProcessImageName(nint process,int flags,StringBuilder name,ref int size);
    [DllImport("kernel32")]static extern bool CloseHandle(nint handle);
}

// Toda a conversa com o áudio dos programas fica numa thread própria: a tela só lê a última lista e
// deixa o pedido. Áudio na thread da tela já travou o painel.
internal sealed class Misturador : IDisposable {
    readonly ConcurrentDictionary<string,int> volumes=new();
    readonly ConcurrentDictionary<string,bool> mutes=new();
    readonly ManualResetEventSlim first=new();
    volatile IReadOnlyList<AppVolume> apps=[];
    volatile bool stop;
    readonly ConcurrentQueue<Action<SystemAudio>> requests=new();
    volatile MicState mics=new([],null,false);
    // Muda de objeto só quando o áudio é lido de novo, então a tela sabe quando há novidade.
    internal MicState Mics=>mics;
    internal void SelectMic(string id)=>requests.Enqueue(audio=>audio.Select(id));
    internal void MuteMics(bool muted)=>requests.Enqueue(audio=>audio.MuteMics(muted));
    internal Misturador(){
        new Thread(Work){IsBackground=true,Name="Volume por aplicativo"}.Start();
        // Espera curta, para a janela já abrir do tamanho certo.
        first.Wait(300);
    }
    internal IReadOnlyList<AppVolume> Apps=>apps;
    internal void SetVolume(string key,int value)=>volumes[key]=value;
    internal void SetMute(string key,bool muted)=>mutes[key]=muted;
    void Work(){
        using var audio=new SystemAudio();
        int ticks=0;
        while(!stop){
            // Pedido de microfone: lê de novo logo em seguida, para a tela confirmar o que valeu.
            if(!requests.IsEmpty)ticks=0;
            Run(()=>Apply(audio));
            if(ticks++%10==0){
                Run(()=>apps=audio.ReadApps());
                Run(()=>mics=audio.ReadMics());
            }
            first.Set();
            Thread.Sleep(50);
        }
        // O último pedido feito antes de fechar a janela também vale.
        Run(()=>Apply(audio));
    }
    void Apply(SystemAudio audio){
        while(requests.TryDequeue(out var request))Run(()=>request(audio));
        foreach(var key in volumes.Keys)if(volumes.TryRemove(key,out int value))audio.SetApp(key,value,null);
        foreach(var key in mutes.Keys)if(mutes.TryRemove(key,out bool muted))audio.SetApp(key,null,muted);
    }
    static void Run(Action action){
        try{action();}
        catch(Exception e) when(e is COMException or InvalidCastException or InvalidOperationException or ArgumentException or Win32Exception){}
    }
    // Só avisa: quem desenha nunca espera o áudio responder.
    public void Dispose()=>stop=true;
}

// Uma linha por programa: ícone (clique = mudo), nome, barra e porcentagem.
internal sealed class AppVolumeList : Control {
    internal const int RowHeight=40;
    readonly List<AppVolume> rows=[];
    readonly Dictionary<string,long> touched=[];
    int capacity,dragging=-1,hovered=-1;
    VolumeWheel wheel;
    internal Relief? Skin;
    internal SoundPaint Paint2=SoundPaint.Default;
    internal Action<string,int>? VolumeChanged;
    internal Action<string,bool>? MuteChanged;

    public AppVolumeList(){
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|
            ControlStyles.Selectable|ControlStyles.SupportsTransparentBackColor,true);
        BackColor=Color.Transparent;AccessibleName="Volume por aplicativo";Cursor=Cursors.Hand;
    }

    // Quando há mais programas do que linhas, ficam os que estão tocando.
    internal int Start(IReadOnlyList<AppVolume> apps,int limit){
        capacity=limit;
        rows.Clear();
        rows.AddRange(apps.OrderByDescending(a=>a.Active).ThenBy(a=>a.Kind).Take(capacity).OrderBy(a=>a.Kind).ThenBy(a=>a.Name));
        return rows.Count;
    }

    // Programa que começa a tocar com a janela aberta ganha a sua linha. Devolve quantas há agora.
    internal int Update(IReadOnlyList<AppVolume> apps){
        bool changed=false;
        for(int i=rows.Count-1;i>=0;i--){
            var row=rows[i];
            var now=apps.FirstOrDefault(a=>a.Key==row.Key);
            if(now==null){
                if(dragging<0){rows.RemoveAt(i);changed=true;}
                continue;
            }
            // Logo depois de mexer, vale o que está na tela até o Windows confirmar.
            if(dragging==i||touched.TryGetValue(row.Key,out long at)&&Environment.TickCount64-at<900)continue;
            if(now!=row){rows[i]=now;changed=true;}
        }
        foreach(var app in apps){
            if(rows.Count>=capacity)break;
            if(rows.Any(r=>r.Key==app.Key))continue;
            rows.Add(app);changed=true;
        }
        if(changed)Invalidate();
        return rows.Count;
    }

    int D(int n)=>(int)Math.Round(n*DeviceDpi/96f);
    int RailLeft=>D(160);
    int RailRight=>Width-D(60);
    int Row(int y){int i=y/D(RowHeight);return y>=0&&i<rows.Count?i:-1;}

    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);
        var g=e.Graphics;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using var glyph=new Font("Segoe MDL2 Assets",13F);
        using var name=new Font("Segoe UI",10F,FontStyle.Bold);
        using var number=new Font("Segoe UI",10F);
        var accent=Skin?.Accent??Paint2.Accent;
        var quiet=Skin?.Muted??Paint2.Quiet;
        const TextFormatFlags flags=TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix;
        for(int i=0;i<rows.Count;i++){
            var row=rows[i];
            int top=i*D(RowHeight),height=D(RowHeight),middle=top+height/2;
            var icon=row.Muted?"\uE74F":row.Kind switch{AppKind.Music=>"\uE8D6",AppKind.Browser=>"\uE774",AppKind.Game=>"\uE7FC",_=>"\uE767"};
            TextRenderer.DrawText(g,icon,glyph,new Rectangle(0,top,D(40),height),row.Muted?quiet:accent,flags|TextFormatFlags.HorizontalCenter);
            TextRenderer.DrawText(g,row.Name,name,new Rectangle(D(46),top,RailLeft-D(56),height),row.Muted?quiet:ForeColor,flags);
            var rail=new RectangleF(RailLeft,middle-D(4),Math.Max(1,RailRight-RailLeft),D(8));
            if(Skin!=null)Skin.Inset(g,rail,D(4),1.6f*DeviceDpi/96f);
            else{
                using var back=RoundedButton.Rounded(Rectangle.Round(rail),D(4));
                using var fill=new SolidBrush(Paint2.Rail);
                g.FillPath(fill,back);
            }
            float end=rail.Left+rail.Width*row.Volume/100f;
            if(end-rail.Left>=1){
                using var line=new Pen(row.Muted?Color.FromArgb(120,quiet):accent,D(4)){StartCap=LineCap.Round,EndCap=LineCap.Round};
                g.DrawLine(line,rail.Left+D(3),middle,Math.Max(rail.Left+D(3),end-D(2)),middle);
            }
            float knob=D(i==hovered||i==dragging?9:7);
            var circle=new RectangleF(end-knob,middle-knob,2*knob,2*knob);
            if(Skin!=null){
                Skin.Raised(g,circle,knob,2.2f*DeviceDpi/96f);
                using var dot=new SolidBrush(row.Muted?quiet:accent);
                g.FillEllipse(dot,end-knob/3,middle-knob/3,knob*2/3,knob*2/3);
            }else{
                using var white=new SolidBrush(row.Muted?quiet:Paint2.Ink);
                g.FillEllipse(white,circle);
            }
            TextRenderer.DrawText(g,row.Muted?"Mudo":row.Volume+"%",number,new Rectangle(Width-D(48),top,D(48),height),row.Muted?quiet:ForeColor,flags|TextFormatFlags.Right);
        }
    }

    void Change(int index,int volume){
        var row=rows[index];
        volume=Math.Clamp(volume,0,100);
        touched[row.Key]=Environment.TickCount64;
        if(volume==row.Volume)return;
        rows[index]=row with{Volume=volume,Muted=row.Muted&&volume<=row.Volume};
        VolumeChanged?.Invoke(row.Key,volume);
        Invalidate();
    }
    void DragTo(int x)=>Change(dragging,(int)Math.Round(100.0*(x-RailLeft)/Math.Max(1,RailRight-RailLeft)));

    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);
        int i=Row(e.Y);
        if(e.Button!=MouseButtons.Left||i<0)return;
        Focus();
        if(e.X<D(44)){
            var row=rows[i];
            rows[i]=row with{Muted=!row.Muted};
            touched[row.Key]=Environment.TickCount64;
            MuteChanged?.Invoke(row.Key,!row.Muted);
            Invalidate();
        }else if(e.X>=RailLeft-D(10)&&e.X<=RailRight+D(10)){
            dragging=i;Capture=true;DragTo(e.X);
        }
    }
    protected override void OnMouseMove(MouseEventArgs e){
        base.OnMouseMove(e);
        if(dragging>=0){DragTo(e.X);return;}
        int i=Row(e.Y);
        if(i!=hovered){hovered=i;Invalidate();}
    }
    protected override void OnMouseUp(MouseEventArgs e){
        base.OnMouseUp(e);
        if(dragging>=0){dragging=-1;Capture=false;Invalidate();}
    }
    protected override void OnMouseLeave(EventArgs e){
        base.OnMouseLeave(e);
        if(hovered>=0){hovered=-1;Invalidate();}
    }
    protected override void OnMouseWheel(MouseEventArgs e){
        int i=Row(e.Y);
        if(i>=0){
            int change=wheel.Consume(e.Delta);
            if(change!=0)Change(i,rows[i].Volume+change);
        }
        if(e is HandledMouseEventArgs handled)handled.Handled=true;
    }
}
