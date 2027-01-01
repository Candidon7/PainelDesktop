using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

// Gráfico de som da janela de Volume: ouve o que está saindo no dispositivo padrão
// (captura "loopback" do Windows), separa por frequências e desenha as barras.
// Só existe enquanto a janela está aberta.

internal sealed partial class SystemAudio {
    internal SomDaSaida? OpenLoopback(){
        IDevice? device=null;
        try{
            if(Enumerator.GetDefaultAudioEndpoint(0,1,out device)<0)return null;
            if(device.Activate(typeof(IAudioClient).GUID,23,0,out var obj)<0)return null;
            return SomDaSaida.Start((IAudioClient)obj);
        }catch(COMException){return null;}finally{Release(device);}
    }
}

internal sealed class SomDaSaida : IDisposable {
    readonly IAudioClient client;
    readonly IAudioCaptureClient capture;
    readonly int channels,bits;
    internal readonly int Rate;
    float[] floats=[];
    short[] shorts=[];
    SomDaSaida(IAudioClient client,IAudioCaptureClient capture,int channels,int rate,int bits){
        this.client=client;this.capture=capture;this.channels=channels;Rate=rate;this.bits=bits;
    }
    internal static SomDaSaida? Start(IAudioClient client){
        nint format=0;
        SomDaSaida? result=null;
        try{
            if(client.GetMixFormat(out format)<0)return null;
            int channels=Marshal.ReadInt16(format,2),rate=Marshal.ReadInt32(format,4),bits=Marshal.ReadInt16(format,14);
            if(channels<1||rate<8000||bits!=32&&bits!=16)return null;
            const int loopback=0x00020000;
            if(client.Initialize(0,loopback,2_000_000,0,format,0)<0)return null;
            var id=typeof(IAudioCaptureClient).GUID;
            if(client.GetService(in id,out var service)<0||client.Start()<0)return null;
            result=new(client,(IAudioCaptureClient)service,channels,rate,bits);
            return result;
        }catch(COMException){return null;}
        finally{
            if(format!=0)Marshal.FreeCoTaskMem(format);
            if(result==null)Marshal.ReleaseComObject(client);
        }
    }
    // Junta os canais num só dentro do anel. Devolve quantas amostras chegaram, ou -1 se o dispositivo falhou.
    internal int Read(float[] ring,ref int position){
        int total=0;
        while(true){
            if(capture.GetNextPacketSize(out uint next)<0)return -1;
            if(next==0)return total;
            if(capture.GetBuffer(out var data,out uint frames,out uint flags,0,0)<0)return -1;
            int count=(int)frames*channels;
            bool silent=(flags&2)!=0;
            if(!silent){
                if(bits==32){if(floats.Length<count)floats=new float[count];Marshal.Copy(data,floats,0,count);}
                else{if(shorts.Length<count)shorts=new short[count];Marshal.Copy(data,shorts,0,count);}
            }
            for(int f=0;f<frames;f++){
                float sum=0;
                if(!silent)for(int c=0;c<channels;c++)sum+=bits==32?floats[f*channels+c]:shorts[f*channels+c]/32768f;
                ring[position]=sum/channels;
                position=(position+1)%ring.Length;
            }
            total+=(int)frames;
            if(capture.ReleaseBuffer(frames)<0)return -1;
        }
    }
    public void Dispose(){
        client.Stop();
        Marshal.ReleaseComObject(capture);
        Marshal.ReleaseComObject(client);
    }
}

