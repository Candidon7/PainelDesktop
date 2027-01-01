using System.Runtime.InteropServices;

// Proteção para telas OLED: a barra muda alguns pixels de lugar de tempos em tempos
// e some quando o computador fica parado, voltando ao primeiro toque no mouse ou teclado.
internal sealed partial class DesktopBar {
    const int OledIdleMs=180_000, OledShiftMs=180_000;
    // Volta completa em torno da posição escolhida, a no máximo 4 pixels dela.
    static readonly Point[] oledPath=[new(0,0),new(4,0),new(4,4),new(0,4),new(-4,4),new(-4,0),new(-4,-4),new(0,-4),new(4,-4)];
    int oledStep;
    long oledNextShift;
    [StructLayout(LayoutKind.Sequential)] struct LastInput{public uint Size,Time;}
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput info);
    static uint IdleMs(){
        var info=new LastInput{Size=8};
        return GetLastInputInfo(ref info)?unchecked((uint)Environment.TickCount-info.Time):0;
    }
    Point OledShift=>current.ProtecaoOled?oledPath[oledStep]:Point.Empty;
    void OledTick(){
        if(IsDisposed||!IsHandleCreated)return;
        bool on=current.ProtecaoOled;
        if(on){
            long now=Environment.TickCount64;
            if(oledNextShift==0)oledNextShift=now+OledShiftMs;
            else if(now>=oledNextShift){oledStep=(oledStep+1)%oledPath.Length;oledNextShift=now+OledShiftMs;Render();}
        }else oledNextShift=0;
        // Some aos poucos e volta de uma vez.
        int alpha=on&&IdleMs()>=OledIdleMs?Math.Max(0,layer.Alpha-24):255;
        if(alpha==layer.Alpha)return;
        layer.Alpha=(byte)alpha;
        layer.Present(Handle,layerPosition.X,layerPosition.Y);
    }
}
