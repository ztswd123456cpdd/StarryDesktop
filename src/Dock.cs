using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Microsoft.Win32;

using System.Collections.Generic;
using System.Globalization;
using System.Drawing.Imaging;
using System.Net;
using System.Web.Script.Serialization;
using System.Text;
using System.Collections;

partial class Dock:Form {
 [DllImport("user32.dll")]static extern bool RegisterHotKey(IntPtr h,int id,uint mods,int vk);
 [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr h,int id);
 [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr h, IntPtr after,int x,int y,int cx,int cy,uint flags);
 [DllImport("user32.dll")]static extern IntPtr GetDC(IntPtr h);
 [DllImport("user32.dll")]static extern int ReleaseDC(IntPtr h,IntPtr dc);
 [DllImport("gdi32.dll")]static extern IntPtr CreateCompatibleDC(IntPtr h);
 [DllImport("gdi32.dll")]static extern bool DeleteDC(IntPtr h);
 [DllImport("gdi32.dll")]static extern IntPtr SelectObject(IntPtr h,IntPtr o);
 [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr o);
 [DllImport("user32.dll",SetLastError=true)]static extern bool UpdateLayeredWindow(IntPtr hwnd,IntPtr screen,ref Point dst,ref Size sz,IntPtr memory,ref Point src,int key,ref int blend,int flags);
 [DllImport("user32.dll")]static extern IntPtr GetShellWindow();
 [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr h,out RECT r);
 [DllImport("user32.dll")]static extern bool IsIconic(IntPtr h);
 [DllImport("user32.dll")]static extern IntPtr GetWindow(IntPtr h,uint type);
 [DllImport("user32.dll")]static extern bool ShowWindow(IntPtr h,int cmd);
 [DllImport("dwmapi.dll")]static extern int DwmGetWindowAttribute(IntPtr h,int attr,out int value,int bytes);
 [StructLayout(LayoutKind.Sequential)]struct RECT{public int L,T,R,B;}
 bool anchored=false;
 // Keep our layered surfaces as independent popups. A child of Progman can
 // have a live hit test region while the compositor drops all of its pixels.
 static bool Seat(Form f){
  return SetWindowPos(f.Handle,new IntPtr(1),0,0,0,0,0x213);
 }
 static bool OnScreen(IntPtr h){
  int cloak;
  return IsWindowVisible(h)&&!IsIconic(h)&&(DwmGetWindowAttribute(h,14,out cloak,4)!=0||cloak==0);
 }
 static void SeatAll(){
  foreach(var d in windows)if(d.Visible&&!(d.kind==6&&host!=null))d.anchored=Seat(d);
  if(night!=null&&!night.IsDisposed)Seat(night);
 }
 static bool lastDesktop;
 static void CheckLayer(){
  var desktop=GetShellWindow();
  if(desktop==IntPtr.Zero)return;
  var fore=GetForegroundWindow();bool exposed=fore==desktop;
  bool repair=exposed!=lastDesktop;
  lastDesktop=exposed;
  foreach(var d in windows){
   if(d.kind==6&&host!=null)continue;
   if((opt.hidden&(1<<d.kind))!=0&&d.kind!=6)continue;
   if(d.moving)return;
   if(IsIconic(d.Handle)||!IsWindowVisible(d.Handle)){
    ShowWindow(d.Handle,4);d.UpdateBar();repair=true;
   }
   if(exposed&&!OnScreen(d.Handle)){
    ShowWindow(d.Handle,0);ShowWindow(d.Handle,4);d.UpdateBar();repair=true;
   }
  }
  if(repair)SeatAll();
 }
 protected override CreateParams CreateParams {get{var cp=base.CreateParams;cp.ExStyle|=0x80000|0x80|0x8000000;return cp;}}
 protected override bool ShowWithoutActivation {get{return true;}}

