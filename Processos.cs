using System.Diagnostics;
using System.Runtime.InteropServices;

// A lista de processos do Windows, lida de uma vez só.
internal static class ProcessList {
    internal readonly record struct Entry(string File,int Id,long Started,long Memory);
    static readonly Dictionary<string,string> names=new(StringComparer.OrdinalIgnoreCase);

    internal static List<Entry> Read(){
        var list=new List<Entry>(400);
        int size=1<<19;
        for(int attempt=0;attempt<6;attempt++){
            nint buffer=Marshal.AllocHGlobal(size);
            try{
                int status=NtQuerySystemInformation(5,buffer,size,out int needed);
                if(status==unchecked((int)0xC0000004)){size=Math.Max(size*2,needed+65536);continue;}
                if(status!=0||nint.Size!=8)break;
                for(nint entry=buffer;;){
                    int next=Marshal.ReadInt32(entry);
                    int length=(ushort)Marshal.ReadInt16(entry,56)/2;
                    int id=(int)Marshal.ReadIntPtr(entry,80);
                    if(id!=0&&length>0)list.Add(new(Marshal.PtrToStringUni(Marshal.ReadIntPtr(entry,64),length),id,
                        Marshal.ReadInt64(entry,32),Marshal.ReadInt64(entry,8)));
                    if(next==0)break;
                    entry+=next;
                }
                break;
            }finally{Marshal.FreeHGlobal(buffer);}
        }
        return list;
    }

    // Nome que o próprio programa declara ("Google Chrome"); sem isso, o nome do arquivo.
    internal static string Friendly(string file,int id){
        if(names.TryGetValue(file,out var known))return known;
        if(file=="Memory Compression")return "Compressão do Windows";
        if(file=="System")return "Windows (sistema)";
        if(file=="Registry")return "Registro do Windows";
        if(file.Equals("avp.exe",StringComparison.OrdinalIgnoreCase))return "Kaspersky";
        if(file.Equals("node.exe",StringComparison.OrdinalIgnoreCase))return "Node.js";
        if(file.Equals("svchost.exe",StringComparison.OrdinalIgnoreCase))return "Serviços do Windows";
        if(file.Equals("msedgewebview2.exe",StringComparison.OrdinalIgnoreCase))return "WebView2 (Edge)";
        var name=file.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)?file[..^4]:file;
        nint process=OpenProcess(0x1000,false,id);
        if(process!=0){
            try{
                var path=new System.Text.StringBuilder(1024);int length=path.Capacity;
                if(QueryFullProcessImageName(process,0,path,ref length)){
                    var description=FileVersionInfo.GetVersionInfo(path.ToString()).FileDescription?.Trim();
                    if(!string.IsNullOrEmpty(description))name=description;
                }
            }catch(Exception error) when(error is IOException or UnauthorizedAccessException or ArgumentException){}
            finally{CloseHandle(process);}
        }
        return names[file]=name;
    }

    [DllImport("ntdll.dll")] static extern int NtQuerySystemInformation(int kind,nint buffer,int size,out int needed);
    [DllImport("kernel32.dll")] static extern nint OpenProcess(uint access,bool inherit,int id);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageName(nint process,int flags,System.Text.StringBuilder path,ref int size);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(nint handle);
}

// Quem está usando a memória agora, com a mesma medida do Gerenciador de Tarefas
// (memória privada), somando os processos de um mesmo programa.
internal static class ProcessMemory {
    internal static List<(string Name,long Bytes)> Top(int count)=>
        ProcessList.Read().GroupBy(e=>e.File,StringComparer.OrdinalIgnoreCase)
            .Select(g=>(File:g.Key,g.First().Id,Bytes:g.Sum(e=>e.Memory)))
            .OrderByDescending(x=>x.Bytes).Take(count)
            .Select(x=>(ProcessList.Friendly(x.File,x.Id),x.Bytes)).ToList();
}

internal sealed partial class DesktopBar {
    ProcessCard? processCard;
    System.Windows.Forms.Timer? cardWait;
    bool HasCard=>hovered is "Memoria";

    // Chamado quando o mouse muda de lugar na barra.
    void HoverProcesses(){
        if(processCard!=null&&processCard.Tile!=hovered){processCard.Close();processCard=null;}
        if(!HasCard){cardWait?.Stop();return;}
        if(processCard!=null)return;
        // Só abre se o mouse parar um instante: passar por cima não pisca nada.
        if(cardWait==null){
            cardWait=new(){Interval=250};
            cardWait.Tick+=(_,_)=>{cardWait.Stop();ShowProcessCard();};
        }
        cardWait.Stop();cardWait.Start();
    }
    void ShowProcessCard(){
        if(IsDisposed||!HasCard||processCard!=null)return;
        var tile=hits.LastOrDefault(h=>h.Hint==hovered);
        if(tile==null)return;
        var card=new ProcessCard(this,hovered);
        var under=PointToScreen(new Point((int)((tile.Area.Left+tile.Area.Width/2)*ratio),(int)((tile.Area.Bottom+6)*ratio)));
        var screen=Screen.FromPoint(under).WorkingArea;
        int x=Math.Clamp(under.X-card.Width/2,screen.Left+4,Math.Max(screen.Left+4,screen.Right-card.Width-4));
        int y=under.Y;
        if(y+card.Height>screen.Bottom)y=PointToScreen(new Point(0,(int)(tile.Area.Top*ratio))).Y-card.Height-6;
        card.Location=new Point(x,y);
        card.Prepare();
        processCard=card;card.Show();
    }

