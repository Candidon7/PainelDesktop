using System.Runtime.InteropServices;

// Relato #8 no GitHub: no segundo monitor a barra abria invisível e só aparecia depois de
// mexer na margem superior. Nos primeiros segundos ela faz isso sozinha: desce 1 pixel e volta.
internal sealed partial class DesktopBar {
    readonly System.Windows.Forms.Timer nudge=new(){Interval=250};
    int nudgeTick,nudgeOffset,nudged;

    void WatchOtherScreen(){
        Support.Bar=BarReport;
        nudge.Tick+=(_,_)=>{
            if(IsDisposed){nudge.Stop();return;}
            nudgeTick++;
            // 1 s, 3 s e 8 s depois de abrir: desce num tique e volta no seguinte.
            bool down=nudgeTick is 4 or 12 or 32,back=nudgeTick is 5 or 13 or 33;
            // No monitor principal nada muda.
            if(back&&nudgeOffset!=0){nudgeOffset=0;Render();}
            else if(down&&!BarScreen().Primary){nudgeOffset=1;nudged++;Render();}
            if(nudgeTick>=33)nudge.Stop();
        };
        nudge.Start();
    }
    Screen BarScreen()=>Screen.AllScreens.FirstOrDefault(s=>s.DeviceName==current.Monitor)??Screen.PrimaryScreen!;

    // 1.2.3.1 mostrou a barra medindo 16 × 16 no 2º monitor: algo a encolhe depois de desenhada.
    // O tamanho é sempre o do desenho; pedido diferente é desfeito e anotado no diagnóstico.
    int resized,resizedByOthers,hidden;
    string asked="";
    void KeepSize(ref Message message){
        const uint noSize=0x1,hide=0x80;
        var drawn=layer.Drawn;
        var wanted=Marshal.PtrToStructure<Placement>(message.LParam);
        if((wanted.Flags&hide)!=0)hidden++;
        if(drawn.Width<=0||(wanted.Flags&noSize)!=0||(wanted.Width==drawn.Width&&wanted.Height==drawn.Height))return;
        resized++;if(FromOtherProgram())resizedByOthers++;
        asked=$"{wanted.Width} × {wanted.Height}";
        wanted.Width=drawn.Width;wanted.Height=drawn.Height;
        Marshal.StructureToPtr(wanted,message.LParam,false);
    }
    [StructLayout(LayoutKind.Sequential)] struct Placement{public nint Window,After;public int X,Y,Width,Height;public uint Flags;}
    // Mensagem enviada de fora desta thread: veio de outro programa.
    [DllImport("user32.dll",EntryPoint="InSendMessage")] static extern bool FromOtherProgram();

    // Só medidas e nomes internos de janelas: nada de títulos, arquivos ou dados pessoais.
    string BarReport(){
        var lines=new List<string>();
        var chosen=BarScreen();
        int number=1;
        foreach(var s in Screen.AllScreens)
            lines.Add($"Monitor {number++}: {s.Bounds.Width} × {s.Bounds.Height} em {s.Bounds.X},{s.Bounds.Y} • área útil {s.WorkingArea.Top} a {s.WorkingArea.Bottom}"+
                (s.Primary?" • principal":"")+(s.DeviceName==chosen.DeviceName?" • com a barra":""));
        if(!IsHandleCreated||IsDisposed)return string.Join(Environment.NewLine,lines);
        WindowBox(Handle,out var bar);
        lines.Add($"Barra: {bar.Left},{bar.Top} a {bar.Right},{bar.Bottom} • visível {IsWindowVisible(Handle)} • margem {current.Topo} • Win+D {current.FixarNaAreaDeTrabalho} • ajustes ao abrir {nudged}");
        lines.Add($"Desenho: {layer.Drawn.Width} × {layer.Drawn.Height} • falha ao desenhar {layer.Failure}");
        lines.Add($"Encolher desfeito: {resized} (de outro programa: {resizedByOthers}){(asked.Length==0?"":$" • último pedido {asked}")} • pedidos para esconder: {hidden}");
        var above=new List<string>();
        var name=new System.Text.StringBuilder(128);
        for(nint h=NextWindow(Handle,3);h!=0&&above.Count<6;h=NextWindow(h,3)){
            if(!IsWindowVisible(h)||(Cloaked(h,14,out int hidden,4)==0&&hidden!=0))continue;
            if(!WindowBox(h,out var box)||box.Left>=bar.Right||box.Right<=bar.Left||box.Top>=bar.Bottom||box.Bottom<=bar.Top)continue;
            WindowClass(h,name,name.Capacity);above.Add(name.ToString());
        }
        lines.Add("Por cima da barra: "+(above.Count==0?"nada":string.Join(", ",above)));
        return string.Join(Environment.NewLine,lines);
    }
    [StructLayout(LayoutKind.Sequential)] struct Box{public int Left,Top,Right,Bottom;}
    [DllImport("user32.dll",EntryPoint="GetWindowRect")] static extern bool WindowBox(nint hwnd,out Box box);
    [DllImport("user32.dll",EntryPoint="GetWindow")] static extern nint NextWindow(nint hwnd,uint command);
    [DllImport("user32.dll",EntryPoint="GetClassNameW",CharSet=CharSet.Unicode)] static extern int WindowClass(nint hwnd,System.Text.StringBuilder name,int size);
    [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")] static extern int Cloaked(nint hwnd,int attribute,out int value,int size);
}
