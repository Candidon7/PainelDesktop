// Movimento de mola na abertura dos menus. Só roda enquanto o menu abre.
internal static class MenuSpring {
    internal static void Play(Form menu,Rectangle anchor){
        if(!SystemInformation.IsMenuAnimationEnabled)return;
        Point rest=menu.Location;
        // Menu abaixo do bloco desce a partir dele; menu acima sobe.
        int side=rest.Y>=anchor.Bottom?-1:1;
        float distance=22*menu.DeviceDpi/96f;
        menu.Top=rest.Y+side*(int)Math.Round(distance);
        var timer=new System.Windows.Forms.Timer{Interval=15};
        long started=0;
        timer.Tick+=(_,_)=>{
            float t=Math.Clamp((float)System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds/280,0,1);
            float spring=t>=1?0:MathF.Exp(-5*t)*MathF.Cos(9*t)*(1-t);
            menu.Top=rest.Y+side*(int)Math.Round(distance*spring);
            if(t>=1)timer.Stop();
        };
        menu.Shown+=(_,_)=>{started=System.Diagnostics.Stopwatch.GetTimestamp();timer.Start();};
        menu.Disposed+=(_,_)=>timer.Dispose();
    }
}
