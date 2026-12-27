using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Threading;
using System.Diagnostics;

class Prefs{
 public int opacity=56,power=1,hidden=0;
 public bool glass=true,glow=true,zoom=true,stars=true,island=true,snap=true,locked=false,battery=true,downloads=true,fullscreen=true;
 public string paper="";
 public static string Root=AppDomain.CurrentDomain.BaseDirectory;
 public static string FileName=Root+"appearance.json";
 public static string[] Widgets={"文件与应用","性能监控","手写时钟","月相与天气","今日待办","媒体控制","悬浮栏","灵动岛"};
 public string Wallpaper(){return !String.IsNullOrEmpty(paper)&&File.Exists(paper)?paper:Root+"Alpine.png";}
 public static Prefs Read(){
  try{if(File.Exists(FileName)){
   var s=new JavaScriptSerializer().Deserialize<Prefs>(File.ReadAllText(FileName));
   if(s==null)return new Prefs();
   s.opacity=Math.Max(18,Math.Min(88,s.opacity));s.power=Math.Max(0,Math.Min(2,s.power));if(s.paper==null||s.paper.StartsWith(@"\\")||s.paper.Length>500)s.paper="";
   return s;
  }}catch{}return new Prefs();
 }
 public static void Atomic(string file,string data){
  string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";File.WriteAllText(temp,data,Encoding.UTF8);
  if(File.Exists(file))File.Replace(temp,file,null);else File.Move(temp,file);
 }
 public void Save(){Atomic(FileName,new JavaScriptSerializer().Serialize(this));}
}
class Place {
 public int scale=100;
 public double x=-1,y=-1;
 public static string PathFor(int i){return Prefs.Root+"widget-"+i+".json";}
 public static Place Read(int i){
  try{if(File.Exists(PathFor(i))){
   var p=new JavaScriptSerializer().Deserialize<Place>(File.ReadAllText(PathFor(i)));
   if(p!=null&&p.scale>=65&&p.scale<=145&&p.x>=-1&&p.x<=1&&p.y>=-1&&p.y<=1)return p;
  }}catch{}return new Place();
 }
 public void Save(int i){Prefs.Atomic(PathFor(i),new JavaScriptSerializer().Serialize(this));}
 public static void Reset(){for(int i=0;i<8;i++)new Place().Save(i);Prefs.Atomic(Prefs.Root+"reset.txt",DateTime.UtcNow.Ticks.ToString());}
}
partial class Dock{
 static Prefs opt=Prefs.Read();
 static DateTime changed,resetAt;
 static bool quiet,covered,low;
 static void ReadOptions(){
  var before=opt;
  DateTime stamp=File.GetLastWriteTimeUtc(Prefs.FileName),r=File.GetLastWriteTimeUtc(Prefs.Root+"reset.txt");
  if(stamp==changed&&resetAt==r)return;
  bool reset=resetAt!=r;resetAt=r;changed=stamp;opt=Prefs.Read();
  if(before.downloads!=opt.downloads)windows[0].Downloads();
  if(before.Wallpaper()!=opt.Wallpaper()){
   try{Prepare();Desktop.ApplyWall(opt.Wallpaper());}catch(Exception ex){opt.paper=before.paper;Log(ex);Prepare();}
  }
  foreach(Dock d in windows){
   if(reset)d.place=Place.Read(d.kind);
   d.LayoutDock();d.UpdateBar();
   bool visible=d.kind==6||(opt.hidden&(1<<d.kind))==0;
   if(d.Visible!=visible)d.Visible=visible;
  }
  SeatAll();windows[0].LogStatus();
 }

 Place place;
 bool down,moving;
 Point origin,where;
 long lastPaint;
 float px=-1,py=-1;
 void SetPlace(){
  var s=Screen.PrimaryScreen.Bounds;
  place.x=Math.Max(0,Math.Min(1,(Left-s.X)/(double)Math.Max(1,s.Width-Width)));
  place.y=Math.Max(0,Math.Min(1,(Top-s.Y)/(double)Math.Max(1,s.Height-Height)));
  place.Save(kind);
 }
 int Clamp(int pos,int min,int max){return Math.Max(min,Math.Min(max,pos));}
 Point Align(int x,int y,bool snapping){
  var s=Screen.PrimaryScreen.Bounds;
  var xx=new List<int>{s.Left+8,s.Left+(s.Width-Width)/2,s.Right-Width-8};
  var yy=new List<int>{s.Top+8,s.Top+(s.Height-Height)/2,s.Bottom-Height-8};
  if(snapping){
   int gap=(int)(z*14);
   foreach(var d in windows)if(d!=this&&d.Visible){
    xx.AddRange(new int[]{d.Left,d.Right-Width,d.Left-Width-gap,d.Right+gap});
    yy.AddRange(new int[]{d.Top,d.Bottom-Height,d.Top-Height-gap,d.Bottom+gap});
   }
   int a=xx.OrderBy(v=>Math.Abs(v-x)).First(),b=yy.OrderBy(v=>Math.Abs(v-y)).First();
   if(Math.Abs(a-x)<10*z)x=a;if(Math.Abs(b-y)<10*z)y=b;
  }
  return new Point(Clamp(x,s.Left+2,s.Right-Width-2),Clamp(y,s.Top+2,s.Bottom-Height-2));
 }
 void ResizeCard(int step){
  if(opt.locked)return;
  int cx=Left+Width/2,cy=Top+Height/2;
  place.scale=Clamp(place.scale+step,65,145);LayoutDock();Location=Align(cx-Width/2,cy-Height/2,false);SetPlace();UpdateBar();
 }
 protected override void OnMouseDown(MouseEventArgs e){
  if(e.Button==MouseButtons.Left&&kind==6&&!opt.locked)StartBarDrag(e);if(e.Button==MouseButtons.Left&&!opt.locked){origin=Cursor.Position;where=Location;moving=false;down=true;Capture=true;}
 }
 protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture){down=false;holdingIcon=null;}base.OnMouseCaptureChanged(e);}
 bool Drag(){
  if(!down)return false;
  Point p=Cursor.Position;int dx=p.X-origin.X,dy=p.Y-origin.Y;
  if(!moving&&Math.Abs(dx)+Math.Abs(dy)<7)return false;
  if(kind==6&&Reorder(p))return true;
  if(kind==0&&HoverItem()!=null&&(ModifierKeys&Keys.Control)!=0){
    var file=HoverItem().path;down=false;Capture=false;
    if(File.Exists(file)||Directory.Exists(file))DoDragDrop(new DataObject(DataFormats.FileDrop,new[]{file}),DragDropEffects.Copy|DragDropEffects.Link);return true;
  }
  moving=true;Cursor=Cursors.SizeAll;Location=Align(where.X+dx,where.Y+dy,opt.snap&&(ModifierKeys&Keys.Shift)==0);return true;
 }
 bool Release(){
  holdingIcon=null;if(reorder){reorder=false;down=moving=false;Capture=false;SavePins();return true;}
  bool moved=moving;down=moving=false;Capture=false;
  if(moved){SetPlace();px=py=-1;zoom=-1;ClearFrost();UpdateBar();windows[0].LogStatus();}
  return moved;
 }
 void ClearFrost(){if(glass!=null){glass.Dispose();glass=null;}}
}
