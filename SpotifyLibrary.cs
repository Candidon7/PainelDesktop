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
    static async Task<bool?> Contains(string uri){
        var json=await Run("library","contains",uri);
        if(string.IsNullOrEmpty(json))return null;
        using var doc=JsonDocument.Parse(json);
        return doc.RootElement.TryGetProperty("contains",out var result)&&result.TryGetProperty(uri,out var value)
            ?value.GetBoolean():null;
    }
    public static async Task<bool?> Check(string title,string artist,bool save){
        try{
            var json=await Run("now-playing");
            if(string.IsNullOrEmpty(json))return null;
            using var doc=JsonDocument.Parse(json);
            if(!doc.RootElement.TryGetProperty("currently_playing",out var current))return null;
            var uri=current.GetProperty("uri").GetString();
            var label=current.GetProperty("description").GetString();
            if(uri==null||!uri.StartsWith("spotify:track:",StringComparison.Ordinal)||string.IsNullOrWhiteSpace(title)
                ||label==null||!label.StartsWith(title,StringComparison.OrdinalIgnoreCase)
                ||!label.Contains(artist.Split(',')[0].Trim(),StringComparison.OrdinalIgnoreCase))return null;
            var liked=await Contains(uri);
            if(!save||liked!=false)return liked;
            if(await Run("library","add",uri)==null)return null;
            for(int i=0;i<3;i++){
                await Task.Delay(250);
                if(await Contains(uri)==true)return true;
            }
        }catch(Exception e) when(e is JsonException or InvalidOperationException or KeyNotFoundException){}
        return null;
    }
}
