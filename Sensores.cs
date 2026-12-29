using System.Runtime.InteropServices;
public class DesktopMetrics {
 [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h,IntPtr z,int x,int y,int w,int l,uint flags);
 [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h,int i);
 [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr h,int i,int v);
 [StructLayout(LayoutKind.Sequential)] struct Mem {public uint Size,Load;public ulong Total,Free,Page,PageFree,Virtual,VirtualFree,Extended;}
 [DllImport("kernel32")]static extern bool GlobalMemoryStatusEx(ref Mem m);
 [DllImport("kernel32")]static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
 static long previousIdle,previousTotal;
 public static double[] SystemValues(){
  double cpu=0;
  long idle,kernel,user;
  if(GetSystemTimes(out idle,out kernel,out user)){
   long total=kernel+user;
   if(previousTotal>0&&total>previousTotal)cpu=100.0*(1.0-(double)(idle-previousIdle)/(total-previousTotal));
   previousTotal=total;previousIdle=idle;
  }
  var mem=new Mem();mem.Size=(uint)Marshal.SizeOf(mem);
  if(!GlobalMemoryStatusEx(ref mem))return new[]{cpu,0.0,0.0};
  double used=mem.Total-mem.Free;
  return new[]{cpu,100.0*used/mem.Total,used/1073741824.0};
 }
 [DllImport("kernel32",CharSet=CharSet.Unicode)]static extern IntPtr OpenFileMapping(uint a,bool b,string n);
 [DllImport("kernel32")]static extern IntPtr MapViewOfFile(IntPtr h,uint a,uint b,uint c,UIntPtr size);
 [DllImport("kernel32")]static extern bool UnmapViewOfFile(IntPtr p);
 [DllImport("kernel32")]static extern bool CloseHandle(IntPtr p);
 static byte[]? Bytes(IntPtr h,int n){var p=MapViewOfFile(h,4,0,0,(UIntPtr)n);if(p==IntPtr.Zero)return null;try{var b=new byte[n];Marshal.Copy(p,b,0,n);return b;}finally{UnmapViewOfFile(p);}}
 static string Name(byte[] b,int i){return System.Text.Encoding.UTF8.GetString(b,i,128).Split('\0')[0];}
 public static double?[] Sensors(){
 var o=new double?[6];var h=OpenFileMapping(4,false,@"Global\HWiNFO_SENS_SM2");if(h==IntPtr.Zero)return o;
 try{
 var a=Bytes(h,44);if(a==null||System.Text.Encoding.ASCII.GetString(a,0,4)!="HWiS"||Math.Abs((DateTime.UtcNow-new DateTime(1970,1,1)).TotalSeconds-BitConverter.ToInt64(a,12))>30)return o;
 int s=BitConverter.ToInt32(a,20),ss=BitConverter.ToInt32(a,24),sn=BitConverter.ToInt32(a,28),r=BitConverter.ToInt32(a,32),rs=BitConverter.ToInt32(a,36),rn=BitConverter.ToInt32(a,40);
 long end=Math.Max(s+(long)ss*sn,r+(long)rs*rn);if(s<44||r<44||ss<136||rs<292||sn<0||rn<0||end>8388608)return o;
 var b=Bytes(h,(int)end);if(b==null)return o;
 for(int i=0;i<44;i++)if(a[i]!=b[i])return o;
 var gpus=new Dictionary<int,double?[]>();
 for(int i=0;i<rn;i++){
 int p=r+i*rs,k=BitConverter.ToInt32(b,p+4);if(k<0||k>=sn)continue;
 string group=Name(b,s+k*ss+8),name=Name(b,p+12);
 double v=BitConverter.ToDouble(b,p+284);if(!(v>=0&&v<=150))continue;
 if(group.StartsWith("CPU [#0]")&&(name=="CPU Package"||name=="CPU (Tctl/Tdie)")&&!o[0].HasValue)o[0]=v;
 if(group.StartsWith("S.M.A.R.T.") && group.Contains("["+Environment.GetEnvironmentVariable("SystemDrive")+"]") && name=="Drive Temperature")o[4]=v;
 if(group.Contains("(Intel PCH)") && name=="PCH Temperature")o[5]=v;
 if(!group.StartsWith("GPU [#",StringComparison.OrdinalIgnoreCase))continue;
 int endIndex=group.IndexOf(']',6);
 if(endIndex<0||!int.TryParse(group.AsSpan(6,endIndex-6),out int gpuIndex))continue;
 int metric=name switch {
   "GPU Core Load" when v<=100=>0,
   "GPU Temperature"=>1,
   "GPU Hot Spot Temperature" or "GPU Hotspot Temperature"=>2,
   _=>-1
 };
 if(metric<0)continue;
 if(!gpus.TryGetValue(gpuIndex,out var readings))gpus.Add(gpuIndex,readings=new double?[3]);
 readings[metric]??=v;
 }
 var gpu=gpus.OrderByDescending(pair=>pair.Value.Count(value=>value.HasValue)).ThenBy(pair=>pair.Key).FirstOrDefault().Value;
 if(gpu!=null)Array.Copy(gpu,0,o,1,3);
 }finally{CloseHandle(h);}return o;
 }
}

