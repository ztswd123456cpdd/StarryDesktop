using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Microsoft.Win32;
class MainApp {
 public static string Home=AppDomain.CurrentDomain.BaseDirectory;
 [DllImport("user32.dll")]static extern bool SetProcessDPIAware();
 public static void Start(string arg){Process.Start(new ProcessStartInfo(Application.ExecutablePath,arg){WorkingDirectory=Home,UseShellExecute=false});}
 static void Menu(){
  using(var form=new Form()){form.ShowInTaskbar=false;form.StartPosition=FormStartPosition.Manual;form.FormBorderStyle=FormBorderStyle.None;form.Size=new Size(1,1);form.Location=Cursor.Position;
   var m=new ContextMenuStrip(){Font=new Font("Microsoft YaHei UI",10)};
   Action<string,Action> add=(str,act)=>m.Items.Add(str,null,delegate{act();});
   string key=File.Exists(Home+"status.txt")?File.ReadAllLines(Home+"status.txt")[0]:"";
   add("桌面控制中心",()=>Start("control"));add("聚焦搜索      "+key,()=>Start("search"));add("雪峰工作台",()=>Start("常用"));add("全部入口",()=>Start("全部"));
   add("打开桌面目录",()=>PaintKit.Launch(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)));
   add("打开回收站",()=>PaintKit.Launch("shell:RecycleBinFolder"));m.Items.Add(new ToolStripSeparator());
   add("保存桌面预览到工作台目录",()=>Start("snapshot"));add("添加待办",()=>Start("newtask"));add("天气与城市",()=>Start("city"));add("显示 / 隐藏原图标",()=>Start("toggle"));add("使用说明与还原",()=>PaintKit.Launch(Home+"使用说明.txt"));
   add("退出快捷栏并显示图标",()=>Start("exit"));
   m.Closed+=delegate{form.BeginInvoke((Action)delegate{form.Close();});};
   form.Shown+=delegate{form.Activate();m.Show(Cursor.Position);};Application.Run(form);
  }
 }
 static string mark="Local\\StarryDesktop.V7";
 static void DockMain(){
  bool first;
  using(var m=new Mutex(true,mark,out first)){
   if(!first)return;
   using(var stop=new EventWaitHandle(false,EventResetMode.AutoReset,mark+"Stop"))
   using(var dock=new Dock()){
    var wait=ThreadPool.RegisterWaitForSingleObject(stop,delegate(object _,bool timeout){if(dock.IsHandleCreated)dock.BeginInvoke((Action)delegate{dock.Close();});},null,Timeout.Infinite,true);
    Application.Run(dock);wait.Unregister(null);
   }
  }
 }
 public static void End(){try{using(var s=EventWaitHandle.OpenExisting(mark+"Stop"))s.Set();}catch(WaitHandleCannotBeOpenedException){}}
 [STAThread] public static int Main(string[] args){
  SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  string cmd=args.Length==0?"dock":args[0];
  try{
   switch(cmd){
    case "dock":Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);DockMain();break;
    case "guard":Dock.Guard(args);break;
    case "safety":Dock.Recover();break;
    case "peekbar":Dock.PeekBar();break;
    case "search":Dock.OpenSearch();break;
    case "control":using(var panel=new ControlDesk())Application.Run(panel);break;
    case "sample":using(var panel=new ControlDesk())panel.Sample();break;
    case "snapshot":Dock.RequestPreview();break;
    case "scene":Dock.Preview(args.Length>1?args[1]:"星夜桌面");break;
    case "taskbar":File.WriteAllText(Home+"bar-now.txt",BarState.Get().ToString());break;
    case "city":case "newtask":case "edit":Dock.Edit(cmd,args);break;
    case "exit":End();BarState.Set(false);Desktop.Icons("show");break;
    case "end":End();break;
    case "menu":Menu();break;
    case "hide":case "show":case "toggle":case "get":Desktop.Icons(cmd);break;
    case "wall":Desktop.ApplyWall(args.Length>1?args[1]:Home+"Summit.png");break;
    default:using(var b=new Board(cmd))Application.Run(b);break;
   }return 0;
  }catch(Exception ex){File.AppendAllText(Home+"errors.txt",DateTime.Now+" "+cmd+" "+ex+"\r\n");return cmd=="dock"?Dock.CrashCode:1;}
 }
}
