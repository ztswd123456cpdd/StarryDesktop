using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Runtime.InteropServices;

partial class Dock{
 enum ScreenMode{Normal,Maximized,FullScreen}
 ScreenMode arrangement=ScreenMode.Normal;
 [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")]static extern int WindowFrame(IntPtr h,int id,out RECT rect,int length);
 static bool Covers(RECT f,Rectangle r,int gap){
  return f.L<=r.Left+gap&&f.T<=r.Top+gap&&f.R>=r.Right-gap&&f.B>=r.Bottom-gap;
 }
 static ScreenMode Classify(RECT frame,Rectangle screen,Rectangle work,bool maximized,bool borderless){
  if(borderless&&Covers(frame,screen,0))return ScreenMode.FullScreen;
  if(maximized||Covers(frame,work,2))return ScreenMode.Maximized;
  return ScreenMode.Normal;
 }
 ScreenMode ForegroundMode(){
  IntPtr h=GetForegroundWindow();if(h==IntPtr.Zero)return arrangement;
  if(h==GetShellWindow())return ScreenMode.Normal;
  int pid;GetWindowThreadProcessId(h,out pid);
  if(pid==self)return arrangement;
  var cls=WindowText(h,true);
  if(cls=="Progman"||cls=="WorkerW")return ScreenMode.Normal;
  if(cls=="Shell_TrayWnd"||cls=="Shell_SecondaryTrayWnd"||cls=="#32768"||cls=="Windows.UI.Core.CoreWindow"||cls=="XamlExplorerHostIslandWindow"||!OnScreen(h))return arrangement;
  var screen=Screen.PrimaryScreen;
  if(!Screen.FromHandle(h).Primary)return ScreenMode.Normal;
  RECT frame;
  if(WindowFrame(h,9,out frame,16)!=0&&!GetWindowRect(h,out frame))return arrangement;
  int style=GetWindowLong(h,-16);
  return Classify(frame,screen.Bounds,screen.WorkingArea,IsZoomed(h),(style&0xc00000)==0);
 }
 bool AlwaysVisible(ScreenMode state){return !preferNative&&!autoHideAll&&state==ScreenMode.Normal;}
 bool autoHideAll;
 long requestedUntil;
 IntPtr lastFront;
 bool NeedsBar(bool interaction,bool bottom,long now){
  if(leaseAt>now)return false;
  if(requestedUntil>now)return true;
  if(preferNative)return false;
  if(arrangement==ScreenMode.FullScreen)return false;
  if(AlwaysVisible(arrangement)||interaction)return true;
  return bottom||showUntil>now;
 }
 void EdgeTick(object sender,EventArgs e){
  try{
   long now=watch.ElapsedMilliseconds;
   if(restore.WaitOne(0)){requestedUntil=0;leaseAt=0;RestoreNative(true);HideBar();return;}
   if(dirtyNames&&!Game)ApplyFileChanges();
   if(findSignal.WaitOne(0))FindFiles();
   Point p=Cursor.Position;var b=Screen.PrimaryScreen.Bounds;
   if(trayStart!=0)CheckTray(p,now);
   if(leaseAt>0&&now>leaseAt){
    if(p.Y>b.Bottom-75&&p.X>=b.Left&&p.X<b.Right)leaseAt=now+1000;
    else{leaseAt=trayStart=0;if(!preferNative)BeginGuard();}
   }
   if(guard!=null&&guard.HasExited){
    guard.Dispose();guard=null;managed=false;guardOK=0;
    if(!IsWindowVisible(Taskbar()))ShowWindowAsync(Taskbar(),4);
    if(!preferNative&&now>guardRetry&&!Option("native")){
     guardRetry=now+60000;BeginGuard();
    }
    if(guard==null)preferNative=true;
   }
   if(managed&&leaseAt==0){beat.Set();if(ack.WaitOne(0))guardOK=now+1450;}
   bool manual=peek.WaitOne(0);if(manual)requestedUntil=now+4500;
   var previous=arrangement;arrangement=ForegroundMode();
   int nextTick=arrangement==ScreenMode.FullScreen?165:arrangement==ScreenMode.Maximized?34:50;
   if(edgeTimer.Interval!=nextTick)edgeTimer.Interval=nextTick;
   bool cinema=arrangement==ScreenMode.FullScreen;
   if(previous!=arrangement){
    if(cinema){DismissFlyout();CloseSliders();HideTip();requestedUntil=0;}
    showUntil=arrangement==ScreenMode.Maximized?now+180:0;
   }
   bool bottom=b.Contains(p)&&p.Y>=b.Bottom-3;
   bool cornerRight=hotCorners&&bottom&&p.X>=b.Right-4;
   string current=(!cinema&&hotCorners&&!preferNative&&leaseAt==0&&b.Contains(p))?(p.X<=b.Left+3&&p.Y<=b.Top+3?"overview":cornerRight?"desktop":""):"";
   if(current!=corner){corner=current;cornerAt=now;}
   if(current!=""&&now-cornerAt>550&&Control.MouseButtons==MouseButtons.None){
    cornerAt=now+3600000;if(current=="overview")Overview();else DesktopToggle();
   }
   TickPopup(p);
   bool popup=Held()||SlidersOpen;
   bool corridor=!sleeping&&p.X>=Left-16&&p.X<=Right+16&&p.Y>=Top-5&&p.Y<b.Bottom;
   bool edge=bottom&&!cornerRight&&!cinema&&!preferNative&&(now<guardOK||!managed);
   if(edge)showUntil=now+1400;
   else if(corridor||popup||down)showUntil=Math.Max(showUntil,now+530);
   if((refreshIndicators||previous!=arrangement)&&!cinema){
    refreshIndicators=false;ReadRibbon(true);PollBluetooth();
    if(previous==ScreenMode.FullScreen){QueueStats();PollMedia();Verge.Refresh();RefreshCatalog();}
   }
   if(taskDirty&&now>=shellDue&&!cinema&&!down&&!moving&&!popup){
    taskDirty=false;scanAt=now+3500;lastFront=GetForegroundWindow();QueueWindows();
   }
   if(!NeedsBar(popup||down||moving,edge,now)){
    HideBar();return;
   }
   // Reveal the last known layout immediately. Reconcile the task list off-thread.
   bool waking=sleeping;
   if(waking||!IsWindowVisible(Handle)||!TopMost||IsIconic(Handle))ShowBar(0);
   if(waking){ReadRibbon(true);PollBluetooth();}
   var front=GetForegroundWindow();
   if((manual||waking||front!=lastFront||now>=scanAt)&&!moving&&holdingIcon==null&&!popup){
    lastFront=front;scanAt=now+(shellActive?3500:850);QueueWindows(manual);
   }
   if(manual)LogStatus();
   CheckTip();
   if(hoverAt!=0&&now>hoverAt&&!moving&&!down&&zoom>=0&&zoom<apps.Length&&apps[zoom]==hoverKey){
    hoverAt=0;var wins=Group(hoverKey);
    if(wins.Count>0)ShowWindows(wins,zoom,true);
    else if(hoverKey=="下载"||hoverKey=="桌面")ShowFiles(hoverKey);
   }
  }catch(Exception ex){Log(ex);}
 }
}
