using System.Runtime.InteropServices;

internal sealed class GpuCounters : IDisposable {
    [StructLayout(LayoutKind.Sequential)]
    struct Item {
        public nint Name;
        public uint Status;
        public double Value;
    }

    [DllImport("pdh", CharSet=CharSet.Unicode)]
    static extern int PdhOpenQuery(string? source, nint data, out nint query);
    [DllImport("pdh", CharSet=CharSet.Unicode)]
    static extern int PdhAddEnglishCounter(nint query, string path, nint data, out nint counter);
    [DllImport("pdh")]
    static extern int PdhCollectQueryData(nint query);
    [DllImport("pdh")]
    static extern int PdhGetFormattedCounterArrayW(nint counter, uint format, ref uint bytes, out uint count, nint buffer);
    [DllImport("pdh")]
    static extern int PdhCloseQuery(nint query);

    nint query, counter;
    long retryAt;

    public double? Read(){
        if(query==0){
            if(Environment.TickCount64<retryAt)return null;
            retryAt=Environment.TickCount64+30000;
            if(PdhOpenQuery(null,0,out query)!=0)return null;
            if(PdhAddEnglishCounter(query,@"\GPU Engine(*)\Utilization Percentage",0,out counter)!=0){
                Dispose();
                return null;
            }
            PdhCollectQueryData(query);
            // A espera de 30 s vale só para falha ao abrir: depois de um Dispose, reabre na hora.
            retryAt=0;
            return null;
        }
        if(PdhCollectQueryData(query)!=0)return null;
        uint bytes=0;
        const uint doubleValue=0x200;
        PdhGetFormattedCounterArrayW(counter,doubleValue,ref bytes,out _,0);
        if(bytes==0 || bytes>4*1024*1024)return null;
        var buffer=Marshal.AllocHGlobal((int)bytes);
        try{
            if(PdhGetFormattedCounterArrayW(counter,doubleValue,ref bytes,out uint count,buffer)!=0)return null;
            var engines=new Dictionary<string,double>(StringComparer.OrdinalIgnoreCase);
            int size=Marshal.SizeOf<Item>();
            for(int i=0;i<count;i++){
                var item=Marshal.PtrToStructure<Item>(buffer+i*size);
                if(item.Status>1 || !double.IsFinite(item.Value) || item.Value<0)continue;
                var name=Marshal.PtrToStringUni(item.Name);
                int adapter=name?.IndexOf("_luid_",StringComparison.OrdinalIgnoreCase)??-1;
                if(adapter<0)continue;
                string engine=name![adapter..];
                engines[engine]=engines.GetValueOrDefault(engine)+item.Value;
            }
            return engines.Count==0?null:Math.Clamp(engines.Values.Max(),0,100);
        }finally{Marshal.FreeHGlobal(buffer);}
    }

    public void Dispose(){
        if(query!=0)PdhCloseQuery(query);
        query=counter=0;
    }
}