// A conversa com o áudio da janela de Volume roda aqui, fora da thread que desenha. Com a captura na
// thread da tela, mexer no volume podia travar o painel inteiro: o Windows esperava uma resposta dela
// enquanto ela esperava o Windows.
internal sealed class OuvinteDeSom : IDisposable {
    readonly object gate=new();
    readonly float[] shared;
    int sharedPosition,rate;
    long lastSound;
    float level;
    volatile string? device;
    volatile bool stop;
    internal OuvinteDeSom(int size){
        shared=new float[size];
        new Thread(Listen){IsBackground=true,Name="Som da janela de Volume"}.Start();
    }
    internal string? Device{set=>device=value;}
    // Volume do que está saindo agora, de 0 a 1.
    internal float Level=>Volatile.Read(ref level);
    // Copia as últimas amostras; devolve a taxa, ou 0 quando não há som há um instante.
    internal int CopyTo(float[] ring,out int position){
        lock(gate){
            Array.Copy(shared,ring,shared.Length);position=sharedPosition;
            return Environment.TickCount64-lastSound<120?rate:0;
        }
    }
    void Listen(){
        using var audio=new SystemAudio();
        SomDaSaida? source=null;
        string? open=null;
        var ring=new float[shared.Length];
        int position=0,retry=0;
        while(!stop){
            try{
                var wanted=device;
                if(wanted!=open){source?.Dispose();source=null;audio.DisconnectMeter();open=wanted;retry=0;}
                if(open!=null){
                    if(source==null&&retry--<=0){source=audio.OpenLoopback();retry=40;}
                    int got=source?.Read(ring,ref position)??0;
                    if(got<0){source!.Dispose();source=null;}
                    else if(got>0)lock(gate){Array.Copy(ring,shared,ring.Length);sharedPosition=position;rate=source!.Rate;lastSound=Environment.TickCount64;}
                    Volatile.Write(ref level,audio.OutputLevel());
                }
            }catch(Exception e) when(e is COMException or InvalidCastException or InvalidOperationException or ArgumentException){
                source=null;
            }
            Thread.Sleep(25);
        }
        try{source?.Dispose();}catch(COMException){}
    }
    // Só avisa: quem desenha nunca espera o áudio responder.
    public void Dispose()=>stop=true;
}

internal sealed class Espectro : IDisposable {
    const int Bars=44,Size=4096;
    readonly float[] ring=new float[Size],re=new float[Size],im=new float[Size];
    readonly float[] level=new float[Bars],peak=new float[Bars];
    readonly int[] hold=new int[Bars];
    readonly OuvinteDeSom listener=new(Size);
    int position;
    // 0 barras coloridas, 1 onda, 2 espectro.
    internal int Estilo;
    float fase;
    float reference=-24;
    internal float OutputLevel=>listener.Level;

    // A barra mais alta de uma faixa, de 0 a 1.
    internal float Top(int from,int to){float top=0;for(int i=from;i<to&&i<Bars;i++)top=Math.Max(top,level[i]);return top;}

    // 0 quando está em silêncio; 1 quando há som de verdade.
    internal float Activity=>Math.Min(1,level.Max()*3);

    // Devolve true quando as barras mudaram e o desenho precisa ser refeito.
    internal bool Update(string? currentDevice,bool muted){
        listener.Device=currentDevice;
        int rate=listener.CopyTo(ring,out position);
        Span<float> target=stackalloc float[Bars];
        target.Clear();
        // Sem pacotes novos o Windows não está tocando nada: as barras descem.
        if(rate>0&&currentDevice!=null&&!muted)Analyze(rate,target);
        bool changed=false;
        for(int i=0;i<Bars;i++){
            float old=level[i],oldPeak=peak[i];
            level[i]=target[i]>old?old+(target[i]-old)*.7f:Math.Max(target[i],old-.07f);
            if(level[i]>=peak[i]){peak[i]=level[i];hold[i]=14;}
            else if(hold[i]>0)hold[i]--;
            else peak[i]=Math.Max(0,peak[i]-.025f);
            changed|=Math.Abs(level[i]-old)>.004f||Math.Abs(peak[i]-oldPeak)>.004f;
        }
        // A onda anda enquanto há som.
        if(Estilo==1&&Activity>.01f){fase+=.16f;changed=true;}
        return changed;
    }

