using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Buffers;
using System.Text.Json;

internal sealed record Reading(string[] Text, int? Ring=null,BatteryDevice[]? Devices=null);
internal sealed class Sampler : IDisposable {
    static readonly double[] EmptySystem=new double[3];
    static readonly double?[] EmptySensors=new double?[7];
    readonly string disk=Path.GetPathRoot(Environment.SystemDirectory)!;
    readonly string battery=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"WirelessBattery","status.json");
    readonly string sessions=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".codex","sessions");
    readonly TimeProvider clock=TimeProvider.System;
    readonly Dictionary<string,(long rx,long tx)> previous=[];
    long sampled;
    DateTime nextCapacity=DateTime.MinValue,nextCodex=DateTime.MinValue,nextBattery=DateTime.MinValue;
    int? capacity;
    Reading codex=new(["Codex —"]), batteries=new([]);
    readonly DiskCounters io;
    readonly GpuCounters gpuCounters=new();
    public Sampler(){io=new(disk.TrimEnd('\\'));}
    static string F(double? x,string unit,string format="0")=>x.HasValue?x.Value.ToString(format)+unit:"—";
    public Dictionary<string,Reading> Read(IReadOnlyDictionary<string,bool>? visible=null){
        bool Enabled(string key)=>visible==null||visible.TryGetValue(key,out bool enabled)&&enabled;
        var os=Enabled("CPU")||Enabled("Memoria")?DesktopMetrics.SystemValues():EmptySystem;
        var t=Enabled("CPU")||Enabled("GPU")||Enabled("Disco")?DesktopMetrics.Sensors():EmptySensors;
        double? gpuLoad=t[1];
        // Em algumas placas o HWiNFO dá as temperaturas mas não o uso; aí o uso vem do Windows.
        if(Enabled("GPU") && t[6]==null && t[1]==null)
            gpuLoad=gpuCounters.Read();
        else gpuCounters.Dispose();
        var now=DateTime.UtcNow;
        if(Enabled("Disco")&&now>=nextCapacity){
            nextCapacity=now.AddSeconds(30);
            try{
                var d=new DriveInfo(disk);
                capacity=(int)Math.Round(100*(1-d.TotalFreeSpace/(double)d.TotalSize));
            }catch(IOException){capacity=null;}
        }
        if(Enabled("Bateria")&&now>=nextBattery){nextBattery=now.AddSeconds(5);batteries=ReadBatteries(now);}
        if(Enabled("Codex")&&now>=nextCodex){nextCodex=now.AddSeconds(12);codex=ReadCodex();}
        if(!Enabled("Rede")){previous.Clear();sampled=0;}
        var (rx,tx)=Enabled("Rede")?Network():(null,null);
        var (read,write)=Enabled("Disco")?io.Read():(null,null);
        return new(){
            ["CPU"]=new([F(os[0],"%"),F(t[0]," °C"),"PCH "+F(t[5]," °C")]),
            ["GPU"]=new([F(gpuLoad,"%"),F(t[2]," °C"),"HS "+F(t[3]," °C")]),
            ["Memoria"]=new([F(os[1],"%"),F(os[2]," GB","0.0")],(int)Math.Round(os[1])),
            ["Disco"]=new([F(t[4]," °C"),"L "+F(read/1e6," MB/s","0.0"),"G "+F(write/1e6," MB/s","0.0")],capacity),
            ["Rede"]=new(["↓ "+F(rx*8/1e6," Mb/s","0.00"),"↑ "+F(tx*8/1e6," Mb/s","0.00")]),
            ["Codex"]=codex,["Bateria"]=batteries
        };
    }
    (double?,double?) Network(){
        long now=clock.GetTimestamp(), rx=0,tx=0;
        var elapsed=sampled==0?0:clock.GetElapsedTime(sampled,now).TotalSeconds;
        sampled=now;
        var live=new HashSet<string>();
        foreach(var n in NetworkInterface.GetAllNetworkInterfaces()){
            if(n.OperationalStatus!=OperationalStatus.Up || n.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)continue;
            if(n.Description.Contains("Virtual",StringComparison.OrdinalIgnoreCase) || n.Description.Contains("VPN",StringComparison.OrdinalIgnoreCase))continue;
            try{
                var stat=n.GetIPStatistics();
                if(previous.TryGetValue(n.Id,out var p)){
                    rx+=Math.Max(0,stat.BytesReceived-p.rx);
                    tx+=Math.Max(0,stat.BytesSent-p.tx);
                }
                previous[n.Id]=(stat.BytesReceived,stat.BytesSent);
                live.Add(n.Id);
            }catch(NetworkInformationException){}
        }
        foreach(var id in previous.Keys.Where(id=>!live.Contains(id)).ToArray())previous.Remove(id);
        return elapsed>0?(rx/elapsed,tx/elapsed):(null,null);
    }
    Reading ReadBatteries(DateTime now){
        try{
            using var doc=JsonDocument.Parse(File.ReadAllText(battery));
            var root=doc.RootElement;
            var age=(now-root.GetProperty("updated").GetDateTime().ToUniversalTime()).TotalSeconds;
            if(age is < -10 or >= 180)return new([]);
            var devices=new List<BatteryDevice>();
            foreach(var item in root.GetProperty("devices").EnumerateArray()){
                if(!item.GetProperty("connected").GetBoolean() || !item.GetProperty("live").GetBoolean())continue;
                if(!item.GetProperty("percent").TryGetInt32(out int pct)||pct is <0 or >100)continue;
                var name=item.GetProperty("name").GetString();
                if(!string.IsNullOrWhiteSpace(name))devices.Add(BatteryDevice.From(item,name,pct));
            }
            return new([],Devices:devices.ToArray());
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException or KeyNotFoundException or FormatException){return new([]);}
    }
    Reading ReadCodex(){
        var now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        try{
            var logs=Enumerable.Range(0,14).Select(day=>Path.Combine(sessions,DateTime.Now.AddDays(-day).ToString("yyyy/MM/dd")))
                .Where(Directory.Exists).SelectMany(path=>new DirectoryInfo(path).EnumerateFiles("*.jsonl"))
                .OrderByDescending(file=>file.LastWriteTimeUtc).Take(4);
            foreach(var log in logs){
                var current=ReadCodexLog(log,now);
                if(current!=null)return current;
            }
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException or InvalidOperationException){}
        return new(["Codex —"]);
    }
    static Reading? ReadCodexLog(FileInfo log,long now){
        using var stream=log.Open(FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
        int length=(int)Math.Min(stream.Length,524288);
        if(length==0)return null;
        stream.Seek(-length,SeekOrigin.End);
        var buffer=ArrayPool<byte>.Shared.Rent(length);
        try{
            int end=stream.ReadAtLeast(buffer.AsSpan(0,length),length,false);
            while(end>0){
                int start=buffer.AsSpan(0,end).LastIndexOf((byte)'\n')+1;
                var line=buffer.AsMemory(start,end-start);
                end=start-1;
                if(line.Span.IndexOf("\"rate_limits\""u8)<0)continue;
                try{
                    using var parsed=JsonDocument.Parse(line);
                    if(!parsed.RootElement.TryGetProperty("payload",out var payload)||
                        !payload.TryGetProperty("rate_limits",out var limits)||limits.ValueKind!=JsonValueKind.Object)continue;
                    if(limits.TryGetProperty("limit_id",out var id)&&id.ValueKind==JsonValueKind.String&&id.GetString()!="codex")continue;
                    var primary=ReadBalance(limits,"primary",now);
                    if(primary is int shortBalance)return new([$"Codex {shortBalance}%"],shortBalance);
                    var secondary=ReadBalance(limits,"secondary",now);
                    if(secondary is int weekBalance)return new([$"Codex 7d {weekBalance}%"],weekBalance);
                }catch(JsonException){}
            }
            return null;
        }finally{ArrayPool<byte>.Shared.Return(buffer);}
    }
    static int? ReadBalance(JsonElement limits,string key,long now){
        if(!limits.TryGetProperty(key,out var window)||window.ValueKind!=JsonValueKind.Object||
            !window.TryGetProperty("resets_at",out var reset)||!reset.TryGetInt64(out long epoch)||epoch<=now||
            !window.TryGetProperty("used_percent",out var percent)||!percent.TryGetDouble(out double used))return null;
        return (int)Math.Round(100-Math.Clamp(used,0,100));
    }
    public void Dispose(){io.Dispose();gpuCounters.Dispose();}
}

