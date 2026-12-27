using System;
using System.Drawing;
using System.Diagnostics;
using System.Linq;
using System.IO;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Threading;
using Timer=System.Windows.Forms.Timer;

partial class Dock{
 const string channel=@"Local\StarryDesktop.V7.";
 static EventWaitHandle Signal(string name){return new EventWaitHandle(false,EventResetMode.AutoReset,channel+name);}
 static void SendSignal(string name){try{using(var ev=EventWaitHandle.OpenExisting(channel+name))ev.Set();}catch{}}
 public static void PeekBar(){SendSignal("reveal");}
 public static void OpenSearch(){SendSignal("search");}
 public static void Recover(){SendSignal("recover");SendSignal("unhide");}
 static IntPtr Taskbar(){return FindWindow("Shell_TrayWnd",null);}
 // Only the guard hides Explorer's bar. Its lease needs a live desktop message pump.
 public static void Guard(string[] args){
  int pid;if(args.Length!=2||!int.TryParse(args[1],out pid))return;
  using(var parent=Process.GetProcessById(pid))
  using(var pulse=EventWaitHandle.OpenExisting(channel+"beat"+pid))
  using(var restore=Signal("unhide"))
  using(var confirm=Signal("ready"+pid)){
   if(!String.Equals(parent.MainModule.FileName,Application.ExecutablePath,StringComparison.OrdinalIgnoreCase))return;
   IntPtr held=IntPtr.Zero;long last=0;
   try{
    while(!restore.WaitOne(200)){
     if(parent.HasExited)break;
     if(pulse.WaitOne(0))last=watch.ElapsedMilliseconds+2600;
     var task=Taskbar();
     if(task==IntPtr.Zero||last<watch.ElapsedMilliseconds||(BarState.Get()&1)==0){
      if(held!=IntPtr.Zero&&held==task){ShowWindowAsync(held,4);held=IntPtr.Zero;}
      continue;
     }
     if(IsWindowVisible(task)){
      held=task;ShowWindowAsync(task,0);
     }else if(held==task)confirm.Set();
    }
   }finally{if(held!=IntPtr.Zero&&held==Taskbar())ShowWindowAsync(held,4);}
   try{RecoverCrash(parent);}catch(Exception ex){Log(ex);}
  }
 }
 Timer edgeTimer;
 EventWaitHandle beat,ack,peek,restore,findSignal;
 Process guard;
 long showUntil,leaseAt,hoverAt,cornerAt,guardOK,scanAt;
 string hoverKey="",corner="";
 bool sleeping=false,managed,hotCorners,preferNative;
 string hotStatus="";
 void RegisterCommand(int id,char primary,char secondary){
  char key=RegisterHotKey(Handle,id,0x4003,primary)?primary:RegisterHotKey(Handle,id,0x4003,secondary)?secondary:'-';
  hotStatus+=key;
 }
 static Dock host;
 static bool testing=false;
 static void Notify(string msg){
  Notice(msg,"\uE946",3);

 }
 string flag(string key){return home+"option-"+key+".txt";}
 void Option(string key,bool value){Prefs.Atomic(flag(key),value?"1":"0");}
 bool Option(string key){try{return File.ReadAllText(flag(key))=="1";}catch{return false;}}
 void Attach(){
  host=this;peek=Signal("reveal");restore=Signal("recover");findSignal=Signal("search");
  beat=Signal("beat"+self);ack=Signal("ready"+self);
  hotCorners=!File.Exists(flag("corners"))||Option("corners");autoHideAll=Option("always-hide");
  RegisterCommand(2,'B','R');
  RegisterCommand(3,'W','O');
  RegisterCommand(4,'V','N');
  RegisterCommand(6,'C','H');
  StartEvents();
  preferNative=Option("native");
  QueueWindows(true);Verge.Refresh();ReadRibbon(true);PollBluetooth();
  edgeTimer=new Timer{Interval=50};edgeTimer.Tick+=EdgeTick;edgeTimer.Start();
  showUntil=0;
  if(!preferNative)BeginGuard();
  ShowBar(0);LogStatus();
 }
 void BeginGuard(){
  if(testing||guard!=null||(BarState.Get()&1)==0)return;
  try{beat.Reset();ack.Reset();
   guard=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"guard "+self){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,WorkingDirectory=home});
   managed=guard!=null;
  }catch(Exception ex){Log(ex);}
 }
 void RestoreNative(bool persist){
  managed=false;guardOK=0;if(persist){preferNative=true;Option("native",true);}
  if(guard!=null){
   try{SendSignal("unhide");guard.WaitForExit(700);}catch{}guard.Dispose();guard=null;
   IntPtr t=Taskbar();if(t!=IntPtr.Zero&&!IsWindowVisible(t))ShowWindowAsync(t,4);
  }
 }
 void Detach(){
  StopEvents();StopWindowScans();StopLevels();
  if(edgeTimer!=null)edgeTimer.Dispose();CloseSliders();if(dockTip!=null)dockTip.Dispose();RestoreNative(false);
  foreach(var e in new[]{peek,restore,findSignal,beat,ack})if(e!=null)e.Dispose();
  for(int i=2;i<=6;i++)UnregisterHotKey(Handle,i);
  DismissFlyout();if(finder!=null&&!finder.IsDisposed)finder.Close();
  host=null;Finder.ReleaseCache();
 }
 void NativeTray(){
  trayStart=0;RestoreNative(false);leaseAt=watch.ElapsedMilliseconds+16000;HideBar();Flash("原任务栏已临时恢复，移到屏幕底边");
 }
 void ShowBar(int ms){
  if(ms>0)showUntil=watch.ElapsedMilliseconds+ms;
  if(sleeping||!IsWindowVisible(Handle)||!TopMost||IsIconic(Handle)){
   sleeping=false;ShowWindow(Handle,4);TopMost=true;
   SetWindowPos(Handle,new IntPtr(-1),0,0,0,0,0x253);UpdateBar();
  }
 }
 void HideBar(){
  if(sleeping||moving||down)return;
  HideTip();DismissFlyout();sleeping=true;zoom=-1;px=py=-1;Bounce(-1);
  TopMost=false;ShowWindow(Handle,0);
 }
 bool DesktopExposed(){IntPtr h=GetForegroundWindow();return h==GetShellWindow()||WindowText(h,true)=="WorkerW"||h==Handle;}
 void Hover(int index){
  var name=index<0||index>=apps.Length?"":apps[index];
  QueueTip(index);if(name==hoverKey)return;
  hoverKey=name;hoverAt=name==""?0:watch.ElapsedMilliseconds+290;
  if(name!=""&&awakePopup!=null&&awakePopup.Visible)DismissFlyout();
 }
 static void DesktopToggle(){
  object shell=null;try{shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));((dynamic)shell).ToggleDesktop();}
  finally{if(shell!=null)Marshal.ReleaseComObject(shell);}
 }
 void Hot(int code){
  if(code==1)FindFiles();
  if(code==2){if(leaseAt>0||preferNative){leaseAt=0;preferNative=false;Option("native",false);BeginGuard();ShowBar(2000);}else NativeTray();}
  if(code==3)Overview();
  if(code==4)Nodes();
  if(code==5)PreviewHovered();
  if(code==6)OpenHub();
 }
 void PreviewHovered(){
  var it=HoverItem();if(it==null)return;
  string[] files=group.Select(a=>a.path).Where(Finder.Local).ToArray();int at=Array.IndexOf(files,it.path);
  Action<int> move=null;move=delegate(int dir){if(at+dir>=0&&at+dir<files.Length){at+=dir;QuickLook.ShowItem(files[at],move);}};
  QuickLook.ShowItem(it.path,move);
 }
 Item HoverItem(){return kind==0&&zoom>=0&&zoom<49&&page*49+zoom<group.Count?group[page*49+zoom]:null;}
 void RunDrag(DragEventArgs e){
  if(!e.Data.GetDataPresent(DataFormats.FileDrop)){e.Effect=DragDropEffects.None;return;}
  if(kind==7){e.Effect=DragDropEffects.Link;if((e.AllowedEffect&DragDropEffects.Link)==0)e.Effect=DragDropEffects.Copy;return;}
  e.Effect=DragDropEffects.None;
  Point p=PointToClient(new Point(e.X,e.Y));int i=Hit(p.X/z,p.Y/z);
  if(i>=0&&i<apps.Length){
   var key=apps[i];if(key!=dragKey){dragKey=key;dragTime=watch.ElapsedMilliseconds+490;}
   if(watch.ElapsedMilliseconds>=dragTime){var w=Group(key).FirstOrDefault();if(w!=null)ActivateTask(w);dragTime=long.MaxValue;}
  }
 }
 long dragTime;string dragKey="";
 protected override void OnDragOver(DragEventArgs e){RunDrag(e);}
 protected override void OnDragEnter(DragEventArgs e){dragKey="";RunDrag(e);}
 protected override void OnDragDrop(DragEventArgs e){
  if(kind==7&&e.Data.GetDataPresent(DataFormats.FileDrop))SaveShelf(e.Data.GetData(DataFormats.FileDrop) as string[]);
 }
}
