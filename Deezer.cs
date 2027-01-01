using System.Diagnostics;
using System.Runtime.InteropServices;

// Play pelo card com o app de música fechado.
// O Deezer de computador só aceita o play do Windows depois que algo já tocou nele.
// Para o play do card valer desde o começo, o painel acha o botão roxo na janela do Deezer
// e clica nele, sem mexer no mouse.
internal static class MusicWindow {
    [StructLayout(LayoutKind.Sequential)] struct Box { public int Left,Top,Right,Bottom; }
    [StructLayout(LayoutKind.Sequential)] struct Spot { public int X,Y; }
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window,out Box box);
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr window,IntPtr dc,uint flags);
    [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr window,ref Spot spot);
    [DllImport("user32.dll",EntryPoint="PostMessageW")] static extern bool PostMessage(IntPtr window,uint message,IntPtr w,IntPtr l);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr window,int command);

    public static IntPtr Find(string name){
        var found=IntPtr.Zero;
        foreach(var process in Process.GetProcessesByName(name))
            using(process)if(found==IntPtr.Zero)found=process.MainWindowHandle;
        return found;
    }
    // Minimizada a janela não se desenha: volta sem roubar o foco.
    public static bool Restore(IntPtr window){
        if(!IsIconic(window))return false;
        ShowWindow(window,4);
        return true;
    }
    public static void Minimize(IntPtr window)=>ShowWindow(window,7);

    public static bool ClickPlay(IntPtr window){
        if(!GetWindowRect(window,out var box))return false;
        int width=box.Right-box.Left,height=box.Bottom-box.Top;
        if(width<300||height<300)return false;
        using var picture=new Bitmap(width,height);
        using(var g=Graphics.FromImage(picture)){
            var dc=g.GetHdc();
            bool drawn=PrintWindow(window,dc,2);
            g.ReleaseHdc(dc);
            if(!drawn)return false;
        }
        // O botão é o círculo roxo no meio da faixa de baixo.
        int left=width,right=0,top=height,bottom=0,count=0;
        for(int y=Math.Max(0,height-200);y<height-10;y++)
            for(int x=width*2/5;x<width*3/5;x++){
                var c=picture.GetPixel(x,y);
                if(c.B<=215||c.R<=120||c.R>=200||c.G>=110)continue;
                count++;
                left=Math.Min(left,x);right=Math.Max(right,x);top=Math.Min(top,y);bottom=Math.Max(bottom,y);
            }
        int wide=right-left+1,tall=bottom-top+1;
        if(count<300||wide is <24 or >120||Math.Abs(wide-tall)>6)return false;
        var spot=new Spot{X=box.Left+(left+right)/2,Y=box.Top+(top+bottom)/2};
        ScreenToClient(window,ref spot);
        var at=(IntPtr)((spot.Y<<16)|(spot.X&0xFFFF));
        PostMessage(window,0x200,IntPtr.Zero,at);
        PostMessage(window,0x201,1,at);
        PostMessage(window,0x202,IntPtr.Zero,at);
        return true;
    }
}

internal sealed partial class DesktopBar {
    // Play numa linha de app fechado: abre o app, espera ele aparecer e já toca.
    string startingApp="";
    async Task PlayApp(string name){
        if(startingApp!="")return;
        startingApp=name;Render();
        bool opened=false,played=false;
        try{
            for(int attempt=0;attempt<30&&!played&&!IsDisposed;attempt++){
                if(await spotify.PlayAppSession(name)){played=true;break;}
                var window=MusicWindow.Find(name);
                if(window==IntPtr.Zero){
                    if(!opened){opened=true;OpenApp(name);}
                    await Task.Delay(700);
                    continue;
                }
                // O Spotify se apresenta ao Windows logo que abre; só o Deezer precisa do clique.
                if(name!="Deezer"||spotify.HasAppSession(name)){await Task.Delay(700);continue;}
                if(MusicWindow.Restore(window)){opened=true;await Task.Delay(500);}
                if(!MusicWindow.ClickPlay(window)){await Task.Delay(700);continue;}
                // Espera o Deezer se apresentar antes de clicar de novo: um segundo clique pausaria.
                for(int i=0;i<16&&!spotify.HasAppSession(name);i++)await Task.Delay(300);
            }
            // Se foi o painel que trouxe a janela, ela volta para a barra de tarefas.
            if(played&&opened&&MusicWindow.Find(name) is var shown&&shown!=IntPtr.Zero)MusicWindow.Minimize(shown);
            if(!played&&!IsDisposed)tips.Show("Não consegui dar o play. Aperte o play no "+name+".",this,PointToClient(Cursor.Position),4000);
        }finally{startingApp="";}
        if(IsDisposed)return;
        nextMedia=DateTime.MinValue;
        await RefreshMedia();
        Render();
    }
}
