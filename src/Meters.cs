using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Net.NetworkInformation;
using System.Globalization;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Threading;
using Windows.Media.Control;
using Windows.Foundation;
partial class Dock{
 [DllImport("kernel32.dll")]static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
 [StructLayout(LayoutKind.Sequential)]struct Memory{public uint size,load;public ulong total,free,a,b,c,d,e;}
 [DllImport("kernel32.dll")]static extern bool GlobalMemoryStatusEx(ref Memory data);
 [DllImport("pdh.dll",CharSet=CharSet.Unicode)]static extern uint PdhOpenQueryW(string src,IntPtr id,out IntPtr q);
 [DllImport("pdh.dll",CharSet=CharSet.Unicode)]static extern uint PdhAddEnglishCounterW(IntPtr q,string path,IntPtr id,out IntPtr c);
 [DllImport("pdh.dll")]static extern uint PdhCollectQueryData(IntPtr q);
 [DllImport("pdh.dll",CharSet=CharSet.Unicode)]static extern uint PdhGetFormattedCounterArrayW(IntPtr c,uint fmt,ref uint size,ref uint count,IntPtr data);
 [StructLayout(LayoutKind.Sequential)]struct Counter{public IntPtr name;public int status;public double value;}
 static IntPtr gpuQ,gpuC;static bool noGpu=false;
 static double GPU(){
  if(noGpu)return -1;
  if(gpuQ==IntPtr.Zero){if(PdhOpenQueryW(null,IntPtr.Zero,out gpuQ)!=0||PdhAddEnglishCounterW(gpuQ,@"\GPU Engine(*)\Utilization Percentage",IntPtr.Zero,out gpuC)!=0){noGpu=true;return -1;}}
  if(PdhCollectQueryData(gpuQ)!=0)return -1;
  uint bytes=0,n=0;PdhGetFormattedCounterArrayW(gpuC,512,ref bytes,ref n,IntPtr.Zero);
  if(bytes==0||bytes>8388608)return -1;
  var ptr=Marshal.AllocHGlobal((int)bytes);
  try{
   if(PdhGetFormattedCounterArrayW(gpuC,512,ref bytes,ref n,ptr)!=0)return -1;
   var sums=new Dictionary<string,double>();int size=Marshal.SizeOf(typeof(Counter));
   for(int j=0;j<n;j++){
    var c=(Counter)Marshal.PtrToStructure(IntPtr.Add(ptr,j*size),typeof(Counter));if(c.status>1||double.IsNaN(c.value))continue;
    var label=Marshal.PtrToStringUni(c.name);int k=label.IndexOf("luid_");if(k<0)continue;
    string key=label.Substring(k);double prev;sums.TryGetValue(key,out prev);sums[key]=prev+c.value;
   }return sums.Count==0?-1:Math.Min(100,sums.Values.Max());
  }finally{Marshal.FreeHGlobal(ptr);}
 }
 static long idle0,total0,tx0,rx0;static double cpu=-1,gpu=-1,tx,rx;static DateTime netTime;static Memory mem;
 static void ReadStats(){var apply=CollectStats();apply();}
 bool statsPending;
 void QueueStats(){
  if(statsPending||IsDisposed||!IsHandleCreated)return;
  statsPending=true;
  ThreadPool.QueueUserWorkItem(delegate{
   Action publish=null;
   try{publish=CollectStats();}catch(Exception ex){Log(ex);}
   try{BeginInvoke((Action)delegate{
    statsPending=false;
    if(IsDisposed||Disposing||publish==null)return;
    publish();RefreshOne(1);
   });}catch(InvalidOperationException){}
  });
 }
 // The worker owns all counter baselines. Publish one complete sample on the UI thread.
 static Action CollectStats(){
  double processor=-1,graphics=-1,up=0,downRate=0;
  var ram=new Memory();
  long idle,k,u;if(GetSystemTimes(out idle,out k,out u)){long total=k+u;if(total0>0&&total>total0)processor=Math.Min(100,Math.Max(0,(1-(idle-idle0)/(double)(total-total0))*100));total0=total;idle0=idle;}
  ram.size=(uint)Marshal.SizeOf(typeof(Memory));GlobalMemoryStatusEx(ref ram);
  try{graphics=GPU();}catch{noGpu=true;}
  try{
   long a=0,b=0;foreach(var ni in NetworkInterface.GetAllNetworkInterfaces()){
    if(ni.OperationalStatus!=OperationalStatus.Up||ni.NetworkInterfaceType==NetworkInterfaceType.Loopback||ni.NetworkInterfaceType==NetworkInterfaceType.Tunnel)continue;
    var s=ni.GetIPv4Statistics();a+=s.BytesSent;b+=s.BytesReceived;
   }
   DateTime t=DateTime.UtcNow;double sec=(t-netTime).TotalSeconds;
   if(sec>0&&sec<300){up=Math.Max(0,(a-tx0)/sec);downRate=Math.Max(0,(b-rx0)/sec);}
   tx0=a;rx0=b;netTime=t;
  }catch{}
  return delegate{if(processor>=0)cpu=processor;gpu=graphics;mem=ram;tx=up;rx=downRate;};
 }
 string Speed(double s){return s>1048576?(s/1048576).ToString("0.0")+" MB/s":(s/1024).ToString("0.0")+" KB/s";}
 void Meter(Graphics g,string title,double value,float x,float y,Color c){
  T(g,title,x,y,88,21,12.5f,light);S(g,value<0?" —":value.ToString("0")+"%",x+95,y-2,64,23,15.3f,white,true,true);
  R(g,A(46),x+1,y+29,149,4,2);if(value>0)R(g,c,x+1,y+29,(float)value*1.49f,4,2);
 }
 void Stats(Graphics g){
  I(g,"\uE9D9",28,26,15,sky);T(g,"性能",44,9,144,31,15,white,true);
  S(g,"LIVE",288,13,52,25,11,light,true,true);Dot(g,346,26,3,mint);
  Meter(g,"CPU",cpu,21,53,sky);Meter(g,"GPU",gpu,202,53,Color.FromArgb(253,188,144));Meter(g,"内存",mem.load,21,113,mint);
  S(g,String.Format("{0:0.0} / {1:0.0} GB",(mem.total-mem.free)/1073741824d,mem.total/1073741824d),21,149,174,23,11,dim);
  T(g,"网络",202,106,42,25,12,light);
  T(g,Verge.Indicator,244,106,115,25,11,Verge.State=="开"?mint:sky);
  if(!String.IsNullOrEmpty(Verge.Current))T(g,Verge.Brief,202,170,161,19,10.5f,light);
  I(g,"\uE70E",211,143,11,mint);S(g,Speed(tx),224,132,141,20,12,white,false,true);
  I(g,"\uE70D",211,163,11,sky);S(g,Speed(rx),224,152,141,20,12,white,false,true);
 }
 static bool focusing=false,done=false,paused=false;static DateTime finish;static TimeSpan remain;
 void FocusClick(bool reset){
  if(reset){focusing=false;paused=false;done=false;}
  else if(focusing){remain=finish-DateTime.Now;paused=true;focusing=false;}
  else{finish=DateTime.Now+(paused?remain:TimeSpan.FromMinutes(25));focusing=true;paused=done=false;}
  UpdateBar();
 }
 void Island(Graphics g){
  var state=SystemInformation.PowerStatus;
  var value=(focusing||paused)?(paused?remain:finish-DateTime.Now).ToString(@"mm\:ss"):done?"休息":state.BatteryLifePercent<=1?(state.BatteryLifePercent*100).ToString("0")+"%":"专注";
  if(paused||focusing||done)Dot(g,20,19.4f,4,paused?Color.Orange:focusing?mint:sky);else I(g,"\uE83F",24,19,16,sky);
  T(g,value,29,5,66,28,12.5f,white,true,true);
  I(g,paused?"\uE768":focusing?"\uE769":"\uE916",116,19,15,light);
 }
 void Clock(Graphics g){
  var d=DateTime.Now;
  string day=d.ToString("dddd",en);
  T(g,day,0,-5,w,160,day.Length>8?89:109,Color.FromArgb(96,190,213,242),false,true,"Freestyle Script");
  T(g,d.ToString("HH:mm"),0,60,w,77,54,white,false,true,"Segoe UI Light");
  S(g,d.ToString("dd   MMMM    ·    yyyy",en).ToUpperInvariant(),0,136,w,26,13.5f,light,false,true);
 }
 static volatile bool playing=false;static int busy;static string track="",artist="";static long pos,dur;
 static GlobalSystemMediaTransportControlsSessionManager manager;
 static T Result<T>(IAsyncOperation<T> op){for(int n=0;n<80&&(int)op.Status==0;n++)Thread.Sleep(25);if((int)op.Status!=1)throw new TimeoutException();return op.GetResults();}
 static void PollMedia(){
  if(Interlocked.CompareExchange(ref busy,1,0)!=0)return;
  ThreadPool.QueueUserWorkItem(delegate{
   try{
    if(manager==null)manager=Result(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
    var s=manager.GetCurrentSession();
    if(s==null){track=artist="";pos=dur=0;playing=false;return;}
    var info=s.GetPlaybackInfo();playing=info!=null&&info.PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
    var t=s.GetTimelineProperties();dur=t.EndTime.Ticks;pos=t.Position.Ticks;
    if(playing&&dur>0)pos+=Math.Max(0,(DateTimeOffset.Now-t.LastUpdatedTime).Ticks);
    var prop=Result(s.TryGetMediaPropertiesAsync());track=prop.Title??"";artist=prop.Artist??"";
   }catch{playing=false;track=artist="";pos=dur=0;}
   finally{Interlocked.Exchange(ref busy,0);}
  });
 }
 static void Command(int code){
  ThreadPool.QueueUserWorkItem(delegate{
   try{var s=manager==null?null:manager.GetCurrentSession();if(s!=null){Result(code==1?s.TrySkipPreviousAsync():code==3?s.TrySkipNextAsync():s.TryTogglePlayPauseAsync());Thread.Sleep(150);PollMedia();}else PaintKit.Launch(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic));}catch{}
  });
 }
 static void Seek(float f){if(dur<=0)return;ThreadPool.QueueUserWorkItem(delegate{try{var s=manager.GetCurrentSession();if(s!=null)Result(s.TryChangePlaybackPositionAsync((long)(dur*Math.Max(0,Math.Min(1,f)))));PollMedia();}catch{}});}
 static string Stamp(long ticks){if(ticks<0)return "–:––";var t=TimeSpan.FromTicks(ticks);return ((int)t.TotalMinutes).ToString()+":"+t.Seconds.ToString("00");}
 void Player(Graphics g){
  bool active=track.Length>0;var color=active?white:light;
  R(g,A(30),22,20,54,54,14);I(g,"\uE8D6",49,47,24,sky);
  T(g,active?track:"暂无播放",88,19,240,28,15.8f,white,true);
  T(g,active?artist:"打开本地音乐",89,46,230,21,11.8f,dim);
  for(int i=0;i<5;i++){float height=playing?6+(float)(6+5*Math.Cos(i*2+DateTime.Now.Second)):new int[]{5,11,17,8,5}[i];R(g,playing?mint:dim,325+i*5,46-height/2,2,height,1);}
  R(g,A(52),44,101,290,3,1.5f);
  if(dur>0){float x=290*Math.Min(1,Math.Max(0,pos/(float)dur));R(g,sky,44,101,x,3,1.5f);Dot(g,44+x,102,3,white);}
  S(g,dur>0?Stamp(pos):"–:––",3,89,40,24,10,dim,false,true);S(g,dur>0?Stamp(dur):"–:––",335,89,39,24,10,dim,false,true);
  for(int i=1;i<=3;i++){
   float x=189+(i-2)*68;if(zoom==i||i==2)Dot(g,x,150,22,A(zoom==i?52:25));
   I(g,i==1?"\uE892":i==3?"\uE893":playing?"\uE769":"\uE768",x,150,i==2?22:18,color);
  }
 }
}
