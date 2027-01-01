using System.Drawing.Drawing2D;

// Alerta de temperatura: acende o bloco quando CPU ou GPU fica no limite escolhido.
internal struct TemperatureAlert {
    long since;
    public bool On {get;private set;}
    // Picos rápidos não contam: exige 10 s no limite e só apaga 3 °C abaixo.
    public void Update(double? temperature,int limit,long now){
        if(temperature is not double value){since=0;On=false;return;}
        if(On){
            if(value<=limit-3){On=false;since=0;}
        }else if(value>=limit){
            if(since==0)since=now;
            else if(now-since>=10000)On=true;
        }else since=0;
    }
}

internal sealed partial class DesktopBar {
    static readonly Color alertRed=Color.FromArgb(255,86,86);
    TemperatureAlert cpuAlert,gpuAlert;
    long cpuNotified=long.MinValue/2,gpuNotified=long.MinValue/2;

    bool Alerting(string key)=>key=="CPU"?cpuAlert.On:key=="GPU"&&gpuAlert.On;

    double? Temperature(string key)=>
        current.AlertaTemperatura&&current.Visiveis[key]&&values.TryGetValue(key,out var reading)&&reading.Text.Length>1
        &&double.TryParse(reading.Text[1].Split(' ')[0],out double value)?value:null;

    void CheckTemperatures(){
        Check("CPU",ref cpuAlert,current.LimiteCpu,ref cpuNotified);
        Check("GPU",ref gpuAlert,current.LimiteGpu,ref gpuNotified);
    }
    void Check(string key,ref TemperatureAlert alert,int limit,ref long notified){
        bool before=alert.On;
        long now=Environment.TickCount64;
        double? temperature=Temperature(key);
        alert.Update(temperature,limit,now);
        // No máximo um aviso do Windows a cada 5 minutos por componente.
        if(!before&&alert.On&&current.AvisoTemperatura&&now-notified>=300000){
            notified=now;
            tray.ShowBalloonTip(6000,"Painel Desktop",$"{key} a {temperature:0} °C",ToolTipIcon.Warning);
        }
    }
    void DrawAlert(Graphics g,RectangleF box){
        var state=g.Save();
        using(var inside=Rounded(box,21))g.SetClip(inside,CombineMode.Exclude);
        for(int spread=9;spread>=1;spread--){
            using var ring=Rounded(RectangleF.Inflate(box,spread,spread),21+spread);
            using var soft=new SolidBrush(Alpha(alertRed,17));
            g.FillPath(soft,ring);
        }
        g.Restore(state);
        using var edge=Rounded(RectangleF.Inflate(box,-.7f,-.7f),20.3f);
        using var pen=new Pen(Alpha(alertRed,215),1.5f);
        g.DrawPath(pen,edge);
    }
}