internal sealed class DiskCounters : IDisposable {
    [StructLayout(LayoutKind.Sequential)] struct Value{public uint Status;public double Number;}
    [DllImport("pdh",CharSet=CharSet.Unicode)]static extern int PdhOpenQuery(string? source,nint data,out nint query);
    [DllImport("pdh",CharSet=CharSet.Unicode)]static extern int PdhAddEnglishCounter(nint query,string path,nint data,out nint counter);
    [DllImport("pdh")]static extern int PdhCollectQueryData(nint query);
    [DllImport("pdh")]static extern int PdhGetFormattedCounterValue(nint counter,uint format,nint type,out Value value);
    [DllImport("pdh")]static extern int PdhCloseQuery(nint query);
    readonly nint query,read,write;
    public DiskCounters(string disk){
        if(PdhOpenQuery(null,0,out query)!=0)return;
        PdhAddEnglishCounter(query,$@"\LogicalDisk({disk})\Disk Read Bytes/sec",0,out read);
        PdhAddEnglishCounter(query,$@"\LogicalDisk({disk})\Disk Write Bytes/sec",0,out write);
    }
    static double? Read(nint c)=>c!=0 && PdhGetFormattedCounterValue(c,0x200,0,out var v)==0 && v.Status<=1?v.Number:null;
    public (double?,double?) Read()=>query!=0&&PdhCollectQueryData(query)==0?(Read(read),Read(write)):(null,null);
    public void Dispose(){if(query!=0)PdhCloseQuery(query);}
}

