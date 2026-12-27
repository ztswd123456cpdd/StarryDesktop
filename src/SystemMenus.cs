using System;
using System.Drawing;
using System.Linq;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

partial class Dock{
 [DllImport("user32.dll",SetLastError=true)]static extern bool LockWorkStation();
 [DllImport("user32.dll",SetLastError=true)]static extern bool PostMessage(IntPtr hwnd,uint msg,IntPtr wp,IntPtr lp);
 [DllImport("imm32.dll",CharSet=CharSet.Unicode)]static extern int ImmGetDescription(IntPtr layout,StringBuilder name,int length);
 static string KeyboardName(){
  try{
   int pid;var fg=GetForegroundWindow();IntPtr hkl=GetKeyboardLayout(GetWindowThreadProcessId(fg,out pid));var sb=new StringBuilder(128);
   if(ImmGetDescription(hkl,sb,sb.Capacity)>0)return sb.ToString();
   return CultureInfo.GetCultureInfo((int)(hkl.ToInt64()&0xffff)).NativeName;
  }catch{return "输入法";}
 }
 void LanguageMenu(){
  var m=MenuBox();Act(m,"当前键盘  ·  "+KeyboardName(),()=>OSKey(0x20));
  Act(m,"切换输入法     Win + 空格",()=>OSKey(0x20));
  Act(m,"屏幕键盘",()=>PaintKit.Launch(Path.Combine(Environment.SystemDirectory,"osk.exe")));
  Act(m,"表情与符号",()=>OSKey(0xbe));Act(m,"剪贴板历史记录",()=>OSKey(0x56));
  Sep(m);Act(m,"输入设置",()=>Settings("typing"));Act(m,"语言和区域",()=>Settings("regionlanguage"));Pop(m);
 }
 [DllImport("user32.dll")]static extern short GetAsyncKeyState(int vk);
 static void VirtualDesktop(bool prev){
  if(Control.ModifierKeys!=Keys.None||GetAsyncKeyState(0x5b)<0||GetAsyncKeyState(0x5c)<0)return;
  byte k=(byte)(prev?0x25:0x27);keybd_event(0x5b,0,0,IntPtr.Zero);keybd_event(0x11,0,0,IntPtr.Zero);
  keybd_event(k,0,1,IntPtr.Zero);keybd_event(k,0,3,IntPtr.Zero);keybd_event(0x11,0,2,IntPtr.Zero);keybd_event(0x5b,0,2,IntPtr.Zero);
 }
 static string PowerArgs(string name){
  switch(name){
   case "关机":return "/s /t 0";
   case "重新启动":return "/r /t 0";
   case "注销":return "/l";
   case "休眠":return "/h";
   default:return null;
  }
 }
 void PowerAction(string name){
  if(testing)return;
  string args=PowerArgs(name);
  if(args==null&&name!="睡眠"&&name!="锁屏")return;
  if(name=="锁屏"){if(!LockWorkStation())Flash("无法锁屏");return;}
  bool close=name=="关机"||name=="重新启动"||name=="注销";
  string note=close?"这会结束当前会话，请先保存打开的文档。":"电脑将暂停当前活动。";
  if(MessageBox.Show("确定要"+name+"吗？\r\n\r\n"+note,"星夜桌面 · 电源",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2,MessageBoxOptions.DefaultDesktopOnly)!=DialogResult.Yes)return;
  if(name=="睡眠"){if(!Application.SetSuspendState(PowerState.Suspend,false,false))Flash("当前无法进入睡眠");return;}
  var info=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"shutdown.exe"),args){UseShellExecute=false,WindowStyle=ProcessWindowStyle.Hidden,CreateNoWindow=true};
  var proc=Process.Start(info);if(proc==null){Flash("系统未接受该操作");return;}
  System.Threading.ThreadPool.QueueUserWorkItem(delegate{
   using(proc)try{if(proc.WaitForExit(4000)&&proc.ExitCode!=0)BeginInvoke((Action)delegate{Flash("Windows 未完成"+name);});}catch{}
  });
 }
 ContextMenuStrip PowerChoices(){
  var m=MenuBox();
  foreach(var label in new[]{"锁屏","睡眠","休眠","注销","重新启动","关机"}){
   var selected=label;if(label=="注销")Sep(m);
   Act(m,label+(label=="锁屏"?"":"…"),()=>PowerAction(selected));
  }
  Sep(m);Act(m,"电源和电池设置",()=>Settings("powersleep"));Act(m,"Windows 更新",()=>Settings("windowsupdate"));return m;
 }
 void PowerMenu(){Pop(PowerChoices());}
 void Connectivity(){
  var m=MenuBox();
  Act(m,"网络  ·  "+linkMode+"     查看可用连接",()=>PaintKit.Launch("ms-availablenetworks:"));
  Act(m,"Wi-Fi 设置",()=>Settings("network-wifi"));Act(m,"网络和 Internet",()=>Settings("network-status"));
  Act(m,"移动热点",()=>Settings("network-mobilehotspot"));Act(m,"飞行模式",()=>Settings("network-airplanemode"));
  Act(m,"VPN",()=>Settings("network-vpn"));
  Sep(m);
  Act(m,"蓝牙  ·  "+bluetoothState,BluetoothMenu);
  Act(m,"快速设置     Win + A",()=>OSKey(0x41));
  Act(m,"音频输出与应用音量",OpenMixer);Act(m,"投影与扩展屏",()=>OSKey(0x50));Act(m,"无线显示",()=>OSKey(0x4b));
  Sep(m);Act(m,"Clash   ·   "+Verge.Indicator+"   切换",ToggleProxy);Act(m,"节点   ·   "+Short(Verge.Current),Nodes);
  Pop(m);
 }
 void SystemTools(){
  var m=MenuBox();Act(m,"Windows 设置",()=>Settings(""));Act(m,"应用和功能",()=>Settings("appsfeatures"));
  Act(m,"任务管理器",()=>PaintKit.Launch(Path.Combine(Environment.SystemDirectory,"taskmgr.exe")));
  Act(m,"文件资源管理器",()=>Process.Start("explorer.exe"));Act(m,"搜索",()=>FindFiles());Act(m,"运行…",()=>OSKey(0x52));
  Sep(m);Act(m,"完整系统工具菜单     Win + X",()=>OSKey(0x58));Act(m,"任务栏设置",()=>Settings("taskbar"));Act(m,"星夜控制中心",()=>MainApp.Start("control"));
  Act(m,"关机或注销",PowerMenu);Act(m,"显示桌面",DesktopToggle);Pop(m);
 }
 void OpenNear(DarkForm f,int key){
  DismissFlyout();var b=Screen.PrimaryScreen.Bounds;
  f.Location=new Point(Clamp(ScreenX(key)-f.Width/2,b.Left+6,b.Right-f.Width-6),Math.Max(b.Top+8,PanelEdge-f.Height));
  awakePopup=f;autoClose=false;
  f.Shown+=delegate{SetForegroundWindow(f.Handle);};
  f.Deactivate+=delegate{if(!f.IsDisposed&&!f.Disposing)f.Close();};
  f.Show();f.Activate();
 }
 class CalendarView:DarkForm{
  DateTime month=DateTime.Today;Label title;
  public CalendarView():base("日历",340,368){
   title=LabelAt("",19,42,185,32);Btn("‹",211,39,48,34,()=>Step(-1));Btn("›",267,39,48,34,()=>Step(1));
   Btn("今天",18,312,73,38,()=>{month=DateTime.Today;Step(0);});
   Btn("新建待办",100,312,104,38,()=>{Close();MainApp.Start("newtask");});
   Btn("通知中心",214,312,108,38,()=>{Close();OSKey(0x4e);});Step(0);
  }
  void Step(int n){month=month.AddMonths(n);title.Text=month.ToString("yyyy 年 M 月");Invalidate();}
  protected override void OnPaint(PaintEventArgs e){
   base.OnPaint(e);var g=e.Graphics;Setup(g,scale);string week="一二三四五六日";
   for(int i=0;i<7;i++)T(g,week[i].ToString(),21+43*i,78,40,28,12,dim,false,true);
   var start=new DateTime(month.Year,month.Month,1);int first=((int)start.DayOfWeek+6)%7;
   for(int i=0;i<42;i++){
    DateTime date=start.AddDays(i-first);int x=21+43*(i%7),y=109+32*(i/7);
    if(date==DateTime.Today)R(g,sky,x+6,y,28,28,14);
    S(g,date.Day.ToString(),x,y,40,28,13,date==DateTime.Today?dark:date.Month!=month.Month?Color.FromArgb(119,143,167):white,date==DateTime.Today,true);
   }
  }
  protected override void OnMouseWheel(MouseEventArgs e){Step(e.Delta<0?1:-1);}
 }
 void CalendarMenu(){OpenNear(new CalendarView(),ClockKey);}
 class LaunchView:DarkForm{
  void Link(string name,int col,int row,Action run){
   Btn(name,18+col*141,52+row*56,132,47,()=>{Close();run();});
  }
  public LaunchView(Dock root):base("开始",450,344){
   Link("聚焦搜索",0,0,()=>FindFiles());Link("全部应用",1,0,FindPrograms);Link("最近使用",2,0,FindRecent);
   Link("此电脑",0,1,()=>PaintKit.Launch("shell:MyComputerFolder"));Link("文档",1,1,()=>PaintKit.Launch(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)));Link("下载",2,1,()=>PaintKit.Launch("shell:Downloads"));
   Link("任务视图",0,2,()=>OSKey(0x09));Link("小组件",1,2,()=>OSKey(0x57));Link("系统搜索",2,2,()=>OSKey(0x53));
   Link("Windows 设置",0,3,()=>Settings(""));Link("星夜控制中心",1,3,()=>MainApp.Start("control"));Link("任务管理器",2,3,()=>Process.Start("taskmgr.exe"));
   Btn("Windows 开始菜单",18,288,194,39,()=>{Close();SendKeys.SendWait("^{ESC}");});
   Btn("锁屏",223,288,91,39,()=>{Close();root.PowerAction("锁屏");});
   Btn("电源",324,288,108,39,()=>{Close();root.PowerMenu();});
  }
 }
 void ShowStart(){OpenNear(new LaunchView(this),StartKey);}
 void CloseWindow(TaskWin target){if(target.Alive()&&!testing)PostMessage(target.id,0x10,IntPtr.Zero,IntPtr.Zero);}
}
