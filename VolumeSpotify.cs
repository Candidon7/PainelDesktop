using System.Runtime.InteropServices;

// Roda do mouse sobre o card do Spotify: muda só o volume do Spotify no misturador do Windows.
internal sealed partial class SystemAudio {
    [ComImport,Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISimpleVolume {
        [PreserveSig] int SetMasterVolume(float level,ref Guid context);
        [PreserveSig] int GetMasterVolume(out float level);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)]bool muted,ref Guid context);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)]out bool muted);
    }
    // Devolve o novo volume de 0 a 100, ou null quando o Spotify não tem áudio nesta saída.
    public int? ChangeSpotifyVolume(int change,string? player=null){
        if(player!=null){
            // Outra linha do card duplo: mexe nela e volta a medir o tocador do card.
            var shown=Player;
            Player=player;
            try{return ChangeSpotifyVolume(change);}
            finally{Player=shown;FindSpotify();}
        }
        FindSpotify();
        float? current=null;
        foreach(var session in meters)
            if(session is ISimpleVolume volume&&volume.GetMasterVolume(out float level)>=0)
                current=Math.Max(current??0,level);
        if(current is not float value)return null;
        int target=Math.Clamp((int)Math.Round(value*100)+change,0,100);
        var context=Guid.Empty;
        foreach(var session in meters)
            if(session is ISimpleVolume volume)volume.SetMasterVolume(target/100f,ref context);
        return target;
    }
}

internal sealed partial class DesktopBar {
    VolumeWheel spotifyWheel;
    long spotifyVolumeUntil;
    int? spotifyVolume;

    // Redesenha na hora certa, sem esperar a atualização de 1 segundo da barra.
    System.Windows.Forms.Timer? overlayTimer;
    void HideOverlayLater(){
        if(overlayTimer==null){
            overlayTimer=new System.Windows.Forms.Timer{Interval=820};
            overlayTimer.Tick+=(_,_)=>{overlayTimer.Stop();if(!IsDisposed)Render();};
            Disposed+=(_,_)=>overlayTimer.Dispose();
        }
        overlayTimer.Stop();overlayTimer.Start();
    }
    bool AdjustSpotify(MouseEventArgs e){
        if(At(e.Location)?.IsMedia!=true)return false;
        if(e is HandledMouseEventArgs handled)handled.Handled=true;
        int change=spotifyWheel.Consume(e.Delta);
        if(change==0)return true;
        var point=new PointF(e.X/ratio,e.Y/ratio);
        if(shownRow.Contains(point)||otherRow.Contains(point)){AdjustRow(otherRow.Contains(point),change);return true;}
        try{spotifyVolume=audio.ChangeSpotifyVolume(change);}
        catch(COMException){spotifyVolume=null;}
        spotifyVolumeUntil=Environment.TickCount64+800;
        HideOverlayLater();
        Render();
        return true;
    }
    // No card duplo a roda vale para a linha onde o mouse está.
    RectangleF shownRow,otherRow,otherSeekArea;
    int? rowVolume; long rowVolumeUntil; bool rowVolumeOther;
    void AdjustRow(bool other,int change){
        string? player=other?spotify.OtherProcess:null;
        try{rowVolume=!other||player!=null?audio.ChangeSpotifyVolume(change,player):null;}
        catch(COMException){rowVolume=null;}
        rowVolumeOther=other;rowVolumeUntil=Environment.TickCount64+800;
        HideOverlayLater();
        Render();
    }

    // Mostra o nível no próprio card por um instante, no lugar do nome da música.
    void DrawSpotifyVolume(Graphics g,RectangleF area,Color ink,Color accent)=>DrawSpotifyVolume(g,area,ink,accent,spotifyVolume);
    void DrawSpotifyVolume(Graphics g,RectangleF area,Color ink,Color accent,int? volume){
        if(volume is not int level){
            DrawText(g,"Dê play primeiro",body,ink,area);return;
        }
        DrawText(g,$"Volume {level}%",bold,ink,new(area.X,area.Y+4,area.Width,20));
        var rail=new RectangleF(area.X,area.Y+29,area.Width,4);
        Fill(g,rail,2,Alpha(ink,55));
        if(level>0)Fill(g,new(rail.X,rail.Y,Math.Max(4,rail.Width*level/100f),4),2,accent);
    }
}
