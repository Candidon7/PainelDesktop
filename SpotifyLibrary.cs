using System.Diagnostics;
using System.Text.Json;

internal static class SpotifyLibrary {
    static readonly string aliases=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Microsoft","WindowsApps");
    static readonly string cli=Path.Combine(aliases,"spotify_cli.exe");
    static async Task<string?> Run(params string[] args){
        try{
            var start=new ProcessStartInfo(cli){UseShellExecute=false,CreateNoWindow=true,
                RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=System.Text.Encoding.UTF8};
            foreach(var arg in args)start.ArgumentList.Add(arg);
            start.ArgumentList.Add("--format");start.ArgumentList.Add("json");
            using var process=Process.Start(start);
            if(process==null)return null;
            var output=process.StandardOutput.ReadToEndAsync();
            var errors=process.StandardError.ReadToEndAsync();
            try{await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(4));}
            catch(TimeoutException){if(!process.HasExited)process.Kill();return null;}
            await errors;
            return process.ExitCode==0?await output:null;
        }catch(Exception e) when(e is System.ComponentModel.Win32Exception or IOException or InvalidOperationException or UnauthorizedAccessException){return null;}
    }
    public static async Task<bool> Transport(bool play){
        if(!File.Exists(cli))return false;
        var processes=Process.GetProcessesByName("Spotify");
        foreach(var p in processes)p.Dispose();
        bool launch=play && processes.Length==0;
        if(launch){
            try{
                using var app=Process.Start(new ProcessStartInfo(Path.Combine(aliases,"Spotify.exe"),"--minimized"){
                    UseShellExecute=false,WindowStyle=ProcessWindowStyle.Hidden});
            }catch(System.ComponentModel.Win32Exception){return false;}
        }
        var watch=Stopwatch.StartNew();
        do{
            if(launch)await Task.Delay(500);
            if(await Run(play?"resume":"pause")!=null)return true;
        }while(launch && watch.Elapsed.TotalSeconds<10);
        return false;
    }
}