    void Analyze(int rate,Span<float> target){
        for(int i=0;i<Size;i++){
            float window=.5f-.5f*MathF.Cos(2*MathF.PI*i/(Size-1));
            re[i]=ring[(position+i)%Size]*window;im[i]=0;
        }
        Fourier(re,im);
        Span<float> db=stackalloc float[Bars];
        float loudest=-200;
        const float low=40,high=16000;
        for(int b=0;b<Bars;b++){
            float from=low*MathF.Pow(high/low,(float)b/Bars),to=low*MathF.Pow(high/low,(float)(b+1)/Bars);
            float first=from*Size/rate,last=Math.Min(to*Size/rate,Size/2-2);
            float magnitude=0;
            if(last-first<1){
                // Nos graves a faixa é menor que um ponto da análise: interpola entre os vizinhos.
                float center=(first+last)/2;int k=(int)center;float t=center-k;
                magnitude=Magnitude(k)*(1-t)+Magnitude(k+1)*t;
            }else for(int k=(int)first;k<=(int)last;k++)magnitude=Math.Max(magnitude,Magnitude(k));
            // Compensa a queda natural dos agudos na música.
            db[b]=20*MathF.Log10(magnitude*4/Size+1e-9f)+3*MathF.Log2(MathF.Sqrt(from*to)/1000);
            loudest=Math.Max(loudest,db[b]);
        }
        // Ajuste automático: o gráfico continua visível com o volume baixo.
        reference=loudest>reference?loudest:Math.Max(-48,reference-.15f);
        for(int b=0;b<Bars;b++)target[b]=MathF.Pow(Math.Clamp((db[b]-(reference-42))/42,0,1),1.4f);
    }

    float Magnitude(int k)=>MathF.Sqrt(re[k]*re[k]+im[k]*im[k]);

    static void Fourier(float[] re,float[] im){
        int n=re.Length;
        for(int i=1,j=0;i<n;i++){
            int bit=n>>1;
            for(;(j&bit)!=0;bit>>=1)j^=bit;
            j^=bit;
            if(i<j){(re[i],re[j])=(re[j],re[i]);(im[i],im[j])=(im[j],im[i]);}
        }
        for(int length=2;length<=n;length<<=1){
            double angle=-2*Math.PI/length;
            float stepRe=(float)Math.Cos(angle),stepIm=(float)Math.Sin(angle);
            for(int i=0;i<n;i+=length){
                float wr=1,wi=0;
                for(int k=0;k<length/2;k++){
                    int a=i+k,b=a+length/2;
                    float tr=re[b]*wr-im[b]*wi,ti=re[b]*wi+im[b]*wr;
                    re[b]=re[a]-tr;im[b]=im[a]-ti;re[a]+=tr;im[a]+=ti;
                    float next=wr*stepRe-wi*stepIm;wi=wr*stepIm+wi*stepRe;wr=next;
                }
            }
        }
    }

    // Onda no lugar das barras: graves, médios e agudos movem cada um a sua linha.
    void DrawWave(Graphics g,float x,float y,float w,Color accent){
        float Band(int from,int to){float sum=0,top=0;for(int i=from;i<to;i++){sum+=level[i];top=Math.Max(top,level[i]);}return Math.Clamp(top*.75f+sum/(to-from)*.9f,0,1);}
        var waves=new[]{(Amp:Band(0,12),Turns:1.6f,Shift:0f,Alpha:255,Width:2.2f),
                        (Amp:Band(12,28),Turns:2.7f,Shift:2.1f,Alpha:150,Width:1.5f),
                        (Amp:Band(28,44),Turns:4.1f,Shift:4.4f,Alpha:90,Width:1.1f)};
        const int points=96;
        for(int n=waves.Length-1;n>=0;n--){
            var wave=waves[n];
            var top=new PointF[points];var bottom=new PointF[points];
            for(int i=0;i<points;i++){
                float t=i/(points-1f),edge=MathF.Pow(Math.Max(0,MathF.Sin(MathF.PI*t)),1.6f);
                float v=Math.Min(25,wave.Amp*34)*edge*MathF.Sin(t*wave.Turns*2*MathF.PI+wave.Shift+fase);
                top[i]=new(x+t*w,y-v);bottom[i]=new(x+t*w,y+v*.55f);
            }
            using(var area=new GraphicsPath()){
                area.AddCurve(top);area.AddCurve(bottom.Reverse().ToArray());area.CloseFigure();
                using var fill=new SolidBrush(Color.FromArgb(wave.Alpha/6,accent));g.FillPath(fill,area);
            }
            using var line=new Pen(Color.FromArgb(wave.Alpha,accent),wave.Width){StartCap=LineCap.Round,EndCap=LineCap.Round};
            g.DrawCurve(line,top);
            using var echo=new Pen(Color.FromArgb(wave.Alpha/3,accent),wave.Width*.7f);
            g.DrawCurve(echo,bottom);
        }
    }