 public int kind,zoom=-1; public float z; public int w,h;
 string hk="";int tick; bool ready; Bitmap glass;
 System.Windows.Forms.Timer timer;
 static string home=MainApp.Home;
 static List<Dock> windows=new List<Dock>();
 static Bitmap blur;
 static List<Item> catalog;
 static string[] names={"星夜文件夹","运行状态","本地时间","天气","今日待办","媒体","雪峰快捷栏","专注"};
 static Color white=Color.FromArgb(250,252,255),sky=Color.FromArgb(178,214,255),light=Color.FromArgb(202,218,238),dim=Color.FromArgb(170,189,214),mint=Color.FromArgb(117,234,206);
 static CultureInfo en=new CultureInfo("en-US"),zh=new CultureInfo("zh-CN");
 public Dock():this(6){}
 public Dock(int index){
  kind=index;AllowDrop=kind==6||kind==7;place=Place.Read(kind);FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;AutoScaleMode=AutoScaleMode.None;Text=names[kind];StartPosition=FormStartPosition.Manual;
  LayoutDock();
 }
 void LayoutDock(){
  var a=Screen.PrimaryScreen.Bounds;
  z=Math.Min(a.Width/1620f,a.Height/1066.6667f);float W=a.Width/z,H=a.Height/z;
  float y=(H-1066.667f)*.35f;
  int edge=Math.Max(22,(int)((W-1642)*.23+18));int right=(int)W-edge-378;
  int[] widths={378,378,378,378,378,378,lead+trail+548+(apps.Length-12)*43,368},heights={578,193,193,296,258,193,75,60};
  w=widths[kind];h=heights[kind];float baseZ=z;z*=place.scale/100f;
  if(kind==6)z=Math.Min(z,a.Width*.97f/w);
  float X=kind<=1?edge:(kind>=3&&kind<=5?right:(W-w)/2);
  float Y=new float[]{42+y,646+y,646+y,42+y,362+y,646+y,H-104,9}[kind];
  int ww=(int)Math.Round(w*z),hh=(int)Math.Round((h+(kind==6?32:0))*z);
  int x0=a.Left+(place.x>=0?(int)Math.Round(place.x*(a.Width-ww)):(int)Math.Round(X*baseZ+(baseZ-z)*w/2));
  int y0=a.Top+(place.y>=0?(int)Math.Round(place.y*(a.Height-hh)):(int)Math.Round((Y-(kind==6?32:0))*baseZ+(baseZ-z)*h/2));
  Bounds=new Rectangle(Clamp(x0,a.Left+2,a.Right-ww-2),Clamp(y0,a.Top+2,a.Bottom-hh-2),ww,hh);
  if(glass!=null){glass.Dispose();glass=null;}
 }
 static void Prepare(){
  if(blur!=null)blur.Dispose();
  var area=Screen.PrimaryScreen.Bounds;
  using(var source=new Bitmap(opt.Wallpaper())){Sample(source,area);
   blur=new Bitmap(area.Width/12,area.Height/12);
   using(var g=Graphics.FromImage(blur)){
    g.InterpolationMode=InterpolationMode.HighQualityBicubic;
    float q=Math.Max((float)blur.Width/source.Width,(float)blur.Height/source.Height);
    g.DrawImage(source,(blur.Width-source.Width*q)/2,(blur.Height-source.Height*q)/2,source.Width*q,source.Height*q);
   }
  }
  LoadCatalog();
 }
 static int catalogVersion;
 static bool updatingCatalog;
 static void LoadCatalog(){var c=new Catalog();catalog=c.items;quick=c.Find("常用","");++catalogVersion;}
 static async void RefreshCatalog(){
  if(updatingCatalog)return;
  updatingCatalog=true;int expected=catalogVersion;
  try{
   var result=await System.Threading.Tasks.Task.Run(()=>new Catalog());
   if(host==null||host.IsDisposed||catalogVersion!=expected)return;
   var favorites=result.Find("常用","");
   if(result.items.Count==catalog.Count&&result.items.Zip(catalog,(a,b)=>a.path==b.path&&a.label==b.label&&a.note==b.note&&a.folder==b.folder).All(ok=>ok)
     &&favorites.Select(a=>a.path).SequenceEqual(quick.Select(a=>a.path)))return;
   catalog=result.items;quick=favorites;++catalogVersion;
   RefreshOne(0);RefreshOne(6);
  }catch(Exception ex){Log(ex);}
  finally{updatingCatalog=false;}
 }
 static void Setup(Graphics g,float size){g.ScaleTransform(size,size);g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;}
 Bitmap Frost(){
  var bmp=new Bitmap(Width,Height,PixelFormat.Format32bppPArgb);
  using(var g=Graphics.FromImage(bmp)){
   if(kind==7)return bmp;Setup(g,z);if(kind==6)g.TranslateTransform(0,32);
   float r=kind==7?19:kind==6?23:22;
   using(var p=PaintKit.Shape(1.5f,1.5f,w-3,h-3,r)){
    var state=g.Save();g.SetClip(p);
    var area=Screen.PrimaryScreen.Bounds;
    using(var a=new ImageAttributes()){
     var m=new ColorMatrix();m.Matrix33=opt.glass?.39f+opt.opacity*.0048f:0;a.SetColorMatrix(m);a.SetWrapMode(WrapMode.TileFlipXY);
     g.DrawImage(blur,new Rectangle(0,0,w,h),(Left-area.Left)*blur.Width/(float)area.Width,(Top-area.Top+(kind==6?32*z:0))*blur.Height/(float)area.Height,Width*blur.Width/(float)area.Width,h*z*blur.Height/(float)area.Height,GraphicsUnit.Pixel,a);
    }
    int alpha=Math.Min(218,Math.Max(42,(kind==6?175:kind==2?82:121)+(opt.opacity-56)*2));
    using(var b=new LinearGradientBrush(new Point(0,0),new Point(0,h),Color.FromArgb(alpha,kind==7?2:9,kind==7?4:19,kind==7?9:37),Color.FromArgb(Math.Min(249,alpha+36),3,9,21)))g.FillPath(b,p);
    using(var b=new LinearGradientBrush(new Point(0,0),new Point(0,88),Color.FromArgb(kind==7?6:19,172,205,253),Color.Transparent))g.FillRectangle(b,0,0,w,85);
    g.Restore(state);
    using(var grad=new LinearGradientBrush(new Point(0,0),new Point(0,h),white,white)){
     var cb=new ColorBlend(7);cb.Positions=new float[]{0,.013f,.13f,.59f,.91f,.989f,1};
     cb.Colors=new[]{A(213),A(84),A(45),A(31),A(64),A(132),A(205)};
     grad.InterpolationColors=cb;
     using(var pen=new Pen(grad,kind==7?.7f:1.15f))g.DrawPath(pen,p);
    }
    if(kind!=7)using(var l=new LinearGradientBrush(new Point(0,0),new Point(w,0),white,white)){
     var c=new ColorBlend(5){Positions=new float[]{0,.19f,.54f,.84f,1},Colors=new[]{A(5),A(194),A(4),A(142),A(0)}};l.InterpolationColors=c;
     using(var k=new Pen(l,1)){g.DrawLine(k,r,2,w-r,2);g.DrawLine(k,r,h-1.7f,w-r,h-1.7f);}
    }
   }
  }Lens(bmp);return bmp;
 }
 static Color A(int a){return Color.FromArgb(a,224,237,255);}
 static void T(Graphics g,string s,float x,float y,float width,float height,float size,Color color,bool bold=false,bool center=false,string font="Microsoft YaHei UI"){PaintKit.Txt(g,s,x,y,width,height,size,color,bold,center,font);}
 static void S(Graphics g,string s,float x,float y,float width,float height,float size,Color color,bool bold=false,bool center=false){T(g,s,x,y,width,height,size,color,bold,center,"Segoe UI");}
 static void I(Graphics g,string icon,float x,float y,float size,Color color){PaintKit.Glyph(g,icon,x,y,size,color);}
 static void R(Graphics g,Color c,float x,float y,float width,float height,float radius){if(width>.05&&height>.05)PaintKit.Round(g,c,x,y,width,height,Math.Min(Math.Min(width,height)/2,radius));}
 static void Line(Graphics g,float x,float y,float a,float b,Color c,float thickness=1){using(var p=new Pen(c,thickness){StartCap=LineCap.Round,EndCap=LineCap.Round})g.DrawLine(p,x,y,a,b);}
 static void Dot(Graphics g,float x,float y,float radius,Color c){using(var b=new SolidBrush(c))g.FillEllipse(b,x-radius,y-radius,2*radius,2*radius);}
 public Bitmap Render(){
  if(blur==null)Prepare();if(glass==null)glass=Frost();
  var b=glass.Clone(new Rectangle(0,0,Width,Height),PixelFormat.Format32bppPArgb);
  using(Graphics g=Graphics.FromImage(b)){Setup(g,z);Shine(g);switch(kind){case 0:Files(g);break;case 1:Stats(g);break;case 2:Clock(g);break;case 3:Weather(g);break;case 4:Tasks(g);break;case 5:Player(g);break;case 6:LevelLine(g);g.TranslateTransform(0,32);Bar(g);break;case 7:DrawIsland(g);break;}}
  return b;
 }
 protected override void OnShown(EventArgs e){
  base.OnShown(e);LayoutDock();
  if(kind==6){
   Prepare();foreach(char c in "JKU"){if(RegisterHotKey(Handle,1,0x4003,c)){hk="Ctrl + Alt + "+c;break;}}
   changed=File.GetLastWriteTimeUtc(Prefs.FileName);resetAt=File.GetLastWriteTimeUtc(Prefs.Root+"reset.txt");LoadTasks();LoadWeather();QueueStats();PollMedia();Downloads();
  }
  UpdateBar();anchored=Seat(this);
  ready=true;windows.Add(this);if(kind==7)StartupIsland();if(kind!=6&&(opt.hidden&(1<<kind))!=0)Hide();
  if(windows.Count==8){SeatAll();windows[0].LogStatus();windows[0].AdjustEnergy();}
  if(kind==6){
   night=new Skyfall();night.Show();
   foreach(var index in new int[]{0,1,2,3,4,5,7})new Dock(index).Show();
   timer=new System.Windows.Forms.Timer(){Interval=1000};timer.Tick+=Pulse;peaks=new System.Windows.Forms.Timer(){Interval=175};peaks.Tick+=LevelEvent;timer.Start();Attach();LogStatus();
  }
 }
 void LogStatus(){File.WriteAllLines(home+"status.txt",new[]{hk}.Concat(windows.Select(d=>d.Text+" anchored="+d.anchored+" visible="+OnScreen(d.Handle)+" "+d.Bounds)).Concat(new[]{"v7 mode="+arrangement+" sound="+barVolume+" brightness="+barLight+" bluetooth="+bluetoothState+" language="+language+" windows="+running.Count+" groups="+running.Select(t=>t.key).Distinct().Count()+" extra="+order.Count+" slots="+apps.Length+" sleeping="+sleeping+" guard="+(guardOK>watch.ElapsedMilliseconds)+" corners="+hotCorners+" proxy="+Verge.State+" selectors="+Verge.Groups.Count+" keys="+hotStatus+" history="+Verge.DelayCount+" apps="+String.Join(",",apps.Select(a=>Group(a).Count))}).ToArray());}
 public static void RefreshOne(int index){foreach(var d in windows)if(d.kind==index&&d.Visible&&!d.moving)d.UpdateBar();}
 void Pulse(object sender,EventArgs e){
  tick++;
  try{
   ReadOptions();CheckLayer();AdjustEnergy();
   if(tick%30==0)TrimCaches();
   if(Game){
    if(snapshot.WaitOne(0))Snapshot();
    if(tick%30==3)LogStatus();
    if(focusing&&DateTime.Now>=finish){focusing=false;done=true;}
    return;
   }
   ReadRibbon(false);if(tick%6==0)PollBluetooth();if(tick%10==2)Verge.Refresh();if(tick%10==3)LogStatus();
   if(snapshot.WaitOne(0)){Snapshot();}
   if(tick%45==0){CloseAudio();ResetMeter();}
   if(covered||low){
    if(focusing&&DateTime.Now>=finish){focusing=false;done=true;System.Media.SystemSounds.Asterisk.Play();}
    if(tick%(covered?30:9)==1){QueueStats();PollMedia();RefreshOne(2);RefreshOne(5);RefreshOne(7);}
    if(focusing&&!covered)RefreshOne(7);
   }else{
   if(tick%3==1){QueueStats();PollMedia();}
   if(tick%3==2||playing)RefreshOne(5);if(playing&&!peaks.Enabled)peaks.Start();
   if(tick%10==0||DateTime.Now.Second==0){RefreshOne(2);if(!focusing)RefreshOne(7);}
   if(focusing){if(DateTime.Now>=finish){focusing=false;System.Media.SystemSounds.Asterisk.Play();done=true;}RefreshOne(7);}
   }
   if(tick%60==0){LogStatus();RefreshCatalog();RefreshOne(3);RefreshOne(4);if(tick%1800==0)LoadWeather();}
   if(File.GetLastWriteTimeUtc(todoFile)!=lastTodo){LoadTasks();RefreshOne(4);}
   if(File.GetLastWriteTimeUtc(cityFile)!=lastCity){LoadWeather();RefreshOne(3);}
   if(city!=""&&tick%5==0)RefreshOne(3);

  }catch(Exception ex){Log(ex);}
 }
 static void Log(Exception ex){try{string f=home+"widget-log.txt";if(!File.Exists(f)||new FileInfo(f).Length<5000)File.AppendAllText(f,DateTime.Now.ToString("s")+" "+ex.GetType().Name+" "+ex.Message+"\n");}catch{}}
 protected override void OnFormClosed(FormClosedEventArgs e){
  if(bounce!=null)bounce.Dispose();if(events!=null)events.Dispose();if(kind==6){Detach();if(night!=null)night.Close();CloseAudio();if(observer!=null)observer.Dispose();if(timer!=null)timer.Stop();if(peaks!=null)peaks.Stop();ResetMeter();if(hk!="")UnregisterHotKey(Handle,1);foreach(var d in windows.ToArray())if(d!=this&&!d.IsDisposed)d.Close();}
  if(glass!=null){glass.Dispose();glass=null;}base.OnFormClosed(e);
 }
 protected override void WndProc(ref Message m){
  if(ready&&kind==6&&m.Msg>=0xC000)DesktopMessage(m.Msg,unchecked((int)m.WParam.ToInt64()));
  if(m.Msg==0x312){Hot(m.WParam.ToInt32());return;}
  base.WndProc(ref m);
  if(ready && kind==6 && (m.Msg==0x7e||m.Msg==0x2e0||(m.Msg==0x1a&&m.WParam.ToInt32()==47)))BeginInvoke((Action)delegate{Prepare();if(night!=null)night.Generate();foreach(var d in windows){d.LayoutDock();d.UpdateBar();}LogStatus();});
 }
 void UpdateBar(){
  if(kind==6&&sleeping)return;using(var b=Render())SendBitmap(this,b);
 }
 static void SendBitmap(Form form,Bitmap b){
  IntPtr dc=GetDC(IntPtr.Zero),mem=CreateCompatibleDC(dc),image=b.GetHbitmap(Color.FromArgb(0)),old=SelectObject(mem,image);
  try{Point dst=form.Location,src=Point.Empty;Size sz=b.Size;int blend=0x01FF0000;
   if(!UpdateLayeredWindow(form.Handle,dc,ref dst,ref sz,mem,ref src,0,ref blend,2))throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
  }finally{SelectObject(mem,old);DeleteObject(image);DeleteDC(mem);ReleaseDC(IntPtr.Zero,dc);}
 }
}
