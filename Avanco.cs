using System.Runtime.InteropServices;

// Roda do mouse sobre a barra de tempo ou o anel: avança ou volta dentro da mesma música.
internal sealed partial class Spotify {
    TimeSpan seekPosition;
    DateTimeOffset seekAt;
    string seekTrack="";

    // Logo após avançar, o Windows ainda informa a posição antiga por um instante.
    TimeSpan Seeked(TimeSpan reported){
        var elapsed=DateTimeOffset.UtcNow-seekAt;
        if(seekTrack!=State.Title||elapsed.TotalSeconds>2)return reported;
        return State.Playing?seekPosition+elapsed:seekPosition;
    }
    public async Task<bool> SeekBy(double seconds){
        var target=session;
        if(target==null||Timeline() is not {} time)return false;
        var position=time.Position+TimeSpan.FromSeconds(seconds);
        // Para um segundo antes do fim, para o scroll não pular a faixa.
        var last=time.Duration-TimeSpan.FromSeconds(1);
        if(position>last)position=last;
        if(position<TimeSpan.Zero)position=TimeSpan.Zero;
        seekPosition=position;seekAt=DateTimeOffset.UtcNow;seekTrack=State.Title;
        try{
            var start=target.GetTimelineProperties().StartTime;
            bool accepted=await target.TryChangePlaybackPositionAsync((start+position).Ticks).AsTask().WaitAsync(TimeSpan.FromMilliseconds(650));
            if(!accepted)seekTrack="";
            return accepted;
        }catch(Exception e) when(e is COMException or TimeoutException or InvalidOperationException or NullReferenceException){seekTrack="";return false;}
    }
}

internal sealed partial class DesktopBar {
    RectangleF coverArea,previewCoverArea,previewRailArea,previewRingArea,otherRingArea;
    VolumeWheel seekWheel;
    long seekUntil;

    bool SeekFromCover(MouseEventArgs e){
        var point=new PointF(e.X/ratio,e.Y/ratio);
        if(otherSeekArea.Contains(point)||otherRingArea.Contains(point)){
            if(e is HandledMouseEventArgs other)other.Handled=true;
            int jumps=seekWheel.Consume(e.Delta)/2;
            if(jumps!=0)_=SeekOtherRow(jumps*5);
            return true;
        }
        if(!previewRailArea.Contains(point)&&!previewRingArea.Contains(point))return false;
        if(e is HandledMouseEventArgs handled)handled.Handled=true;
        // Consume devolve 2 por clique da roda; cada clique vale 5 segundos.
        int steps=seekWheel.Consume(e.Delta)/2;
        if(steps!=0)_=SeekTrack(steps*5);
        return true;
    }
    async Task SeekOtherRow(int seconds){
        await spotify.SeekOther(seconds);
        await Task.Delay(120);
        if(!IsDisposed)Render();
    }
    async Task SeekTrack(int seconds){
        seekUntil=Environment.TickCount64+800;
        HideOverlayLater();
        var request=spotify.SeekBy(seconds);
        Render();
        if(!await request&&!IsDisposed){seekUntil=0;tips.Show(spotify.Browser?"O navegador não aceitou avançar este vídeo.":"O "+spotify.Service+" não aceitou avançar esta faixa.",this,PointToClient(Cursor.Position),1800);}
        if(!IsDisposed)Render();
    }
    // Mostra o tempo no próprio card enquanto a pessoa avança ou volta.
    void DrawSeek(Graphics g,RectangleF area,Color ink,Color accent){
        if(spotify.Timeline() is not {} time)return;
        DrawText(g,$"{Stamp(time.Position)} / {Stamp(time.Duration)}",small,ink,new(area.X,area.Y+4,area.Width,20));
        var rail=new RectangleF(area.X,area.Y+29,area.Width,4);
        Fill(g,rail,2,Alpha(ink,55));
        if(time.Fraction>0)Fill(g,new(rail.X,rail.Y,Math.Max(4,rail.Width*time.Fraction),4),2,accent);
    }
}