    // Espectro: barrinhas em pé, com a frequência mais forte em destaque.
    void DrawSpectrum(Graphics g,float x,float y,float w,Color ink,Color accent){
        const int count=22;
        float step=Math.Min(9,w/count),start=x+(w-step*count)/2,floor=y+18;
        Span<float> value=stackalloc float[count];
        int best=0;
        for(int i=0;i<count;i++){
            value[i]=Math.Max(level[2*i],level[2*i+1]);
            if(value[i]>value[best])best=i;
        }
        for(int i=0;i<count;i++){
            using var pen=new Pen(i==best&&value[i]>.05f?accent:ink,step*.55f){StartCap=LineCap.Round,EndCap=LineCap.Round};
            g.DrawLine(pen,start+i*step+step/2,floor-Math.Max(.3f,value[i]*36),start+i*step+step/2,floor);
        }
    }
    internal void Draw(Graphics g,float x,float y,float w,Color? solid=null,Color? ink=null){
        const float height=18;
        var state=g.Save();
        g.SmoothingMode=SmoothingMode.AntiAlias;
        if(Estilo==1){DrawWave(g,x,y,w,solid??Color.FromArgb(105,241,226));g.Restore(state);return;}
        if(Estilo==2){DrawSpectrum(g,x,y,w,ink??Color.White,solid??Color.FromArgb(255,106,61));g.Restore(state);return;}
        float step=w/Bars,width=step-2;
        using var colors=new LinearGradientBrush(new RectangleF(x-1,y-25,w+2,50),Color.White,Color.White,0f){
            InterpolationColors=new ColorBlend{
                Positions=[0,.45f,.8f,1],
                Colors=[Color.FromArgb(100,170,255),Color.FromArgb(105,241,226),Color.FromArgb(171,138,255),Color.FromArgb(255,138,208)]
            }};
        // No tema em relevo as barras são de uma cor só, que aparece no claro e no escuro.
        if(solid is {} one)colors.InterpolationColors=new ColorBlend{Positions=[0,1],Colors=[one,one]};
        using var pen=new Pen(colors,width){StartCap=LineCap.Round,EndCap=LineCap.Round};
        using var dot=new SolidBrush(solid is {} top?Color.FromArgb(150,top):Color.FromArgb(190,255,255,255));
        for(int i=0;i<Bars;i++){
            float center=x+i*step+step/2;
            if(level[i]>.01f){
                float half=Math.Max(.2f,level[i]*height-width/2);
                g.DrawLine(pen,center,y-half,center,y+half);
            }
            if(peak[i]>.06f)g.FillEllipse(dot,center-1,y-Math.Max(peak[i]*height,width/2)-4,2,2);
        }
        g.Restore(state);
    }

    public void Dispose()=>listener.Dispose();
}

// Topo da janela de Volume, sem piscar enquanto as barras se mexem.
internal sealed class SoundHeader : Panel {
    public SoundHeader()=>SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.SupportsTransparentBackColor,true);
}

[ComImport,Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAudioClient {
    [PreserveSig]int Initialize(int shareMode,int flags,long bufferDuration,long periodicity,nint format,nint session);
    [PreserveSig]int GetBufferSize(out uint frames);
    [PreserveSig]int GetStreamLatency(out long latency);
    [PreserveSig]int GetCurrentPadding(out uint frames);
    [PreserveSig]int IsFormatSupported(int shareMode,nint format,out nint closest);
    [PreserveSig]int GetMixFormat(out nint format);
    [PreserveSig]int GetDevicePeriod(out long normal,out long minimum);
    [PreserveSig]int Start();
    [PreserveSig]int Stop();
    [PreserveSig]int Reset();
    [PreserveSig]int SetEventHandle(nint handle);
    [PreserveSig]int GetService(in Guid id,[MarshalAs(UnmanagedType.IUnknown)]out object service);
}

[ComImport,Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAudioCaptureClient {
    [PreserveSig]int GetBuffer(out nint data,out uint frames,out uint flags,nint devicePosition,nint counterPosition);
    [PreserveSig]int ReleaseBuffer(uint frames);
    [PreserveSig]int GetNextPacketSize(out uint frames);
}
