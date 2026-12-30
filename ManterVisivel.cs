using System.Diagnostics;
using System.Runtime.InteropServices;

// Manter visível no Win+D: a barra passa a pertencer à área de trabalho. Assim o Windows
// a mostra junto com ela, sem piscar e sem nada ficar vigiando em segundo plano.
internal sealed partial class DesktopBar {
    [DllImport("user32.dll",EntryPoint="SetWindowLongPtrW")] static extern nint SetWindowLongPtr(nint hwnd,int index,nint value);
    [DllImport("user32.dll",EntryPoint="FindWindowW",CharSet=CharSet.Unicode)] static extern nint FindWindow(string type,string? title);
    [DllImport("user32.dll",EntryPoint="RegisterWindowMessageW",CharSet=CharSet.Unicode)] static extern int MessageNumber(string name);
    // O Windows avisa com esta mensagem quando o Explorer reinicia.
    static readonly int ExplorerBack=MessageNumber("TaskbarCreated");
    [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")] static extern nint GetWindowLongPtr(nint hwnd,int index);
    nint desktopOwner,formOwner; // formOwner = a dona que a janela tinha antes
    // Se o Explorer reiniciar, a janela vai junto com a área de trabalho: o painel reabre.
    internal bool LostDesktop {get;private set;}

    void PinToDesktop(){
        var owner=current.FixarNaAreaDeTrabalho?FindWindow("Progman",null):0;
        if(owner==desktopOwner)return;
        // Desligar devolve a janela exatamente como era antes de ligar.
        if(formOwner==0)formOwner=GetWindowLongPtr(Handle,-8);
        SetWindowLongPtr(Handle,-8,owner!=0?owner:formOwner);
        Layer.KeepOwner=owner!=0;
        desktopOwner=owner;
        if(peekTimer?.Enabled!=true)Layer.ToBottom(Handle);
    }
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(nint hwnd);
    [DllImport("user32.dll")] static extern nint GetShellWindow();
    // Ao fechar um menu o Windows deixa o foco na própria barra, e o Win+D não esconde
    // a janela que está com o foco. Aqui ela devolve o foco para a área de trabalho.
    void ReleaseFocus(){
        if(IsDisposed||Disposing||!IsHandleCreated)return;
        BeginInvoke(()=>{
            if(IsDisposed||GetForegroundWindow()!=Handle)return;
            SetForegroundWindow(GetShellWindow());
            if(peekTimer?.Enabled!=true)Layer.ToBottom(Handle);
        });
    }
    void NoteHandleLoss(){
        if(desktopOwner!=0&&!Disposing&&!RecreatingHandle)LostDesktop=true;
    }
    internal static void Reopen(){
        // Espera o Explorer voltar antes de abrir de novo.
        for(int i=0;i<60&&FindWindow("Progman",null)==0;i++)Thread.Sleep(500);
        Process.Start(new ProcessStartInfo(Environment.ProcessPath!){UseShellExecute=true})?.Dispose();
    }
}