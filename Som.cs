using System.Runtime.InteropServices;

internal sealed record SoundDevice(string Id,string Name);
internal sealed record SoundState(int Volume,bool Muted,string? Device,string? OutputName=null);
internal sealed partial class SystemAudio : IDisposable {
    static readonly Guid EnumeratorClass=new("BCDE0395-E52F-467C-8E3D-C4579291692E");
    static readonly Guid VolumeInterface=new("5CDF2C82-841E-4546-9722-0CF74078229A");
    static readonly Guid PolicyClass=new("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9");
    IDeviceEnumerator? enumerator;
    IEndpointVolume? endpoint;
    string? current,outputName;
    IDeviceEnumerator Enumerator=>enumerator??=(IDeviceEnumerator)Activator.CreateInstance(Type.GetTypeFromCLSID(EnumeratorClass,true)!)!;
    static void Check(int hr){if(hr<0)Marshal.ThrowExceptionForHR(hr);}
    static void Release(object? obj){if(obj!=null && Marshal.IsComObject(obj))Marshal.ReleaseComObject(obj);}
    IEndpointVolume Volume(){
        Check(Enumerator.GetDefaultAudioEndpoint(0,1,out var device));
        try{
            Check(device.GetId(out var id));
            if(endpoint!=null && id==current)return endpoint;
            DisconnectMeter();Release(endpoint);endpoint=null;current=null;
            Check(device.Activate(VolumeInterface,23,0,out var obj));
            endpoint=(IEndpointVolume)obj;current=id;
            try{outputName=DeviceName(device,id);}catch(COMException){outputName=null;}
            return endpoint;
        }finally{Release(device);}
    }
    internal static bool IsHeadset(string? name)=>name!=null &&
        new[]{"JBL","fone","headset","headphone"}.Any(word=>name.Contains(word,StringComparison.OrdinalIgnoreCase));
    public SoundState Read(){
        try{
            var volume=Volume();
            Check(volume.GetMasterVolumeLevelScalar(out var scalar));
            Check(volume.GetMute(out bool muted));
            return new((int)Math.Round(scalar*100),muted,current,outputName);
        }catch(COMException){
            // O áudio do Windows pode cair e voltar: larga a conexão velha para a próxima leitura abrir outra.
            try{DisconnectMeter();Release(endpoint);}catch(COMException){}
            endpoint=null;current=null;
            return new(0,false,null);
        }
    }
    // Aumentar o volume também tira do mudo, como as teclas do Windows.
    public void SetVolume(int value){
        var device=Volume();
        Check(device.GetMasterVolumeLevelScalar(out float before));
        Check(device.SetMasterVolumeLevelScalar(Math.Clamp(value,0,100)/100f,Guid.Empty));
        if(value>Math.Round(before*100))Check(device.SetMute(false,Guid.Empty));
    }
    public void ToggleMute(){
        var device=Volume();Check(device.GetMute(out bool old));Check(device.SetMute(!old,Guid.Empty));
    }
    public List<SoundDevice> Outputs()=>Endpoints(0);
    // flow: 0 = saídas, 1 = microfones; só os ativos e conectados.
    List<SoundDevice> Endpoints(int flow){
        var result=new List<SoundDevice>();
        Check(Enumerator.EnumAudioEndpoints(flow,1,out var devices));
        try{
            Check(devices.GetCount(out uint count));
            for(uint i=0;i<count;i++){
                Check(devices.Item(i,out var dev));
                try{
                    Check(dev.GetId(out var id));
                    result.Add(new(id,DeviceName(dev,id)));
                }finally{Release(dev);}
            }
        }finally{Release(devices);}
        return result;
    }
    static string DeviceName(IDevice device,string id){
        Check(device.OpenPropertyStore(0,out var props));
        try{
            var key=new Key{Format=new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"),Id=14};
            Check(props.GetValue(ref key,out var name));
            try{return name.Kind==31?Marshal.PtrToStringUni(name.Pointer)??id:id;}
            finally{PropVariantClear(ref name);}
        }finally{Release(props);}
    }
    public void Select(string id){
        var policy=(IPolicy)Activator.CreateInstance(Type.GetTypeFromCLSID(PolicyClass,true)!)!;
        try{
            Check(policy.SetDefaultEndpoint(id,1));
            Check(policy.SetDefaultEndpoint(id,0));
            Check(policy.SetDefaultEndpoint(id,2));
        }finally{Release(policy);}
    }
    [ComImport,Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISessions {
        void Slot0();void Slot1();
        void GetSessionEnumerator(out IListSessions list);
    }
    [ComImport,Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IListSessions {
        void GetCount(out int count);
        void GetSession(int index,out ISession session);
    }
    [ComImport,Guid("bfb7ff88-7239-4fc9-8fa2-07c950be9c6d"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISession {
        [PreserveSig]int GetState(out int state);
        void Slot1();void Slot2();void Slot3();void Slot4();void Slot5();void Slot6();void Slot7();void Slot8();void Slot9();void Slot10();
        void GetProcessId(out int pid);
    }
    [ComImport,Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPeak { void GetPeakValue(out float peak); }
    IPeak? outputMeter;
    public void DisconnectMeter(){Release(outputMeter);outputMeter=null;}
    public float OutputLevel(){
        try{
            if(outputMeter==null){
                Check(Enumerator.GetDefaultAudioEndpoint(0,1,out var device));
                try{Check(device.Activate(typeof(IPeak).GUID,23,0,out var obj));outputMeter=(IPeak)obj;}
                finally{Release(device);}
            }
            outputMeter.GetPeakValue(out float peak);return Math.Clamp(peak,0,1);
        }catch(COMException){DisconnectMeter();return 0;}
    }
    readonly List<IPeak> meters=[];
    void ClearMeters(){
        foreach(var meter in meters)Release(meter);
        meters.Clear();
    }
    // Programa mostrado no card de música: o Spotify ou o navegador.
    public string Player="Spotify";
    public void FindSpotify(){
        ClearMeters();
        IDevice? device=null;
        object? manager=null;
        IListSessions? list=null;
        try{
            Check(Enumerator.GetDefaultAudioEndpoint(0,1,out device));
            Check(device.Activate(typeof(ISessions).GUID,23,0,out manager));
            if(manager is not ISessions sessions)return; sessions.GetSessionEnumerator(out list);if(list==null)return;
            list.GetCount(out int count);
            for(int i=0;i<count;i++){
                list.GetSession(i,out var entry);if(entry==null)continue;
                try{
                    entry.GetProcessId(out int pid);
                    using var process=System.Diagnostics.Process.GetProcessById(pid);
                    if(process.ProcessName.Equals(Player,StringComparison.OrdinalIgnoreCase)&&entry is IPeak peak){
                        meters.Add(peak);
                        continue;
                    }
                }catch(ArgumentException){}catch(InvalidOperationException){}
                Release(entry);
            }
        }catch(COMException){}finally{Release(list);Release(manager);Release(device);}
    }
    public float SpotifyPeak(){
        float value=0;
        foreach(var meter in meters){
            try{meter.GetPeakValue(out float peak);value=Math.Max(value,peak);}
            catch(COMException){}
        }
        return value;
    }
    public void Dispose(){ClearMeters();DisconnectMeter();Release(endpoint);endpoint=null;Release(enumerator);enumerator=null;}
    [DllImport("ole32")]static extern int PropVariantClear(ref Variant value);
    [StructLayout(LayoutKind.Sequential)] struct Key{public Guid Format;public int Id;}
    [StructLayout(LayoutKind.Explicit,Size=24)] struct Variant{[FieldOffset(0)]public ushort Kind;[FieldOffset(8)]public nint Pointer;}
    [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDeviceEnumerator{
        [PreserveSig]int EnumAudioEndpoints(int flow,uint mask,out IDevices devices);
        [PreserveSig]int GetDefaultAudioEndpoint(int flow,int role,out IDevice device);
    }
    [ComImport,Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevices{
        [PreserveSig]int GetCount(out uint count);
        [PreserveSig]int Item(uint i,out IDevice device);
    }
    [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevice{
        [PreserveSig]int Activate(in Guid id,uint context,nint activation,[MarshalAs(UnmanagedType.IUnknown)]out object obj);
        [PreserveSig]int OpenPropertyStore(uint access,out IProperties store);
        [PreserveSig]int GetId([MarshalAs(UnmanagedType.LPWStr)]out string id);
    }
    [ComImport,Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IProperties{
        [PreserveSig]int GetCount(out uint count);
        [PreserveSig]int GetAt(uint index,out Key key);
        [PreserveSig]int GetValue(ref Key key,out Variant value);
    }
    [ComImport,Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IEndpointVolume{
        void Register();void Unregister();void ChannelCount();void SetMasterVolumeLevel();
        [PreserveSig]int SetMasterVolumeLevelScalar(float value,in Guid context);
        void GetMasterVolumeLevel();
        [PreserveSig]int GetMasterVolumeLevelScalar(out float value);
        void SetChannelVolumeLevel();void SetChannelVolumeLevelScalar();void GetChannelVolumeLevel();void GetChannelVolumeLevelScalar();
        [PreserveSig]int SetMute([MarshalAs(UnmanagedType.Bool)]bool muted,in Guid context);
        [PreserveSig]int GetMute([MarshalAs(UnmanagedType.Bool)]out bool muted);
    }
    [ComImport,Guid("F8679F50-850A-41CF-9C72-430F290290C8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPolicy{
        void Slot0();void Slot1();void Slot2();void Slot3();void Slot4();
        void Slot5();void Slot6();void Slot7();void Slot8();void Slot9();
        [PreserveSig]int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)]string id,int role);
    }
}

// Fora do relevo, o painel de som usa a cor do tema, como o menu Jogos; os tons saem dela.
internal sealed record SoundPaint(Color Tint,Color Ink){
    internal static readonly SoundPaint Default=new(Color.FromArgb(24,39,59),Color.FromArgb(240,245,252));
    static Color Mix(Color a,Color b,float t)=>Color.FromArgb((int)(a.R+(b.R-a.R)*t),(int)(a.G+(b.G-a.G)*t),(int)(a.B+(b.B-a.B)*t));
    // Puxa o fundo na direção da letra: clareia no escuro e escurece no claro.
    internal Color Tone(float t)=>Mix(Tint,Ink,t);
    internal Color Quiet=>Mix(Ink,Tint,.3f);
    internal Color Accent=>Tint.GetBrightness()>.68f?Color.FromArgb(0,122,108):Color.FromArgb(113,237,211);
    internal Color Rail=>Color.FromArgb(55,Ink);
}

internal sealed class SoundPanel : Form {
    readonly SystemAudio audio;
    readonly Action changed;
    readonly VolumeSlider slider=new(){Dock=DockStyle.Fill};
    readonly Label percent=new(){Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleRight};
    readonly MuteSoundButton mute=new();
    readonly SoundOutputList outputs=new(){Dock=DockStyle.Fill,BorderStyle=BorderStyle.None,DisplayMember="Name"};
    readonly SoundOutputList microphones=new(){Dock=DockStyle.Fill,BorderStyle=BorderStyle.None,DisplayMember="Name",Visible=false};
    // As duas listas ocupam o mesmo lugar; a aba escolhe qual aparece.
    readonly Panel lists=new(){Dock=DockStyle.Fill,BackColor=Color.Transparent};
    readonly SoundTabs tabs=new(){Dock=DockStyle.Fill,Margin=Padding.Empty};
    MicState? shownMics;
    readonly Label notice=new(){Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft};
    readonly System.Windows.Forms.Timer pointerTimer=new(){Interval=25};
    int hoveredOutput=-1;
    bool syncing, pointerEntered, clickedOutside;
    int outsideTicks;
    long openedAt;
    const double targetOpacity=1;
    Bitmap? surface;
    readonly SoundHeader header=new(){BackColor=Color.Transparent,Dock=DockStyle.Fill,Margin=Padding.Empty};
    readonly Espectro spectrum;
    readonly ToolTip graphHint=new();
    // Avisa quem guarda as preferências quando o clique troca barras por onda.
    internal Action<int>? GraphChanged;
    internal void SetGraph(int style){spectrum.Estilo=Math.Clamp(style,0,2);header.Invalidate();}
    string? soundDevice;
    bool soundMuted;
    float activity;
    int finish;
    readonly TableLayoutPanel layout;
    readonly Misturador mixer;
    readonly AppVolumeList apps=new(){Dock=DockStyle.Fill,Margin=Padding.Empty};
    public SoundPanel(SystemAudio system, Rectangle anchor, Action onChanged){
        audio=system;changed=onChanged;spectrum=new();mixer=new();
        Text="Som";Font=new Font("Segoe UI",10F);BackColor=Color.FromArgb(24,39,59);ForeColor=Color.FromArgb(240,245,252);
        FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;KeyPreview=true;
        int frame=0;
        pointerTimer.Tick+=(_,_)=>{
            slider.EaseVolume();
            if(spectrum.Update(soundDevice,soundMuted)){
                activity=spectrum.Activity;
                int left=(int)(140*header.DeviceDpi/96f);
                header.Invalidate(new Rectangle(left,0,header.Width-left,header.Height));
            }
            if(++frame%2==0)slider.UpdateMeter(spectrum.OutputLevel);
            if(frame%20==0&&!slider.Capture)RefreshSound(false);
            // Só depois da mola de abertura, que também mexe na posição.
            if(frame%8==0&&frame>=16)RefreshApps();
            if(frame%8==0)RefreshMics();
            if(Opacity<targetOpacity){
                double t=Math.Clamp(System.Diagnostics.Stopwatch.GetElapsedTime(openedAt).TotalMilliseconds/140,0,1);
                Opacity=targetOpacity*(1-.24*Math.Pow(1-t,3));
            }
            var pointer=Cursor.Position;
            if(Bounds.Contains(pointer)){
                pointerEntered=true;
                outsideTicks=0;clickedOutside=false;
            }else if(MouseButtons!=MouseButtons.None){
                // Fecha só depois de soltar o botão: fechar no meio do clique atrapalhava o play e pause da barra.
                if(!anchor.Contains(pointer) && !slider.Capture && !apps.Capture)clickedOutside=true;
            }else if(clickedOutside || pointerEntered && ++outsideTicks>=20)Close();
        };
        var overList=new OverList(message=>ListInput(message,Cursor.Position));
        Shown+=(_,_)=>Application.AddMessageFilter(overList);
        FormClosed+=(_,_)=>Application.RemoveMessageFilter(overList);
        Shown+=(_,_)=>pointerTimer.Start();
        FormClosed+=(_,_)=>{pointerTimer.Dispose();spectrum.Dispose();mixer.Dispose();graphHint.Dispose();};
        Deactivate+=(_,_)=>Close();
        KeyDown+=(_,e)=>{if(e.KeyCode==Keys.Escape){e.SuppressKeyPress=true;Close();}};
        StartPosition=FormStartPosition.Manual;AutoScaleMode=AutoScaleMode.None;
        int D(int n)=>(int)Math.Round(n*DeviceDpi/96f);
        ClientSize=new(D(420),D(530));
        layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=7,Padding=new Padding(D(14))};
        layout.RowStyles.Add(new(SizeType.Absolute,D(58)));layout.RowStyles.Add(new(SizeType.Absolute,D(156)));
        // Aplicativos: título e linhas; a altura sai de quantos programas há (ver o fim do construtor).
        layout.RowStyles.Add(new(SizeType.Absolute,0));layout.RowStyles.Add(new(SizeType.Absolute,0));
        layout.RowStyles.Add(new(SizeType.Absolute,D(44)));
        layout.RowStyles.Add(new(SizeType.Percent,100));layout.RowStyles.Add(new(SizeType.Absolute,D(22)));
        layout.Paint+=(_,e)=>{
            if(relief!=null)return;
            e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var border=RoundedButton.Rounded(Rectangle.Inflate(layout.ClientRectangle,-1,-1),D(20));
            using var rim=new Pen(Color.FromArgb(finish switch{2=>174,1=>102,_=>40},210,232,255),1.5f);
            e.Graphics.DrawPath(rim,border);
        };
        header.Paint+=(_,e)=>{
            float k=header.DeviceDpi/96f;
            using var title=new Font("Segoe UI",17,FontStyle.Bold);
            TextRenderer.DrawText(e.Graphics,"Volume",title,new Rectangle((int)(3*k),0,(int)(140*k),header.Height),ForeColor,TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
            e.Graphics.ScaleTransform(k,k);
            // Com som, a onda fica ao fundo e as barras vão na frente.
            if(relief==null&&spectrum.Estilo!=2)MenuArt.Ribbon(e.Graphics,145,28,header.Width/k-150,1-.65f*activity);
            spectrum.Draw(e.Graphics,145,28,header.Width/k-150,relief?.Accent,ForeColor);
        };
        // Clique no gráfico (à direita do título) troca o estilo.
        bool OnGraph(int x)=>x>=(int)(140*header.DeviceDpi/96f);
        header.MouseMove+=(_,e)=>header.Cursor=OnGraph(e.X)?Cursors.Hand:Cursors.Default;
        header.MouseClick+=(_,e)=>{
            if(e.Button!=MouseButtons.Left||!OnGraph(e.X))return;
            SetGraph((spectrum.Estilo+1)%3);GraphChanged?.Invoke(spectrum.Estilo);
        };
        graphHint.SetToolTip(header,"Clique no gráfico: barras, onda ou espectro");
        layout.Controls.Add(header,0,0);
        // Botão giratório: gira com a roda, arrastando em volta ou pelas setas.
        var volume=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty,BackColor=Color.Transparent};
        slider.Dock=DockStyle.None;slider.Dial=true;slider.BackColor=Color.Transparent;slider.Bounds=new(0,0,D(150),D(150));
        slider.AccessibleName="Volume do sistema";
        slider.WheelEnabled=true;
        slider.MouseEnter+=(_,_)=>{if(ContainsFocus)slider.Focus();};
        percent.Dock=DockStyle.None;percent.Font=new Font("Segoe UI Light",34F);percent.ForeColor=ForeColor;
        percent.BackColor=Color.Transparent;percent.TextAlign=ContentAlignment.BottomLeft;percent.Bounds=new(D(170),D(10),D(210),D(70));
        var caption=new Label{Text="Volume do sistema",BackColor=Color.Transparent,Bounds=new(D(176),D(82),D(200),D(22))};
        mute.AccessibleName="Silenciar ou reativar o som";
        // A caixa desenhada fica no mesmo lugar de antes; a folga em volta é para a sombra dos temas em relevo.
        mute.Bounds=new(D(170),D(104),D(68),D(48));
        volume.Controls.AddRange([slider,percent,caption,mute]);layout.Controls.Add(volume,0,1);
        layout.Controls.Add(new Label{BackColor=Color.Transparent,Text="Aplicativos",Dock=DockStyle.Fill,Margin=new Padding(4,0,4,0),TextAlign=ContentAlignment.MiddleLeft,Font=new Font(Font,FontStyle.Bold)},0,2);
        apps.VolumeChanged=mixer.SetVolume;apps.MuteChanged=mixer.SetMute;
        apps.MouseEnter+=(_,_)=>{if(ContainsFocus)apps.Focus();};
        layout.Controls.Add(apps,0,3);
        layout.Controls.Add(tabs,0,4);
        tabs.ForeColor=ForeColor;
        tabs.TabChanged=tab=>{
            HighlightOutput(microphones,-1);HighlightOutput(outputs,-1);
            outputs.Visible=tab==0;microphones.Visible=tab==1;
        };
        tabs.MuteChanged=mixer.MuteMics;
        microphones.SelectedIndexChanged+=(_,_)=>{if(!syncing&&microphones.SelectedItem is SoundDevice mic)mixer.SelectMic(mic.Id);};
        outputs.AccessibleName="Dispositivo de saída";microphones.AccessibleName="Microfone";
        notice.BackColor=Color.Transparent;
        lists.Controls.Add(outputs);lists.Controls.Add(microphones);
        layout.Controls.Add(lists,0,5);layout.Controls.Add(notice,0,6);Controls.Add(layout);
        slider.Scroll+=(_,_)=>Change(()=>audio.SetVolume(slider.Value));
        mute.Click+=(_,_)=>Change(audio.ToggleMute);
        outputs.SelectedIndexChanged+=(_,_)=>{if(!syncing&&outputs.SelectedItem is SoundDevice item)Change(()=>audio.Select(item.Id));};
        void Prepare(SoundOutputList list){
        list.BackColor=BackColor;list.ForeColor=ForeColor;list.IntegralHeight=false;
        list.DrawMode=DrawMode.OwnerDrawFixed;
        list.ItemHeight=D(52);
        list.Cursor=Cursors.Hand;
        list.MouseMove+=(_,e)=>HighlightOutput(list,list.IndexFromPoint(e.Location));
        list.MouseLeave+=(_,_)=>HighlightOutput(list,-1);
        list.PaintGlass=(g,clip)=>{
            if(surface==null){
                using var fill=new SolidBrush(BackColor);
                g.FillRectangle(fill,clip);
                return;
            }
            var source=clip;
            source.Offset(layout.Left+lists.Left+list.Left,layout.Top+lists.Top+list.Top);
            g.DrawImage(surface,clip,source,GraphicsUnit.Pixel);
        };
        list.DrawItem+=(_,e)=>{
            if(e.Index<0)return;
            bool active=(e.State&DrawItemState.Selected)!=0;
            var g=e.Graphics;
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            int Px(int n)=>D(n);
            var rect=Rectangle.Inflate(e.Bounds,-2,-2);
            if(relief!=null){
                rect=Rectangle.Inflate(e.Bounds,-6,-6);
                // Com barra de rolagem, o destaque para antes dela.
                if(list.Items.Count*list.ItemHeight>list.ClientSize.Height)rect.Width-=Px(10);
                if(active)relief.Raised(g,rect,Px(14),2.2f);
                else if(e.Index==hoveredOutput)relief.Inset(g,rect,Px(14));
            }else{
                if(list.Items.Count*list.ItemHeight>list.ClientSize.Height)rect.Width-=Px(14);
                using var row=RoundedButton.Rounded(rect,Px(14));
                using var fill=new System.Drawing.Drawing2D.LinearGradientBrush(rect,paint.Tone(active?.22f:.1f),paint.Tone(active?.14f:.07f),0f);
                if(active||e.Index==hoveredOutput)g.FillPath(fill,row);
            }
            string name=((SoundDevice)list.Items[e.Index]).Name;
            int split=name.IndexOf(" (",StringComparison.Ordinal);
            string device=split>0 && name.EndsWith(')')?name[(split+2)..^1]:name;
            string kind=device==name?"":name[..split];
            bool mic=list==microphones;
            // "Microfone" contém "fone": sem tirar a palavra, todo microfone pareceria um headset.
            bool headset=SystemAudio.IsHeadset(mic?name.Replace("Microfone","",StringComparison.OrdinalIgnoreCase):name);
            var accent=relief!=null?(active?relief.Accent:relief.Muted):active?paint.Accent:paint.Quiet;
            using var glyph=new Font("Segoe MDL2 Assets",14);
            using var strong=new Font("Segoe UI",10,FontStyle.Bold);
            using var sub=new Font("Segoe UI",9);
            const TextFormatFlags flags=TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix;
            TextRenderer.DrawText(g,headset?"\uE7F6":mic?"\uE720":name.Contains("Digital Output")?"\uE7F4":name.Contains("HDMI")?"\uE7F4":"\uE767",glyph,new Rectangle(rect.X,rect.Y,Px(48),rect.Height),accent,flags|TextFormatFlags.HorizontalCenter);
            var label=new Rectangle(rect.Left+Px(49),rect.Top,rect.Width-Px(91),rect.Height);
            if(kind.Length>0){
                label.Y+=Px(3);label.Height=Px(22);
                TextRenderer.DrawText(g,kind,sub,new Rectangle(label.X,label.Bottom,label.Width,Px(18)),relief?.Muted??paint.Quiet,flags);
            }
            TextRenderer.DrawText(g,device,strong,label,ForeColor,flags);
            if(active)TextRenderer.DrawText(g,"\uE73E",glyph,new Rectangle(rect.Right-Px(40),rect.Y,Px(35),rect.Height),accent,flags|TextFormatFlags.HorizontalCenter);
            e.DrawFocusRectangle();
        };
        }
        Prepare(outputs);Prepare(microphones);

        RefreshSound(true);
        RefreshMics();
        // Cabe na tela: primeiro as linhas dos programas (até 5), guardando ao menos 3 saídas.
        screenArea=Screen.FromRectangle(anchor).WorkingArea;anchorTop=anchor.Top;anchorBottom=anchor.Bottom;
        int devicesKept=Math.Clamp(outputs.Items.Count,1,3)*D(52);
        int limit=Math.Clamp((Room-D(314)-devicesKept-D(30))/D(AppVolumeList.RowHeight),0,5);
        appLines=apps.Start(mixer.Apps,limit);
        Arrange();
        SizeChanged+=(_,_)=>{
            using var frame=RoundedButton.Rounded(ClientRectangle,D(20));
            var old=Region;Region=new Region(frame);old?.Dispose();
        };
        using var initial=RoundedButton.Rounded(ClientRectangle,D(20));
        Region=new Region(initial);
    }
    Rectangle screenArea;
    int anchorTop,anchorBottom,appLines;
    // Espaço livre abaixo ou acima do botão: a janela não pode cobrir a barra.
    int Room=>Math.Max(screenArea.Bottom-anchorBottom,anchorTop-screenArea.Top)-(int)Math.Round(12*DeviceDpi/96f);
    // Roda e setas com o mouse em cima da lista valem para ela, seja qual for o controle que recebeu.
    sealed class OverList(Func<Message,bool> handle):IMessageFilter{
        public bool PreFilterMessage(ref Message message)=>handle(message);
    }
    bool ListInput(Message message,Point pointer){
        const int keyDown=0x100,wheelMoved=0x20A;
        if(message.Msg is not (keyDown or wheelMoved)||!Visible)return false;
        if(!lists.RectangleToScreen(lists.ClientRectangle).Contains(pointer))return false;
        int delta;
        if(message.Msg==wheelMoved)delta=(short)(((long)message.WParam>>16)&0xFFFF);
        else{
            var key=(Keys)(int)(long)message.WParam;
            if(key is not (Keys.Up or Keys.Down))return false;
            delta=key==Keys.Up?SystemInformation.MouseWheelScrollDelta:-SystemInformation.MouseWheelScrollDelta;
        }
        (microphones.Visible?microphones:outputs).Roll(delta);
        return true;
    }
    // Altura da janela conforme as linhas de aplicativos e as saídas de som.
    void Arrange(){
        int D(int n)=>(int)Math.Round(n*DeviceDpi/96f);
        int appsHeight=appLines>0?D(30)+appLines*D(AppVolumeList.RowHeight):0;
        layout.RowStyles[2].Height=appLines>0?D(30):0;
        layout.RowStyles[3].Height=appLines*D(AppVolumeList.RowHeight);
        // As duas abas têm a mesma altura: vale a maior lista, e a outra fica com folga ou rola.
        int rows=Math.Max(outputs.Items.Count,Math.Min(microphones.Items.Count,5));
        int visible=Math.Clamp(Math.Min(rows,(Room-D(314)-appsHeight)/D(52)),1,7);
        ClientSize=new Size(D(420),D(314)+appsHeight+visible*D(52));
    }
    // Só cresce: encolher com o mouse dentro faria a janela fechar sozinha.
    void RefreshApps(){
        int lines=apps.Update(mixer.Apps);
        if(lines<=appLines)return;
        appLines=lines;
        // Janela aberta acima da barra cresce para cima; abaixo, para baixo.
        bool above=Top<anchorTop;
        int bottom=Bottom;
        Arrange();
        if(above)Top=Math.Max(screenArea.Top,bottom-Height);
        else if(Bottom>screenArea.Bottom)Top=Math.Max(screenArea.Top,screenArea.Bottom-Height);
        // O fundo de vidro foi tirado da tela antes de abrir: estica o mesmo para o tamanho novo.
        if(surface!=null){
            var old=surface;
            surface=new Bitmap(old,ClientSize);
            layout.BackgroundImage=surface;
            old.Dispose();
        }
        Invalidate(true);
    }
    void HighlightOutput(ListBox list,int index){
        if(index==hoveredOutput)return;
        int previous=hoveredOutput;
        hoveredOutput=index;
        if(previous>=0&&previous<list.Items.Count)list.Invalidate(list.GetItemRectangle(previous));
        if(index>=0&&index<list.Items.Count)list.Invalidate(list.GetItemRectangle(index));
    }
    // A lista de microfones e o mudo vêm da thread de áudio; aqui só se desenha.
    void RefreshMics(){
        var state=mixer.Mics;
        if(ReferenceEquals(state,shownMics))return;
        shownMics=state;
        tabs.Show(state.Devices.Count>0,state.Muted);
        syncing=true;
        try{
            if(!microphones.Items.Cast<SoundDevice>().SequenceEqual(state.Devices)){
                microphones.BeginUpdate();
                try{microphones.Items.Clear();microphones.Items.AddRange(state.Devices.ToArray());}
                finally{microphones.EndUpdate();}
                hoveredOutput=-1;
            }
            int current=-1;
            for(int i=0;i<microphones.Items.Count;i++)
                if(((SoundDevice)microphones.Items[i]).Id==state.Current){current=i;break;}
            if(microphones.SelectedIndex!=current)microphones.SelectedIndex=current;
        }finally{syncing=false;}
    }
    Relief? relief;
    SoundPaint paint=SoundPaint.Default;
    // Sem relevo: fundo e tons pela cor do tema. Chamar antes do SetGlass, que usa o fundo.
    internal void SetTint(Color tint,Color ink){
        paint=new(tint,ink);BackColor=tint;ForeColor=ink;
        slider.Paint2=paint;percent.ForeColor=ink;apps.Paint2=paint;apps.ForeColor=ink;
        mute.Paint2=paint;mute.Invalidate();
        outputs.BackColor=microphones.BackColor=tint;outputs.ForeColor=microphones.ForeColor=ink;
        tabs.Paint2=paint;tabs.ForeColor=ink;
        outputs.ThumbColor=microphones.ThumbColor=paint.Accent;
    }
    // Tema em relevo: cores próprias no lugar do vidro.
    internal void SetRelief(Relief skin){
        relief=skin;BackColor=skin.Base;ForeColor=skin.Ink;
        slider.Skin=skin;percent.ForeColor=skin.Ink;apps.Skin=skin;apps.ForeColor=skin.Ink;
        mute.Skin=skin;mute.Invalidate();
        outputs.BackColor=microphones.BackColor=skin.Base;outputs.ForeColor=microphones.ForeColor=skin.Ink;
        tabs.Skin=skin;tabs.ForeColor=skin.Ink;
        outputs.ThumbColor=microphones.ThumbColor=skin.Accent;
    }
    internal void SetGlass(int style,double transparency){
        finish=style;
        surface=MenuSurface.Create(Bounds,BackColor,style,transparency);
        layout.BackgroundImageLayout=ImageLayout.None;
        layout.BackgroundImage=surface;
        outputs.Invalidate();microphones.Invalidate();
        Disposed+=(_,_)=>surface?.Dispose();
    }
    internal void PrepareOpening(){
        if(!SystemInformation.IsMenuAnimationEnabled)return;
        openedAt=System.Diagnostics.Stopwatch.GetTimestamp();
        Opacity=targetOpacity*.76;
    }
    void Change(Action action){
        try{action();notice.Text="";changed();}
        catch(COMException){notice.Text="O Windows não aplicou a alteração.";notice.ForeColor=Color.Salmon;}
        RefreshSound(false);
    }
    void RefreshSound(bool loadDevices){
        syncing=true;
        try{
            var state=audio.Read();
            soundDevice=state.Device;soundMuted=state.Muted;
            slider.Enabled=mute.Enabled=state.Device!=null;
            slider.Value=state.Volume;percent.Text=state.Volume+"%";mute.Text=state.Muted?"\uE74F":"\uE767";mute.Muted=state.Muted;mute.Invalidate();
            mute.AccessibleName=state.Muted?"Ativar som":"Silenciar";
            if(loadDevices || state.Device!=null && !outputs.Items.Cast<SoundDevice>().Any(d=>d.Id==state.Device)){
                try{
                    var devices=audio.Outputs();
                    outputs.BeginUpdate();
                    try{outputs.Items.Clear();outputs.Items.AddRange(devices.ToArray());hoveredOutput=-1;}
                    finally{outputs.EndUpdate();}
                }
                catch(COMException){notice.Text="Não foi possível listar as saídas.";}
            }
            if(outputs.SelectedItem is SoundDevice selected&&selected.Id==state.Device)return;
            outputs.SelectedIndex=-1;
            for(int i=0;i<outputs.Items.Count;i++){
                if(((SoundDevice)outputs.Items[i]).Id!=state.Device)continue;
                outputs.SelectedIndex=i;break;
            }
        }finally{syncing=false;}
    }
}

internal sealed class SoundOutputList : ListBox {
    internal Action<Graphics,Rectangle>? PaintGlass;
    // Barra de rolagem própria: a do Windows é clara e destoa do menu.
    internal Color ThumbColor=Color.FromArgb(113,237,211);
    VolumeWheel wheel;
    int Rows=>Math.Max(1,ClientSize.Height/Math.Max(1,ItemHeight));
    // A barra também se arrasta: sem isto, o clique nela caía no aparelho que está embaixo.
    bool dragging;
    float grab;
    (float Top,float Size) Thumb(){
        float k=DeviceDpi/96f,height=ClientSize.Height-8*k,size=MathF.Max(36*k,height*Rows/Items.Count);
        return (4*k+(height-size)*TopIndex/(Items.Count-Rows),size);
    }
    void DragTo(int y){
        float k=DeviceDpi/96f,room=ClientSize.Height-8*k-Thumb().Size;
        if(room<=0)return;
        int top=(int)MathF.Round(Math.Clamp((y-grab-4*k)/room,0,1)*(Items.Count-Rows));
        if(top!=TopIndex){TopIndex=top;Invalidate();}
    }
    bool DragBar(ref Message message){
        const int mouseMove=0x200,leftDown=0x201,leftUp=0x202,doubleClick=0x203,captureLost=0x215;
        if(message.Msg==captureLost)dragging=false;
        if(message.Msg is not (mouseMove or leftDown or leftUp or doubleClick))return false;
        int x=(short)((long)message.LParam&0xFFFF),y=(short)(((long)message.LParam>>16)&0xFFFF);
        if(message.Msg is leftDown or doubleClick && Items.Count>Rows && x>=ClientSize.Width-24*DeviceDpi/96f){
            var (top,size)=Thumb();
            dragging=true;grab=y>=top&&y<=top+size?y-top:size/2;
            Capture=true;DragTo(y);return true;
        }
        if(!dragging)return false;
        if(message.Msg==mouseMove)DragTo(y);else{dragging=false;Capture=false;}
        return true;
    }
    internal void Roll(int delta){
        int last=Math.Max(0,Items.Count-Rows),steps=wheel.Consume(delta)/2;
        if(last>0&&steps!=0){TopIndex=Math.Clamp(TopIndex-steps,0,last);Invalidate();}
    }
    protected override void OnMouseWheel(MouseEventArgs e){
        Roll(e.Delta);
        if(e is HandledMouseEventArgs handled)handled.Handled=true;
    }
    [DllImport("user32",EntryPoint="GetWindowLongPtrW")]static extern nint GetWindowLongPtr(nint window,int index);
    [DllImport("user32",EntryPoint="SetWindowLongPtrW")]static extern nint SetWindowLongPtr(nint window,int index,nint value);

    public SoundOutputList(){
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);
        SelectedIndexChanged+=(_,_)=>Invalidate();
    }

    protected override void OnPaintBackground(PaintEventArgs e){
        if(PaintGlass is {} paint)paint(e.Graphics,e.ClipRectangle);
        else base.OnPaintBackground(e);
    }

    protected override void OnPaint(PaintEventArgs e){
        for(int i=TopIndex;i>=0&&i<Items.Count;i++){
            var bounds=GetItemRectangle(i);
            if(bounds.Top>=e.ClipRectangle.Bottom)break;
            if(!bounds.IntersectsWith(e.ClipRectangle))continue;
            var state=GetSelected(i)?DrawItemState.Selected:DrawItemState.None;
            if(Focused&&ShowFocusCues&&i==SelectedIndex)state|=DrawItemState.Focus;
            base.OnDrawItem(new DrawItemEventArgs(e.Graphics,Font,bounds,i,state,ForeColor,BackColor));
        }
        if(Items.Count>Rows){
            float k=DeviceDpi/96f,wide=10*k,x=ClientSize.Width-7*k;
            var (top,size)=Thumb();
            e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var rail=new Pen(Color.FromArgb(45,ThumbColor),wide){StartCap=System.Drawing.Drawing2D.LineCap.Round,EndCap=System.Drawing.Drawing2D.LineCap.Round};
            e.Graphics.DrawLine(rail,x,4*k+wide/2,x,ClientSize.Height-4*k-wide/2);
            using var pen=new Pen(ThumbColor,wide){StartCap=System.Drawing.Drawing2D.LineCap.Round,EndCap=System.Drawing.Drawing2D.LineCap.Round};
            e.Graphics.DrawLine(pen,x,top+wide/2,x,top+size-wide/2);
        }
    }

    protected override void OnDrawItem(DrawItemEventArgs e){
        // Native selection messages can request an immediate, unbuffered repaint.
        Invalidate(e.Bounds);
    }

    protected override void WndProc(ref Message message){
        const int verticalScroll=0x115,updateUiState=0x128,mouseWheel=0x20A,calculateSize=0x83;
        if(message.Msg==calculateSize){
            // Tira a barra do Windows antes de ele reservar espaço para ela.
            nint style=GetWindowLongPtr(message.HWnd,-16);
            if((style&0x200000)!=0)SetWindowLongPtr(message.HWnd,-16,style&~(nint)0x200000);
        }
        // O Windows ainda reserva a ponta direita para a barra dele, escondida: sem isto o clique nunca chega à nossa.
        if(message.Msg==0x84){message.Result=1;return;}
        if(DragBar(ref message))return;
        base.WndProc(ref message);
        if(message.Msg is verticalScroll or updateUiState or mouseWheel)Invalidate();
    }
}

internal struct VolumeWheel {
    int remainder;
    internal int Consume(int delta){
        remainder+=delta;
        int unit=SystemInformation.MouseWheelScrollDelta;
        int steps=remainder/unit;
        remainder%=unit;
        return 2*steps;
    }
}

internal sealed class VolumeSlider : Control {
    float level;
    float? shown;
    internal void EaseVolume(){
        float old=shown??value;
        float next=Capture||Math.Abs(old-value)<.5f||!SystemInformation.IsMenuAnimationEnabled?value:old+(value-old)*.5f;
        shown=next;if(old!=next)Invalidate();
    }
    internal void UpdateMeter(float peak){float next=Math.Max(peak,level*.77f);if(next<.002f)next=0;if(next==level)return;level=next;Invalidate();}
    int value;
    internal int Minimum=0, Maximum=100;
    internal bool WheelEnabled;
    VolumeWheel wheel;
    protected override void OnMouseWheel(MouseEventArgs e){
        if(!WheelEnabled){base.OnMouseWheel(e);return;}
        SetVolume(value+wheel.Consume(e.Delta));
        if(e is HandledMouseEventArgs handled)handled.Handled=true;
    }
    internal Color RailColor=Color.FromArgb(54,75,99), AccentColor=Color.FromArgb(130,183,249);
    // Desenhado como botão giratório (janela de Volume) em vez de trilho.
    internal bool Dial;
    internal Relief? Skin;
    internal SoundPaint Paint2=SoundPaint.Default;
    void PaintDial(Graphics g){
        float size=Math.Min(Width,Height),cx=Width/2f,cy=Height/2f,k=size/150f,outer=size/2-6*k;
        float fraction=((Capture?value:shown??value)-Minimum)/(float)Math.Max(1,Maximum-Minimum);
        var accent=Skin!=null?Skin.Accent:Paint2.Accent;
        var off=Skin!=null?Color.FromArgb(80,Skin.Muted):Paint2.Rail;
        PointF At(float angle,float radius)=>new(cx+MathF.Cos(angle*MathF.PI/180)*radius,cy+MathF.Sin(angle*MathF.PI/180)*radius);
        for(int i=0;i<=24;i++){
            var p=At(135+i*11.25f,outer-3*k);
            using var brush=new SolidBrush(Enabled&&fraction>0&&i/24f<=fraction+.001f?accent:off);
            g.FillEllipse(brush,p.X-2.6f*k,p.Y-2.6f*k,5.2f*k,5.2f*k);
        }
        float knobRadius=outer-15*k,capRadius=knobRadius*.66f;
        var knob=new RectangleF(cx-knobRadius,cy-knobRadius,2*knobRadius,2*knobRadius);
        var cap=new RectangleF(cx-capRadius,cy-capRadius,2*capRadius,2*capRadius);
        if(Skin!=null){Skin.Raised(g,knob,knobRadius,4.5f*k);Skin.Inset(g,cap,capRadius,2.2f*k);}
        else{
            using(var shade=new SolidBrush(Color.FromArgb(80,0,6,18)))g.FillEllipse(shade,knob.X+1*k,knob.Y+5*k,knob.Width,knob.Height);
            using(var body=new System.Drawing.Drawing2D.LinearGradientBrush(RectangleF.Inflate(knob,1,1),Paint2.Tone(.3f),Paint2.Tone(.03f),60f))g.FillEllipse(body,knob);
            using(var rim=new Pen(Color.FromArgb(95,Paint2.Ink),1.2f*k))g.DrawEllipse(rim,knob);
            using(var face=new System.Drawing.Drawing2D.LinearGradientBrush(RectangleF.Inflate(cap,1,1),Paint2.Tone(.02f),Paint2.Tone(.18f),60f))g.FillEllipse(face,cap);
        }
        var mark=At(135+270*fraction,capRadius*.64f);
        using(var dot=new SolidBrush(Enabled?accent:off))g.FillEllipse(dot,mark.X-5*k,mark.Y-5*k,10*k,10*k);
        // Arco por fora: o nível do som que está tocando.
        if(level>0){
            using var signal=new Pen(Color.FromArgb(150,accent),2.4f*k){StartCap=System.Drawing.Drawing2D.LineCap.Round,EndCap=System.Drawing.Drawing2D.LineCap.Round};
            g.DrawArc(signal,cx-outer-2*k,cy-outer-2*k,2*(outer+2*k),2*(outer+2*k),135,270*MathF.Sqrt(level));
        }
        if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,new Rectangle(1,1,Width-2,Height-2));
    }
    void SetFromAngle(Point pointer,bool dragging){
        double dx=pointer.X-Width/2.0,dy=pointer.Y-Height/2.0;
        if(dx*dx+dy*dy<64)return;
        double angle=(Math.Atan2(dy,dx)*180/Math.PI-135+720)%360;
        if(angle>270)angle=angle>315?0:270;
        int next=(int)Math.Round(Minimum+(Maximum-Minimum)*angle/270);
        // Arrastando, não pula de 100 para 0 ao cruzar a abertura de baixo.
        if(dragging&&Math.Abs(next-value)>(Maximum-Minimum)/2)return;
        SetVolume(next);
    }
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal int Value{
        get=>value;
        set{int v=Math.Clamp(value,Minimum,Maximum);if(v==this.value)return;this.value=v;Invalidate();}
    }
    public event EventHandler? Scroll;
    public VolumeSlider(){
        TabStop=true;
        AccessibleRole=AccessibleRole.Slider;
        Cursor=Cursors.Hand;
        SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint|ControlStyles.Selectable|ControlStyles.SupportsTransparentBackColor,true);
    }
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);
        e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        if(Dial){PaintDial(e.Graphics);return;}
        var track=new Rectangle(10,Height/2-6,Math.Max(1,Width-20),12);
        using var rail=RoundedButton.Rounded(track,6);
        using var background=new SolidBrush(RailColor);
        using var accent=new SolidBrush(Enabled?AccentColor:Color.FromArgb(123,141,161));
        e.Graphics.FillPath(background,rail);
        int end=track.Left+(int)Math.Round(track.Width*((Capture?value:shown??value)-Minimum)/Math.Max(1,Maximum-Minimum));
        var state=e.Graphics.Save();
        e.Graphics.SetClip(rail);
        using var gradient=new System.Drawing.Drawing2D.LinearGradientBrush(track,Color.FromArgb(115,164,255),Color.FromArgb(113,237,211),0f);
        e.Graphics.FillRectangle(gradient,track.Left,track.Top,end-track.Left,track.Height);
        e.Graphics.Restore(state);
        e.Graphics.FillEllipse(Brushes.White,end-8,Height/2-8,16,16);
        if(level>0){
            using var signal=new Pen(Color.FromArgb(126,241,209),3){StartCap=System.Drawing.Drawing2D.LineCap.Round,EndCap=System.Drawing.Drawing2D.LineCap.Round};
            e.Graphics.DrawLine(signal,track.Left,track.Bottom+8,track.Left+track.Width*MathF.Sqrt(level),track.Bottom+8);
        }
        if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(e.Graphics,new Rectangle(1,1,Width-2,Height-2));
    }
    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);
        if(e.Button!=MouseButtons.Left)return;
        Focus();Capture=true;
        if(Dial)SetFromAngle(e.Location,false);else SetFromPointer(e.X);
    }
    protected override void OnMouseMove(MouseEventArgs e){
        base.OnMouseMove(e);
        if(!Capture||e.Button!=MouseButtons.Left)return;
        if(Dial)SetFromAngle(e.Location,true);else SetFromPointer(e.X);
    }
    protected override void OnMouseUp(MouseEventArgs e){
        base.OnMouseUp(e);
        if(e.Button==MouseButtons.Left)Capture=false;
    }
    protected override bool IsInputKey(Keys keyData)=>keyData is Keys.Left or Keys.Right or Keys.Up or Keys.Down or Keys.Home or Keys.End || base.IsInputKey(keyData);
    protected override void OnKeyDown(KeyEventArgs e){
        base.OnKeyDown(e);
        int next=e.KeyCode switch{
            Keys.Left or Keys.Down=>value-1,Keys.Right or Keys.Up=>value+1,
            Keys.Home=>Minimum,Keys.End=>Maximum,_=>value
        };
        SetVolume(next);
    }
    void SetFromPointer(int x)=>SetVolume((int)Math.Round(Minimum+(double)(Maximum-Minimum)*(x-10)/Math.Max(1,Width-20)));
    void SetVolume(int next){
        next=Math.Clamp(next,Minimum,Maximum);
        if(next==value)return;
        Value=next;Scroll?.Invoke(this,EventArgs.Empty);
    }
}

// O botão de mudo do volume: mesmo desenho do botão do microfone, para os dois ficarem iguais.
// O fundo é o próprio painel (transparente), então não sobra fio escuro nem canto serrilhado.
internal sealed class MuteSoundButton : Button {
    internal Relief? Skin;
    internal SoundPaint Paint2=SoundPaint.Default;
    internal bool Muted;
    public MuteSoundButton(){
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.SupportsTransparentBackColor,true);
        SetStyle(ControlStyles.Opaque,false);
        FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;BackColor=Color.Transparent;Cursor=Cursors.Hand;
    }
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;
        g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        float k=DeviceDpi/96f;int D(float n)=>(int)Math.Round(n*k);
        var box=new RectangleF(D(8),D(6),D(52),D(36));
        if(Skin!=null){
            if(Muted)Skin.Inset(g,box,D(10),2*k);else Skin.Raised(g,box,D(10),2.2f*k);
        }else{
            using var shape=RoundedButton.Rounded(Rectangle.Round(box),D(10));
            using var brush=new SolidBrush(Paint2.Tone(.1f));
            g.FillPath(brush,shape);
        }
        var ink=!Enabled?Skin?.Muted??Paint2.Quiet:Muted?Color.Salmon:Skin?.Accent??Paint2.Accent;
        using var glyph=new Font("Segoe MDL2 Assets",14F);
        TextRenderer.DrawText(g,Text,glyph,Rectangle.Round(box),ink,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix);
        if(Focused&&ShowFocusCues){
            using var ring=RoundedButton.Rounded(Rectangle.Round(box),D(10));
            using var pen=new Pen(Skin?.Accent??Paint2.Accent,1.5f*k);
            g.DrawPath(pen,ring);
        }
    }
}
