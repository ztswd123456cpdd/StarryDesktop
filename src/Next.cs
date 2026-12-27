using System;
using System.Drawing;
using System.Diagnostics;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.IO;
using System.Windows.Forms;
using System.Runtime.InteropServices;

partial class Dock {
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int RegisterWindowMessage(string name);
 [DllImport("user32.dll")] static extern bool RegisterShellHookWindow(IntPtr h);
 [DllImport("user32.dll")] static extern bool DeregisterShellHookWindow(IntPtr h);
 [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h,int flags);
 [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
 int shellMessage,taskbarReady;
 bool shellActive,taskDirty,refreshIndicators;
 long shellDue,guardRetry;
 bool Game{get{return arrangement==ScreenMode.FullScreen&&opt.fullscreen;}}
 void StartEvents(){
  shellMessage=RegisterWindowMessage("SHELLHOOK");taskbarReady=RegisterWindowMessage("TaskbarCreated");
  shellActive=shellMessage>0&&RegisterShellHookWindow(Handle);
  StartFileChanges();
 }
 void StopEvents(){
  if(shellActive)DeregisterShellHookWindow(Handle);
  StopFileChanges();
  if(launchClock!=null)launchClock.Dispose();
 }
 void DesktopMessage(int id,int code){
  if(id!=0&&id==taskbarReady){
   shellActive=RegisterShellHookWindow(Handle);
   taskDirty=refreshIndicators=true;shellDue=0;return;
  }
  if(id==0||id!=shellMessage)return;
  switch(code&0x7fff){
   case 1:case 2:case 4:case 13:case 14:
    if(!taskDirty)shellDue=watch.ElapsedMilliseconds+32;
    taskDirty=true;break;
   case 8:refreshIndicators=true;break;
  }
 }
 // A normal exit (including update, safety and end commands) must never restart.
 public const int CrashCode=unchecked((int)0xE000FF11);
 static bool Faulted(int code){
  return code==CrashCode||code==unchecked((int)0xE0434352)||code==unchecked((int)0xC0000005);
 }
 static void RecoverCrash(Process parent){
  if(testing||!parent.HasExited||!Faulted(parent.ExitCode)||!Environment.UserInteractive)return;
  string marker=Path.Combine(home,"last-recovery.txt");
  if(DateTime.UtcNow-File.GetLastWriteTimeUtc(marker)<TimeSpan.FromMinutes(5))return;
  Prefs.Atomic(marker,DateTime.UtcNow.ToString("o"));
  using(var launched=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"dock"){WorkingDirectory=home,UseShellExecute=false,WindowStyle=ProcessWindowStyle.Hidden})){}
 }
 long trayStart,trayLast;bool trayAppeared;
 void BeginTrayVisit(){
  trayStart=trayLast=watch.ElapsedMilliseconds+1;trayAppeared=false;
 }
 static bool InTray(string name){
  return name=="TopLevelWindowForOverflowXamlIsland"||name=="NotifyIconOverflowWindow"||name=="#32768"||name=="XamlExplorerHostIslandWindow";
 }
 static bool TrayDone(bool appeared,long elapsed){return elapsed>(appeared?260:3600);}
 void CheckTray(Point p,long now){
  if(trayStart==0||leaseAt==0)return;
  IntPtr front=GetForegroundWindow();
  var over=GetAncestor(WindowFromPoint(p),2);
  if(InTray(WindowText(front,true))||InTray(WindowText(over,true))||
     IsWindowVisible(FindWindow("TopLevelWindowForOverflowXamlIsland",null))||
     IsWindowVisible(FindWindow("NotifyIconOverflowWindow",null))){
   trayAppeared=true;trayLast=now;leaseAt=now+16000;return;
  }
  if((over!=IntPtr.Zero&&over==Taskbar())||Control.MouseButtons!=MouseButtons.None){trayLast=now;return;}
  if(TrayDone(trayAppeared,now-trayLast)){
   trayStart=0;leaseAt=0;if(!preferNative)BeginGuard();
  }
 }
 readonly Dictionary<string,long> launching=new Dictionary<string,long>();
 Timer launchClock;
 bool LaunchOnce(string key,bool repeat){
  if(repeat)return true;
  long start,now=watch.ElapsedMilliseconds;
  if(launching.TryGetValue(key,out start)&&now-start<2600)return false;
  launching[key]=now;
  if(launchClock==null){
   launchClock=new Timer{Interval=24};
   launchClock.Tick+=delegate{
    long time=watch.ElapsedMilliseconds;
    foreach(var name in launching.Keys.ToArray())
     if(time-launching[name]>2600||Group(name).Any(t=>t.Alive()))launching.Remove(name);
    if(launching.Count==0)launchClock.Stop();
    else launchClock.Interval=quiet||sleeping||launching.Values.All(t=>time-t>500)?140:24;
    if(!sleeping&&!IsDisposed)UpdateBar();
   };
  }
  launchClock.Interval=24;launchClock.Start();UpdateBar();
  return true;
 }
 float LaunchLift(string key,float x,Graphics g){
  long start;if(!launching.TryGetValue(key,out start))return 0;
  double t=(watch.ElapsedMilliseconds-start)/1000d;
  int a=quiet?200:(int)(165+75*Math.Cos(t*10));
  R(g,Color.FromArgb(a,156,210,255),x-6,60,12,3,1.5f);
  return quiet||t>.48?0:(float)(Math.Sin(Math.PI*t/.48)*8);
 }
 // The settings process polls only while its performance page is visible.
 public static string LiveUsage(ref double prevCpu,ref long last){
  double bytes=0,cpuSeconds=0;int count=0;
  foreach(var proc in Process.GetProcessesByName("Summit"))using(proc)try{
   if(!String.Equals(proc.MainModule.FileName,Application.ExecutablePath,StringComparison.OrdinalIgnoreCase))continue;
   bytes+=proc.WorkingSet64;cpuSeconds+=proc.TotalProcessorTime.TotalSeconds;count++;
  }catch{}
  long time=Stopwatch.GetTimestamp();string cpu="采样中";
  if(last>0&&time>last&&cpuSeconds>=prevCpu)
   cpu=((cpuSeconds-prevCpu)*Stopwatch.Frequency*100/(time-last)/Environment.ProcessorCount).ToString("0.00")+"%";
  last=time;prevCpu=cpuSeconds;
  var h=FindWindow(null,names[6]);IntPtr ignored;
  var timer=Stopwatch.StartNew();
  var response=h==IntPtr.Zero?"未运行":SendMessageTimeoutW(h,0,IntPtr.Zero,IntPtr.Zero,2,180,out ignored)==IntPtr.Zero?"等待中":timer.Elapsed.TotalMilliseconds.ToString("0.0")+" ms";
  return String.Format("内存  {0:0} MB    ·    CPU  {1}    ·    底栏响应  {2}    ·    {3} 个进程",bytes/1e6,cpu,response,count);
 }
}
partial class ControlDesk{
 readonly Timer health=new Timer{Interval=1700};
 long lastRead;double prevCpu;string usage="正在采样…";bool sampling;
 async void SampleUsage(){
  if(sampling||tab!=3||IsDisposed||!Visible)return;
  sampling=true;
  try{usage=await Task.Run(()=>global::Dock.LiveUsage(ref prevCpu,ref lastRead));}
  catch{usage="暂时无法读取性能数据";}
  finally{sampling=false;}
  if(!IsDisposed&&tab==3)Invalidate();
 }
}