    sealed class ProcessCard : Form {
        const int Wide=248;
        internal readonly string Tile;
        readonly DesktopBar bar;
        readonly float scale;
        readonly System.Windows.Forms.Timer refresh=new(){Interval=1000};
        List<(string Name,double Amount)> top=[];

        public ProcessCard(DesktopBar bar,string tile){
            this.bar=bar;Tile=tile;scale=bar.ratio;
            FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;
            AutoScaleMode=AutoScaleMode.None;DoubleBuffered=true;
            ClientSize=new Size((int)(Wide*scale),(int)(228*scale));
            // Mesmo recorte arredondado dos menus Jogos e Som.
            using(var frame=Rounded(new(0,0,Width,Height),20*scale))Region=new Region(frame);
            Sample();
            refresh.Tick+=(_,_)=>{Sample();Invalidate();};
            refresh.Start();
        }
        void Sample()=>top=ProcessMemory.Top(5).Select(p=>(p.Name,(double)p.Bytes)).ToList();
        protected override bool ShowWithoutActivation=>true;
        protected override CreateParams CreateParams{
            get{
                var p=base.CreateParams;
                p.ExStyle|=0x08000000|0x00000080|0x00000008;
                return p;
            }
        }
        // Fora do relevo, o fundo é o mesmo dos menus: a cor e o vidro escolhidos, copiados antes de aparecer.
        Bitmap? surface;
        internal void Prepare(){
            var cfg=bar.current;
            if(Relief.Of(cfg)==null)surface=MenuSurface.Create(Bounds,SafeColor(cfg.Fundo,Color.FromArgb(31,35,42)),cfg.VidroJogos,cfg.TransparenciaJogos);
        }

        string Format(double amount){
            var culture=System.Globalization.CultureInfo.GetCultureInfo("pt-BR");
            double mega=amount/1048576.0;
            return mega>=1024?(mega/1024).ToString("0.0",culture)+" GB":mega.ToString("0",culture)+" MB";
        }
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;
            var cfg=bar.current;
            var relief=Relief.Of(cfg);
            var ink=relief?.Ink??Legible(SafeColor(cfg.Fundo,Color.FromArgb(31,35,42)),SafeColor(cfg.Texto,Color.White));
            bool light=ink.GetBrightness()<.4f;
            var muted=relief?.Muted??(light?Color.FromArgb(27,67,100):DesktopBar.pale);
            var accent=relief?.Accent??(light?Color.DarkGoldenrod:Color.Yellow);
            if(relief!=null)g.Clear(relief.Board??relief.Base);
            else if(surface!=null)g.DrawImage(surface,0,0,Width,Height);
            g.ScaleTransform(scale,scale);
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            // Como na barra: o título salta e as leituras ficam num sulco.
            var groove=new RectangleF(10,50,Wide-20,168);
            relief?.Raised(g,new(10,10,Wide-20,32),16,2);
            relief?.Inset(g,groove,16);
            using var title=new Font("Segoe UI",15,FontStyle.Bold,GraphicsUnit.Pixel);
            using var label=new Font("Segoe UI",13,FontStyle.Regular,GraphicsUnit.Pixel);
            using var value=new Font("Segoe UI Semibold",13,FontStyle.Regular,GraphicsUnit.Pixel);
            using var inkBrush=new SolidBrush(ink);
            using var mutedBrush=new SolidBrush(muted);
            using var left=new StringFormat(StringFormatFlags.NoWrap){Trimming=StringTrimming.EllipsisCharacter};
            using var right=new StringFormat(StringFormatFlags.NoWrap){Alignment=StringAlignment.Far};
            g.DrawString("Memória agora",title,inkBrush,new PointF(19,16));
            bar.values.TryGetValue(Tile,out var total);
            var header="";
            if(total!=null&&total.Text.Length>1)header=$"{total.Text[1]}  ·  {total.Text[0]}";
            g.DrawString(header,label,mutedBrush,new RectangleF(0,18,Wide-20,20),right);
            const int valueWide=60;
            double largest=Math.Max(1,top.Count==0?1:top[0].Amount);
            for(int i=0;i<top.Count;i++){
                float y=57+i*32;
                g.DrawString(top[i].Name,label,inkBrush,new RectangleF(19,y,Wide-40-valueWide,19),left);
                g.DrawString(Format(top[i].Amount),value,inkBrush,new RectangleF(Wide-19-valueWide,y,valueWide,19),right);
                var track=new RectangleF(22,y+21,Wide-44,4);
                using(var path=Relief.Round(track,2))using(var empty=new SolidBrush(Color.FromArgb(45,muted)))g.FillPath(empty,path);
                var filled=new RectangleF(track.X,track.Y,(float)Math.Max(4,track.Width*top[i].Amount/largest),track.Height);
                using(var path=Relief.Round(filled,2))using(var full=new SolidBrush(accent))g.FillPath(full,path);
            }
        }
        protected override void Dispose(bool disposing){
            if(disposing){refresh.Dispose();surface?.Dispose();Region?.Dispose();}
            base.Dispose(disposing);
        }
    }
}
