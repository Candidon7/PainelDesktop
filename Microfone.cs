using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

// Microfones na janela de Volume: aba própria, escolha do aparelho e um botão para calar.
// O painel não grava nem ouve: só lê os nomes e liga ou desliga o mudo do Windows.

internal sealed record MicState(IReadOnlyList<SoundDevice> Devices,string? Current,bool Muted);

internal sealed partial class SystemAudio {
    // Os que o próprio botão calou: só eles voltam, sem religar o que já estava mudo por outro motivo.
    static readonly HashSet<string> silenced=[];

    string? DefaultCapture(int role){
        if(Enumerator.GetDefaultAudioEndpoint(1,role,out var device)<0)return null;
        try{return device.GetId(out var id)<0?null:id;}
        finally{Release(device);}
    }

    // "Mudo" só quando todos estão mudos: basta um aberto para alguém poder ouvir.
    internal MicState ReadMics(){
        var devices=Endpoints(1);
        bool muted=devices.Count>0;
        ForEachMic((_,volume)=>{if(volume==null||volume.GetMute(out bool off)<0||!off)muted=false;});
        return new(devices,DefaultCapture(0),muted);
    }

    // Cala todos os microfones ligados, para valer mesmo em programa que usa outro que não o padrão.
    internal void MuteMics(bool mute){
        var defaults=new[]{DefaultCapture(0),DefaultCapture(2)};
        lock(silenced){
            ForEachMic((id,volume)=>{
                if(volume==null||volume.GetMute(out bool off)<0)return;
                if(mute){
                    if(!off&&volume.SetMute(true,Guid.Empty)>=0)silenced.Add(id);
                }else if(off&&(silenced.Contains(id)||defaults.Contains(id)))volume.SetMute(false,Guid.Empty);
            });
            if(!mute)silenced.Clear();
        }
    }

    void ForEachMic(Action<string,IEndpointVolume?> visit){
        if(Enumerator.EnumAudioEndpoints(1,1,out var devices)<0)return;
        try{
            devices.GetCount(out uint count);
            for(uint i=0;i<count;i++){
                if(devices.Item(i,out var device)<0)continue;
                object? volume=null;
                try{
                    if(device.GetId(out var id)<0)continue;
                    if(device.Activate(VolumeInterface,23,0,out volume)<0)volume=null;
                    visit(id,volume as IEndpointVolume);
                }finally{Release(volume);Release(device);}
            }
        }finally{Release(devices);}
    }
}

// Abas "Saída | Microfone" e o botão do microfone. Sem microfone, fica só o título das saídas.
internal sealed class SoundTabs : Control {
    int selected;
    bool hasMic,muted;
    internal Relief? Skin;
    internal SoundPaint Paint2=SoundPaint.Default;
    internal Action<int>? TabChanged;
    internal Action<bool>? MuteChanged;

    public SoundTabs(){
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|
            ControlStyles.Selectable|ControlStyles.SupportsTransparentBackColor,true);
        BackColor=Color.Transparent;TabStop=true;AccessibleName="Dispositivo de saída ou microfone";
    }
    internal int Selected=>selected;
    internal void Show(bool available,bool off){
        if(available==hasMic&&off==muted)return;
        hasMic=available;muted=off;
        AccessibleDescription=muted?"Microfone mudo":"Microfone ligado";
        if(!hasMic)Choose(0);
        Invalidate();
    }
    void Choose(int tab){
        if(tab==selected)return;
        selected=tab;Invalidate();TabChanged?.Invoke(tab);
    }
    void ToggleMute(){
        muted=!muted;Invalidate();MuteChanged?.Invoke(muted);
    }

    float K=>DeviceDpi/96f;
    int D(float n)=>(int)Math.Round(n*K);
    RectangleF Track=>new(D(4),D(7),D(268),D(36));
    RectangleF MuteButton=>new(Width-D(56),D(7),D(52),D(36));

    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);
        var g=e.Graphics;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        const TextFormatFlags flags=TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix;
        using var strong=new Font("Segoe UI",10F,FontStyle.Bold);
        if(!hasMic){
            TextRenderer.DrawText(g,"Dispositivo de saída",strong,new Rectangle(D(4),0,Width-D(8),Height),ForeColor,flags);
            return;
        }
        var quiet=Skin?.Muted??Paint2.Quiet;
        var accent=Skin?.Accent??Paint2.Accent;
        var track=Track;
        var tab=new RectangleF(track.X+(selected==0?D(3):D(132)),track.Y+D(3),D(133),D(30));
        if(Skin!=null){
            Skin.Inset(g,track,D(18),2*K);
            Skin.Raised(g,tab,D(15),2.2f*K);
        }else{
            Fill(g,track,D(18),Paint2.Rail);
            Fill(g,tab,D(15),Paint2.Tone(.24f));
        }
        var half=new Rectangle((int)track.X,(int)track.Y,D(134),(int)track.Height);
        TextRenderer.DrawText(g,"Saída",strong,half,selected==0?ForeColor:quiet,flags|TextFormatFlags.HorizontalCenter);
        half.X+=D(134);
        TextRenderer.DrawText(g,"Microfone",strong,half,selected==1?ForeColor:quiet,flags|TextFormatFlags.HorizontalCenter);

        var button=MuteButton;
        if(Skin!=null){
            if(muted)Skin.Inset(g,button,D(10),2*K);else Skin.Raised(g,button,D(10),2.2f*K);
        }else Fill(g,button,D(10),Paint2.Tone(.1f));
        using var glyph=new Font("Segoe MDL2 Assets",14F);
        TextRenderer.DrawText(g,"\uE720",glyph,Rectangle.Round(button),muted?Color.Salmon:accent,flags|TextFormatFlags.HorizontalCenter);
        if(muted){
            // Risco por cima: mudo fica claro mesmo sem olhar a cor.
            float cx=button.X+button.Width/2,cy=button.Y+button.Height/2;
            using var slash=new Pen(Color.Salmon,2.2f*K){StartCap=LineCap.Round,EndCap=LineCap.Round};
            g.DrawLine(slash,cx-9*K,cy-9*K,cx+9*K,cy+9*K);
        }
        if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,Rectangle.Round(track));
    }
    static void Fill(Graphics g,RectangleF box,int radius,Color color){
        using var shape=RoundedButton.Rounded(Rectangle.Round(box),radius);
        using var brush=new SolidBrush(color);
        g.FillPath(brush,shape);
    }

    int Hit(Point point){
        if(!hasMic)return -1;
        if(MuteButton.Contains(point))return 2;
        var track=Track;
        return !track.Contains(point)?-1:point.X<track.X+D(134)?0:1;
    }
    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);
        if(e.Button!=MouseButtons.Left)return;
        int hit=Hit(e.Location);
        if(hit==2)ToggleMute();
        else if(hit>=0)Choose(hit);
    }
    protected override void OnMouseMove(MouseEventArgs e){
        base.OnMouseMove(e);
        Cursor=Hit(e.Location)>=0?Cursors.Hand:Cursors.Default;
    }
    protected override bool IsInputKey(Keys keyData)=>keyData is Keys.Left or Keys.Right||base.IsInputKey(keyData);
    protected override void OnKeyDown(KeyEventArgs e){
        base.OnKeyDown(e);
        if(!hasMic)return;
        if(e.KeyCode==Keys.Left)Choose(0);
        else if(e.KeyCode==Keys.Right)Choose(1);
        else if(e.KeyCode==Keys.Space){e.Handled=true;ToggleMute();}
    }
}
