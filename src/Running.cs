using System;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.IO;
using System.Diagnostics;
using System.Drawing;
using System.Threading;

partial class Dock{
 delegate bool Visitor(IntPtr h,IntPtr p);
 [DllImport("user32.dll")]static extern bool EnumWindows(Visitor fn,IntPtr arg);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr h,StringBuilder s,int len);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr h,StringBuilder s,int len);
 [DllImport("user32.dll")]static extern int GetWindowLong(IntPtr h,int id);
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
 [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll")]static extern bool ShowWindowAsync(IntPtr h,int cmd);
 [DllImport("user32.dll")]static extern bool IsZoomed(IntPtr h);
 [DllImport("user32.dll")]static extern bool IsWindow(IntPtr h);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindow(string cl,string name);
 [DllImport("user32.dll")]static extern IntPtr GetClassLongPtrW(IntPtr h,int n);
 [DllImport("user32.dll")]static extern IntPtr SendMessageTimeoutW(IntPtr h,uint msg,IntPtr wp,IntPtr lp,uint flags,uint ms,out IntPtr result);
 [DllImport("user32.dll")]static extern IntPtr CopyIcon(IntPtr h);
 [DllImport("kernel32.dll")]static extern IntPtr OpenProcess(uint access,bool inherit,int proc);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern bool QueryFullProcessImageName(IntPtr handle,int flags,StringBuilder path,ref int len);
 [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr h);
 static int self=Process.GetCurrentProcess().Id;
 static string WindowText(IntPtr h,bool cls=false){
  var s=new StringBuilder(350);if(cls)GetClassName(h,s,s.Capacity);else GetWindowText(h,s,s.Capacity);return s.ToString();
 }
 static string Binary(int pid){
  var ph=OpenProcess(0x1000,false,pid);if(ph==IntPtr.Zero)return "";
  try{var s=new StringBuilder(1024);int len=s.Capacity;return QueryFullProcessImageName(ph,0,s,ref len)?s.ToString():"";}finally{CloseHandle(ph);}
 }
 class TaskWin{
  public IntPtr id; public int pid;public string title,key,exe;
  public bool Alive(){int now;return id!=IntPtr.Zero&&GetWindowThreadProcessId(id,out now)!=0&&now==pid&&IsWindowVisible(id);}
 }
 static string GroupName(string process,string cl,int pid){
  switch(process.ToLowerInvariant()){
   case "chrome":return "Chrome";case "wechat":case "weixin":return "微信";case "qq":return "QQ";
   case "codex":return "Codex";case "winword":return "Word";case "powerpnt":return "PowerPoint";case "acad":return "AutoCAD";
   case "explorer":return "资源管理器";case "msedge":return "Edge";case "notepad":return "记事本";
   case "":case "applicationframehost":return cl+" · "+pid;
   default:return process;
  }
 }
 static List<TaskWin> EnumerateTasks(){
  var found=new List<TaskWin>();var bins=new Dictionary<int,string>();var foreground=GetForegroundWindow();var shell=GetShellWindow();
  bool complete=EnumWindows(delegate(IntPtr h,IntPtr ignore){
   try{
    if(!IsWindowVisible(h)||h==shell)return true;
    int ex=GetWindowLong(h,-20),pid;
    if((ex&0x40000)==0&&((ex&0x8000080)!=0||GetWindow(h,4)!=IntPtr.Zero))return true;
    GetWindowThreadProcessId(h,out pid);if(pid==self||pid<1)return true;
    int cloak;if(DwmGetWindowAttribute(h,14,out cloak,4)==0&&cloak!=0)return true;
    string cl=WindowText(h,true);
    if(cl=="Progman"||cl=="WorkerW"||cl=="Shell_TrayWnd"||cl=="Shell_SecondaryTrayWnd"||cl=="Windows.UI.Core.CoreWindow"||cl=="XamlExplorerHostIslandWindow")return true;
    string name=WindowText(h).Trim();if(name.Length==0)return true;
    string exe;if(!bins.TryGetValue(pid,out exe))bins[pid]=exe=Binary(pid);
    string proc=Path.GetFileNameWithoutExtension(exe);
    if(proc=="StartMenuExperienceHost"||proc=="SearchHost"||proc=="ShellExperienceHost"||proc=="TextInputHost"||proc=="LockApp")return true;
    found.Add(new TaskWin{id=h,pid=pid,title=name,key=GroupName(proc,cl,pid),exe=exe});
   }catch{}return true;
  },IntPtr.Zero);
  return complete?found.OrderByDescending(t=>t.id==foreground).ToList():null;
 }
 List<TaskWin> running=new List<TaskWin>();
 // Replace whole snapshots. A menu or a thumbnail view can still hold the preceding one.
 readonly Dictionary<string,List<TaskWin>> taskGroups=new Dictionary<string,List<TaskWin>>();
 static readonly List<TaskWin> noTasks=new List<TaskWin>();
 readonly List<string> order=new List<string>();
 readonly Dictionary<string,Bitmap> liveIcons=new Dictionary<string,Bitmap>();
 readonly Dictionary<string,string> iconSources=new Dictionary<string,string>();
 static string[] defaults=(string[])apps.Clone();

 IntPtr previousActive;
 int maxIcons=12;
 static string PinPath{get{return home+"task-pins.txt";}}
 static List<string> Pins(){
  try{return File.ReadAllLines(PinPath).Where(a=>a.Length>0&&a!="桌面"&&a!="工作台"&&!defaults.Skip(9).Contains(a)).Distinct().Take(30).ToList();}
  catch{return defaults.Skip(2).Take(7).ToList();}
 }
 List<string> pinned=Pins();
 List<TaskWin> Group(string name){
  if(name=="更多窗口")return running;
  List<TaskWin> result;return taskGroups.TryGetValue(name,out result)?result:noTasks;
 }
 static Bitmap Contrast(Bitmap ico){
  Bitmap improved=null;
  try{
  int ink=0,lightPixels=0;
  int skip=Math.Max(1,ico.Width/45);
  for(int x=0;x<ico.Width;x+=skip)for(int y=0;y<ico.Height;y+=skip){
   Color c=ico.GetPixel(x,y);if(c.A<110)continue;ink++;
   if(c.R+c.G+c.B>335)lightPixels++;
  }
  if(ink==0||lightPixels*5>ink)return ico;
  improved=new Bitmap(64,64);
  using(var g=Graphics.FromImage(improved)){
   Setup(g,1);R(g,Color.FromArgb(235,244,254),0,0,64,64,15);
   g.DrawImage(ico,6,6,52,52);
  }ico.Dispose();return improved;
  }catch{ico.Dispose();if(improved!=null)improved.Dispose();throw;}
 }
 static Bitmap AppIcon(TaskWin t){
  IntPtr raw=IntPtr.Zero;
  try{
   if(!t.Alive())return null;
   if(SendMessageTimeoutW(t.id,0x7f,(IntPtr)1,IntPtr.Zero,2,45,out raw)==IntPtr.Zero||raw==IntPtr.Zero)raw=GetClassLongPtrW(t.id,-14);
   if(raw!=IntPtr.Zero){var copy=CopyIcon(raw);if(copy!=IntPtr.Zero)try{using(var ico=Icon.FromHandle(copy))return Contrast(ico.ToBitmap());}finally{DestroyIcon(copy);}}
   if(t.exe!=""&&!t.exe.StartsWith(@"\\"))using(var ico=Icon.ExtractAssociatedIcon(t.exe))if(ico!=null)return Contrast(ico.ToBitmap());
  }catch{}return null;
 }
 static string[] Arrange(List<string> pins,List<string> extra,int maximum){
  var keys=pins.Concat(extra).Distinct().ToList();
  if(keys.Count>maximum-5){keys=keys.Take(maximum-6).ToList();keys.Add("更多窗口");}
  return defaults.Take(2).Concat(keys).Concat(defaults.Skip(9)).ToArray();
 }
 volatile bool scansStopped,scanningWindows,loadingTaskIcons;
 bool scanAgain,forceNextScan,lifetimeBound;
 bool requestOverview;
 Dictionary<TaskWin,Bitmap> readyIcons;
 void BindScanLifetime(){
  if(lifetimeBound)return;
  lifetimeBound=true;Disposed+=delegate{StopWindowScans();};
 }
 void StopWindowScans(){
  if(scansStopped)return;
  scansStopped=true;DiscardReadyIcons();
  foreach(var pic in liveIcons.Values)if(pic!=null)pic.Dispose();
  liveIcons.Clear();iconSources.Clear();
 }
 // Only the UI thread requests scans. Keep one trailing request during a burst of shell events.
 void QueueWindows(bool force=false){
  if(scansStopped||!IsHandleCreated||Disposing||IsDisposed)return;
  BindScanLifetime();forceNextScan|=force;
  if(scanningWindows){scanAgain=true;return;}
  scanningWindows=true;scanAgain=false;
  bool refresh=forceNextScan;forceNextScan=false;
  if(!ThreadPool.QueueUserWorkItem(delegate{
   List<TaskWin> snapshot=null;
   try{snapshot=EnumerateTasks();}catch(Exception ex){Log(ex);}
   if(scansStopped)return;
   try{BeginInvoke((MethodInvoker)delegate{
    try{
     if(!scansStopped&&snapshot!=null){
      ApplyWindows(snapshot,refresh,false);
      if(refresh&&host==this)LogStatus();
      if(requestOverview&&!scanAgain){
       requestOverview=false;
       if(running.Count==0)Flash("没有打开的窗口");
       else ShowWindows(running,-1,false);
      }
     }
    }catch(Exception ex){Log(ex);}
    finally{scanningWindows=false;if(scanAgain)QueueWindows();else requestOverview=false;}
   });}catch(InvalidOperationException){scanningWindows=false;}
  })){scanningWindows=false;forceNextScan|=refresh;}
 }
 // Standalone tests have no message loop and need a complete synchronous snapshot.
 void ScanWindows(bool force=false){
  BindScanLifetime();var all=EnumerateTasks();
  if(!scansStopped&&all!=null)ApplyWindows(all,force,true);
 }
 void ApplyWindows(List<TaskWin> all,bool force,bool synchronous){
  var active=GetForegroundWindow();
  bool changed=force||active!=previousActive||all.Count!=running.Count;
  taskGroups.Clear();
  for(int i=0;i<all.Count;i++){
   var t=all[i];List<TaskWin> groupList;
   if(!changed&&(t.id!=running[i].id||t.pid!=running[i].pid||t.key!=running[i].key))changed=true;
   if(!taskGroups.TryGetValue(t.key,out groupList))taskGroups[t.key]=groupList=new List<TaskWin>();
   groupList.Add(t);
  }
  running=all;previousActive=active;
  if(changed&&host==this)Finder.UpdateWindows();
  var bounds=Screen.PrimaryScreen.Bounds;
  float baseScale=Math.Min(bounds.Width/1620f,bounds.Height/1066.6667f)*place.scale/100f;
  maxIcons=Math.Max(12,Math.Min(36,(int)(bounds.Width*.95/baseScale-32-lead-trail)/43));
  order.RemoveAll(a=>pinned.Contains(a)||!taskGroups.ContainsKey(a));
  foreach(var t in all)if(!pinned.Contains(t.key)&&!order.Contains(t.key))order.Add(t.key);
  var next=Arrange(pinned,order,maxIcons);
  foreach(var key in liveIcons.Keys.ToArray()){
   List<TaskWin> open;
   if(taskGroups.TryGetValue(key,out open)&&open.Any(t=>t.exe==iconSources[key]))continue;
   if(liveIcons[key]!=null)liveIcons[key].Dispose();
   liveIcons.Remove(key);iconSources.Remove(key);changed=true;
  }
  LoadTaskIcons(synchronous);
  if(!apps.SequenceEqual(next)){
   if(holdingIcon!=null||moving||down||Held()||SlidersOpen||
      (Control.MouseButtons!=MouseButtons.None&&Bounds.Contains(Cursor.Position))){scanAt=0;return;}
   apps=next;HideTip();zoom=-1;hoverAt=0;hoverKey="";LayoutDock();changed=true;
  }
  if(changed&&!sleeping)UpdateBar();
 }
 // WM_GETICON may time out per process. Publish the window list first, then fill only
 // uncached groups in small batches independently of foreground and launch events.
 void LoadTaskIcons(bool synchronous){
  if(loadingTaskIcons||scansStopped)return;
  var missing=taskGroups.Values.Select(g=>g[0]).Where(t=>!defaults.Contains(t.key)&&!liveIcons.ContainsKey(t.key));
  if(synchronous){
   foreach(var t in missing){liveIcons[t.key]=AppIcon(t);iconSources[t.key]=t.exe;}
   return;
  }
  var requests=missing.Take(6).ToArray();if(requests.Length==0)return;
  loadingTaskIcons=true;
  if(!ThreadPool.QueueUserWorkItem(delegate{
   var batch=new Dictionary<TaskWin,Bitmap>();
   foreach(var task in requests){if(scansStopped)break;batch[task]=AppIcon(task);}
   // Detach can race a posted callback. Exactly one side takes ownership of this batch.
   Interlocked.Exchange(ref readyIcons,batch);
   if(!scansStopped)try{BeginInvoke((MethodInvoker)AcceptTaskIcons);return;}catch(InvalidOperationException){}
   DiscardReadyIcons();loadingTaskIcons=false;
  }))loadingTaskIcons=false;
 }
 void DiscardReadyIcons(){
  var batch=Interlocked.Exchange(ref readyIcons,null);
  if(batch!=null)foreach(var pic in batch.Values)if(pic!=null)pic.Dispose();
 }
 void AcceptTaskIcons(){
  var batch=Interlocked.Exchange(ref readyIcons,null);loadingTaskIcons=false;
  if(batch==null)return;
  bool repaint=false;
  foreach(var pair in batch){
   var task=pair.Key;
   if(!scansStopped&&!liveIcons.ContainsKey(task.key)&&Group(task.key).Any(t=>t.exe==task.exe)){
    liveIcons[task.key]=pair.Value;iconSources[task.key]=task.exe;
    if(pair.Value!=null&&apps.Contains(task.key))repaint=true;
   }else if(pair.Value!=null)pair.Value.Dispose();
  }
  if(scansStopped)return;
  LoadTaskIcons(false);
  if(repaint&&!sleeping)UpdateBar();
 }
 void OpenApp(string key,bool newInstance){
  if(!LaunchOnce(key,newInstance))return;
  Item it=catalog.FirstOrDefault(o=>o.label==key);
  if(key=="资源管理器"){PaintKit.Launch("explorer.exe");return;}
  var current=Group(key).FirstOrDefault(t=>t.Alive());
  string exe=current==null?"":current.exe;
  if(newInstance&&key=="Chrome"&&exe!=""){PaintKit.Launch(exe,"--new-window");return;}
  if(it!=null){PaintKit.Launch(it.path);return;}
  if(exe!=""){PaintKit.Launch(exe);return;}
  if(custom.ContainsKey(key)){PaintKit.Launch(custom[key]);return;}
  launching.Remove(key);Notify("未找到应用入口，可右键取消固定");
 }
 static void ActivateTask(TaskWin a,bool allowMin=false){
  if(host!=null)host.scanAt=0;
  if(!a.Alive())return;
  bool minimized=IsIconic(a.id);
  if(allowMin&&!minimized&&GetForegroundWindow()==a.id){ShowWindowAsync(a.id,6);return;}
  if(minimized)ShowWindowAsync(a.id,9);
  SetForegroundWindow(a.id);
 }
 static string Launchers{get{return home+"pinned-paths.json";}}
 static Dictionary<string,string> LoadPaths(){
  try{return new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string,string>>(File.ReadAllText(Launchers))??new Dictionary<string,string>();}catch{return new Dictionary<string,string>();}
 }
 Dictionary<string,string> custom=LoadPaths();
 void PinApp(string key){
  if(pinned.Contains(key))pinned.Remove(key);
  else{
   if(pinned.Count>=Math.Max(maxIcons-6,7)){Notify("底栏空间不足，请先取消一个固定项");return;}
   if(!catalog.Any(x=>x.label==key)&&key!="资源管理器"){
    var t=Group(key).FirstOrDefault(x=>x.Alive());
    if(t==null||!File.Exists(t.exe)){Notify("该应用没有可固定的入口");return;}
    custom[key]=t.exe;Prefs.Atomic(Launchers,new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(custom));
   }
   pinned.Add(key);
  }
  SavePins();
 }
 void SavePins(){Prefs.Atomic(PinPath,String.Join(Environment.NewLine,pinned));QueueWindows(true);}
 void BarClick(int i,MouseButtons button){
  HideTip();
  if(i>=StartKey&&i<=DeskKey){SystemClick(i,button);return;}
  if(i<0||i>=apps.Length){ControlsMenu(false);return;}
  var key=apps[i];var wins=Group(key).Where(t=>t.Alive()).ToList();
  DismissFlyout();
  if(button==MouseButtons.Right){BarMenu(key,wins);return;}
  if(key=="下载"&&button==MouseButtons.Left){OpenStack(false);return;}
  if(key=="工作台"){if(button==MouseButtons.Middle)Overview();else FindFiles();return;}
  if(key=="设置"){if(button==MouseButtons.Middle)ToggleProxy();else Settings("");return;}
  if(key=="更多窗口"){Overview();return;}
  if(button==MouseButtons.Middle||wins.Count==0){OpenApp(key,button==MouseButtons.Middle);return;}
  if(wins.Count==1)ActivateTask(wins[0],true);else ShowWindows(wins,i,false);
 }
 int rollIndex;string rollKey="";long rollAt;
 void Cycle(int index,int delta){
  if(index<0||index>=apps.Length)return;
  string key=apps[index];var li=Group(key).Where(t=>t.Alive()).OrderBy(t=>t.id.ToInt64()).ToList();if(li.Count==0)return;
  var active=GetForegroundWindow();int p=li.FindIndex(t=>t.id==active);
  if(rollKey!=key||watch.ElapsedMilliseconds-rollAt>2400)rollIndex=Math.Max(0,p);
  rollKey=key;rollAt=watch.ElapsedMilliseconds;rollIndex=(rollIndex+(delta<0?1:-1)+li.Count)%li.Count;
  DismissFlyout();ActivateTask(li[rollIndex]);
 }
 string holdingIcon;
 void StartBarDrag(MouseEventArgs e){
  var j=Hit(e.X/z,e.Y/z);if(j>=0&&j<apps.Length&&pinned.Contains(apps[j]))holdingIcon=apps[j];
 }
 bool reorder;
 bool Reorder(Point p){
  if(holdingIcon==null)return false;
  int j=Hit((p.X-Left)/z,Math.Max(33,(p.Y-Top)/z));
  if(j>=0&&j<apps.Length&&pinned.Contains(apps[j])&&holdingIcon!=apps[j]){
   int dest=pinned.IndexOf(apps[j]);pinned.Remove(holdingIcon);pinned.Insert(dest,holdingIcon);
   apps=Arrange(pinned,order,maxIcons);UpdateBar();
  }
  reorder=true;return true;
 }
}
