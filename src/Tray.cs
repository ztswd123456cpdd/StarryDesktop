using System;
using System.IO;
using System.Windows.Forms;
using System.Threading;
using System.Linq;
using UIA=System.Windows.Automation;

partial class Dock{
 // Explorer owns the notification area and each application's native menu.
 // A temporary return to it also preserves access when the UI language changes.
 void TrayMenu(){
  var m=MenuBox();
  Act(m,"显示托盘图标",OpenTray);
  Act(m,"临时显示完整任务栏      Ctrl+Alt+"+hotStatus[0],NativeTray);
  Act(m,"托盘图标与任务栏设置",()=>Settings("taskbar"));
  Sep(m);Act(m,"通知与日历",()=>OSKey(0x4e));Act(m,"通知设置",()=>Settings("notifications"));
  Act(m,"专注设置",()=>Settings("quiethours"));Act(m,"快捷设置",()=>OSKey(0x41));Act(m,"辅助功能",()=>OSKey(0x55));
  Act(m,"键盘与输入法",LanguageMenu);
  Act(m,"位置、相机与麦克风权限",()=>Settings("privacy"));
  Act(m,"显示桌面",DesktopToggle);Pop(m);
 }
 void OpenTray(){
  if(testing)return;
  RestoreNative(false);BeginTrayVisit();leaseAt=watch.ElapsedMilliseconds+16000;HideBar();
  OSKey(0x42);
  var handle=Taskbar();
  ThreadPool.QueueUserWorkItem(delegate{
   try{
    Thread.Sleep(230);
    if(handle==IntPtr.Zero||handle!=Taskbar()||!IsWindowVisible(handle))return;
    int pid;GetWindowThreadProcessId(handle,out pid);
    if(!String.Equals(Path.GetFileName(Binary(pid)),"explorer.exe",StringComparison.OrdinalIgnoreCase))return;
    var task=UIA.AutomationElement.FromHandle(handle);
    var exact=new UIA.OrCondition(new UIA.PropertyCondition(UIA.AutomationElement.NameProperty,"显示隐藏的图标"),
      new UIA.PropertyCondition(UIA.AutomationElement.NameProperty,"显示隐藏的图标。"),
      new UIA.PropertyCondition(UIA.AutomationElement.NameProperty,"Show hidden icons"),
      new UIA.PropertyCondition(UIA.AutomationElement.NameProperty,"显示隐藏图标"));
    var button=task.FindFirst(UIA.TreeScope.Descendants,new UIA.AndCondition(exact,new UIA.PropertyCondition(UIA.AutomationElement.ControlTypeProperty,UIA.ControlType.Button)));
    object handler;
    if(button!=null&&button.Current.ProcessId==pid&&button.Current.IsEnabled&&!button.Current.IsOffscreen&&button.TryGetCurrentPattern(UIA.InvokePattern.Pattern,out handler)&&watch.ElapsedMilliseconds+14500<leaseAt){
     ((UIA.InvokePattern)handler).Invoke();return;
    }
   }catch{}
   try{BeginInvoke((Action)delegate{if(leaseAt>watch.ElapsedMilliseconds)Flash("托盘已交给系统，点击原栏的上箭头");});}catch(InvalidOperationException){}
  });
 }
}
