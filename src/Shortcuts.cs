using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Management;
partial class Dock{
 class GlassColors:ProfessionalColorTable{
  public override Color MenuItemSelected{get{return sel;}}
  public override Color ToolStripDropDownBackground{get{return dark;}}
  public override Color MenuBorder{get{return Color.FromArgb(69,92,118);}}
  public override Color MenuItemBorder{get{return sel;}}
  public override Color MenuItemSelectedGradientBegin{get{return sel;}}
  public override Color MenuItemSelectedGradientEnd{get{return sel;}}
  public override Color ImageMarginGradientBegin{get{return dark;}}
  public override Color ImageMarginGradientMiddle{get{return dark;}}
  public override Color ImageMarginGradientEnd{get{return dark;}}
 }
 static ContextMenuStrip MenuBox(){
  var m=new ContextMenuStrip{Renderer=new ToolStripProfessionalRenderer(new GlassColors()){RoundedEdges=false},BackColor=dark,ForeColor=white,ShowImageMargin=false,Font=new Font("Microsoft YaHei UI",10),Padding=new Padding(5),ShowCheckMargin=false};
  m.Opened+=delegate{Corners(m);};m.Closed+=delegate{if(!m.IsDisposed)m.BeginInvoke((Action)delegate{m.Dispose();});};return m;
 }
 static ToolStripMenuItem Act(ContextMenuStrip m,string label,Action action){
  var b=new ToolStripMenuItem(label.Replace("&","&&")){ForeColor=white,BackColor=dark,Padding=new Padding(8,5,8,5)};
  b.Click+=delegate{try{action();}catch(Exception ex){Log(ex);if(host!=null)host.Flash("此操作当前不可用");}};
  m.Items.Add(b);return b;
 }
 static void Sep(ContextMenuStrip m){m.Items.Add(new ToolStripSeparator());}
 void Pop(ContextMenuStrip m,bool hover=false){
  DismissFlyout();popupMenu=m;autoClose=hover;autoLeave=watch.ElapsedMilliseconds+600;
  if(hover){
   var size=m.GetPreferredSize(Size.Empty);var p=Cursor.Position;
   m.Show(new Point(Math.Max(6,Math.Min(p.X-size.Width/2,Screen.PrimaryScreen.Bounds.Width-size.Width-6)),Math.Max(4,Top+(int)(z*23)-size.Height)));
  }else m.Show(Cursor.Position);
 }
 static readonly List<string> shelf=new List<string>();
 static void SaveShelf(string[] files){
  if(files==null)return;
  foreach(var f in files.Where(x=>Finder.Local(x)).Take(40)){shelf.RemoveAll(s=>String.Equals(s,f,StringComparison.OrdinalIgnoreCase));shelf.Insert(0,f);}
  if(shelf.Count>40)shelf.RemoveRange(40,shelf.Count-40);
  if(stack!=null&&!stack.IsDisposed&&stack.stored)stack.Reload();
  Notify("暂存  ·  "+shelf.Count+" 项，点灵动岛中键取出");
 }
 static void OpenShelf(){OpenStack(true);}
 static void FileMenu(Item a){
  var m=MenuBox();
  Act(m,"打开",()=>PaintKit.Launch(a.path));
  if(File.Exists(a.path)||a.folder){
   Act(m,"速览      Space",()=>QuickLook.ShowItem(a.path));
   if(a.folder)Act(m,"展开文件夹",()=>FindFolder(a.label,a.path));
   Act(m,"打开所在位置",()=>RevealFile(a.path));
   Act(m,"复制路径",()=>Clipboard.SetText(a.path));
   Act(m,"暂存到灵动岛",()=>SaveShelf(new[]{a.path}));
  }
  Act(m,quick.Any(t=>t.path==a.path)?"取消常用":"固定到常用",()=>{new Catalog().Toggle(a);LoadCatalog();RefreshOne(0);});
  m.Show(Cursor.Position);
 }
 static void RevealFile(string path){
  if(Finder.Local(path))PaintKit.Launch("explorer.exe","/select,\""+path+"\"");
 }
 async void ShowFiles(string name){
  var a=catalog.FirstOrDefault(i=>i.label==name);if(a==null)return;
  string[] files;
  try{files=await Finder.Folder(a.path).Fetch();}catch{files=new string[0];}
  if(IsDisposed||sleeping||moving||down||Held()||SlidersOpen||hoverAt!=0||hoverKey!=name||zoom<0||zoom>=apps.Length||apps[zoom]!=name)return;
  var m=MenuBox();if(name=="下载")Act(m,"最近下载  ·  多选拖出",()=>OpenStack(false));Act(m,"打开"+name,()=>PaintKit.Launch(a.path));
  Act(m,"最近使用",FindRecent);
  Act(m,"浏览此文件夹",()=>FindFolder(name,a.path));Sep(m);
  foreach(var path in files.Take(9)){var item=path;Act(m,Short(Path.GetFileName(item)),()=>PaintKit.Launch(item));}
  Pop(m,true);
 }
 async void AddRecentItems(ContextMenuStrip m,string ext){
  string[] files;
  try{files=await Finder.recentFiles.Fetch();}catch{return;}
  if(IsDisposed||m.IsDisposed||!m.Visible||popupMenu!=m)return;
  var extensions=ext.Split(' ');
  m.SuspendLayout();
  try{
   foreach(string p in files.Where(x=>extensions.Contains(Path.GetExtension(x),StringComparer.OrdinalIgnoreCase)).Take(6)){
    var path=p;Act(m,Short(Path.GetFileName(p)),()=>PaintKit.Launch(path));
   }
  }finally{m.ResumeLayout();}
 }
 static string Short(string s){return s.Length>35?s.Substring(0,32)+"…":s;}
 static void OSKey(byte key){
  if(Control.ModifierKeys!=Keys.None)return;
  keybd_event(0x5B,0,0,IntPtr.Zero);keybd_event(key,0,0,IntPtr.Zero);keybd_event(key,0,2,IntPtr.Zero);keybd_event(0x5B,0,2,IntPtr.Zero);
 }
 [DllImport("user32.dll")]static extern void keybd_event(byte vk,byte scan,uint flags,IntPtr extra);
 void ControlsMenu(bool hover){
  var m=MenuBox();
  Act(m,"星夜控制中心",()=>MainApp.Start("control"));Act(m,"Windows 设置",()=>Settings(""));
  Act(m,"快捷控制    Ctrl+Alt+"+hotStatus[3],OpenHub);
  Act(m,"音频输出与应用音量",OpenMixer);
  Act(m,"电源   ·   关机、重启、睡眠",PowerMenu);Sep(m);
  Act(m,"Clash   ·   "+Verge.Indicator+"      切换",ToggleProxy);
  Act(m,"选择节点   "+Short(Verge.Current)+"   Ctrl+Alt+"+hotStatus[2],Nodes);
  Sep(m);
  Act(m,"网络与蓝牙",Connectivity);
  Act(m,"系统托盘与通知",TrayMenu);
  Act(m,"输入法与键盘",LanguageMenu);
  Sep(m);
  Act(m,"窗口总览      Ctrl+Alt+"+hotStatus[1],Overview);
  Act(m,"显示桌面",DesktopToggle);
  Act(m,hotCorners?"关闭触发角":"启用触发角   ·   左上总览 / 右下桌面",()=>{hotCorners=!hotCorners;Option("corners",hotCorners);});
  Act(m,autoHideAll?"恢复常驻，最大化收起":"改为自动隐藏",()=>{autoHideAll=!autoHideAll;Option("always-hide",autoHideAll);});
  Act(m,Option("native")?"重新接管底边":"恢复 Windows 原任务栏",()=>{if(Option("native")){preferNative=false;Option("native",false);BeginGuard();}else RestoreNative(true);});
  Act(m,"更多桌面选项与还原…",()=>MainApp.Start("menu"));
  Pop(m,hover);
 }
 void BarMenu(string key,List<TaskWin> wins){
  if(key=="设置"){ControlsMenu(false);return;}
  var m=MenuBox();
  if(key=="工作台"){
   Act(m,"聚焦搜索     "+hk,()=>FindFiles());Act(m,"所有应用",FindPrograms);
   Act(m,"最近使用",FindRecent);Act(m,"文件暂存    "+shelf.Count,OpenShelf);
   Act(m,"窗口总览    Ctrl+Alt+"+hotStatus[1],Overview);Act(m,"虚拟桌面",()=>OSKey(0x09));Act(m,"显示桌面",DesktopToggle);
   Sep(m);Act(m,"Windows 开始菜单",()=>SendKeys.SendWait("^{ESC}"));Act(m,"任务管理器",()=>Process.Start("taskmgr.exe"));
   Act(m,"锁屏",()=>PowerAction("锁屏"));Act(m,"电源与关机选项",PowerMenu);Act(m,"雪峰工作台（备用）",()=>MainApp.Start("常用"));Act(m,"桌面选项…",()=>MainApp.Start("menu"));
  }else{
   foreach(var t in wins.Take(12)){var win=t;Act(m,Short(win.title),()=>ActivateTask(win));}
   if(wins.Count>0){
    Act(m,"查看全部窗口",()=>ShowWindows(wins,0,false));
    Act(m,"最小化",()=>{foreach(var win in wins)if(win.Alive())ShowWindowAsync(win.id,6);});
    Act(m,wins.Count==1?"关闭窗口":"关闭这组窗口…",()=>{
     if(wins.Count>1&&MessageBox.Show("关闭该应用的 "+wins.Count+" 个窗口吗？","星夜桌面",MessageBoxButtons.OKCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.OK)return;
     foreach(var win in wins)CloseWindow(win);
    });
    Sep(m);
   }
   if(key!="更多窗口"){
    Act(m,"打开 "+key,()=>OpenApp(key,true));
    if(!defaults.Take(2).Concat(defaults.Skip(9)).Contains(key))Act(m,pinned.Contains(key)?"取消固定":"固定到底栏",()=>PinApp(key));
   }
   if(key=="桌面"||key=="下载")Act(m,"展开文件夹",()=>FindFolder(key,catalog.First(a=>a.label==key).path));
   if(key=="回收站")Act(m,"显示桌面",DesktopToggle);
   Act(m,"最近使用",FindRecent);
   Act(m,"文件暂存    "+shelf.Count,OpenShelf);
   Act(m,"原生任务栏与应用菜单",NativeTray);
  }
  Pop(m);
  var ext=key=="Word"?".doc .docx .rtf":key=="PowerPoint"?".ppt .pptx":key=="AutoCAD"?".dwg .dxf":key=="EXCEL"?".xls .xlsx":"";
  if(ext!="")AddRecentItems(m,ext);
 }
}
