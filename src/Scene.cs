using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Threading;
using System.Linq;
using Microsoft.Win32;
class BarState {
 [StructLayout(LayoutKind.Sequential)]struct AB{public int size;public IntPtr handle;public uint callback,edge;public int x,y,r,b;public IntPtr param;}
 [DllImport("shell32.dll")]static extern UIntPtr SHAppBarMessage(uint msg,ref AB data);
 static int Request(uint msg,int flags){var data=new AB();data.size=Marshal.SizeOf(typeof(AB));data.param=new IntPtr(flags);return (int)SHAppBarMessage(msg,ref data).ToUInt32();}
 public static int Get(){return Request(4,0);}
 public static void Set(bool hide){
  string f=MainApp.Home+"original-taskbar.txt";int old=Get();
  if(!File.Exists(f)){if(!hide)return;File.WriteAllText(f,old.ToString());}
  var next=hide?(old|1):int.Parse(File.ReadAllText(f));
  if(old!=next)Request(10,next);
 }

}
partial class Dock{
 static EventWaitHandle snapshot=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\StarryDesktop.Snapshot");
 public static void RequestPreview(){snapshot.Set();}
 static void Snapshot(){
  var a=Screen.PrimaryScreen.Bounds;
  string file=home+"星夜实况-"+DateTime.Now.ToString("yyyyMMdd-HHmmss");
  using(var bmp=new Bitmap(a.Width,a.Height,PixelFormat.Format24bppRgb))
  using(var g=Graphics.FromImage(bmp)){
   using(var src=new Bitmap(opt.Wallpaper())){
    float s=Math.Max((float)a.Width/src.Width,(float)a.Height/src.Height);
    g.InterpolationMode=InterpolationMode.HighQualityBicubic;
    g.DrawImage(src,(a.Width-src.Width*s)/2,(a.Height-src.Height*s)/2,src.Width*s,src.Height*s);
   }
   if(night!=null)night.Overlay(g);foreach(var d in windows)if(d.anchored&&IsWindowVisible(d.Handle))using(var picture=d.Render()){g.DrawImageUnscaled(picture,d.Left,d.Top);}
   bmp.Save(file+".png",ImageFormat.Png);
   using(var small=new Bitmap(bmp,1536,960))small.Save(file+"-view.png",ImageFormat.Png);
  }
 }
 public static void Preview(string file){
  Prepare();LoadTasks();LoadWeather();ReadStats();PollMedia();Thread.Sleep(1200);ReadStats();
  var a=Screen.PrimaryScreen.Bounds;
  using(var bmp=new Bitmap(a.Width,a.Height,PixelFormat.Format24bppRgb))
  using(var g=Graphics.FromImage(bmp)){
   using(var src=new Bitmap(opt.Wallpaper())){
    float s=Math.Max((float)a.Width/src.Width,(float)a.Height/src.Height);
    g.InterpolationMode=InterpolationMode.HighQualityBicubic;
    g.DrawImage(src,(a.Width-src.Width*s)/2,(a.Height-src.Height*s)/2,src.Width*s,src.Height*s);
   }
   for(int i=0;i<8;i++)using(var d=new Dock(i))using(var picture=d.Render()){
    g.DrawImageUnscaled(picture,d.Left,d.Top);
   }
   bmp.Save(file+".png",ImageFormat.Png);
   using(var smaller=new Bitmap(bmp,1536,960))smaller.Save(file+"-view.png",ImageFormat.Png);
   File.WriteAllText(home+"metrics.txt","taskbar "+BarState.Get()+" CPU "+cpu+" gpu "+gpu+" mem "+mem.load+" icons "+cache.Count+" city-offline "+(city==""));
  }
 }
}
