using System;
using System.Runtime.InteropServices;
using System.Drawing;
using System.Windows.Forms;
using System.Drawing.Drawing2D;

[ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]class EndpointList{}
[ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IEndpointList{
 void EnumAudioEndpoints();void GetDefaultAudioEndpoint(int flow,int role,out IEndpoint endpoint);
}
[ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IEndpoint{void Activate(ref Guid id,int cls,IntPtr param,[MarshalAs(UnmanagedType.Interface)]out ILevel meter);}
[ComImport,Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface ILevel{void GetPeakValue(out float amount);}
partial class Dock{
 static ILevel meter;static float[] levels=new float[112];
 Timer peaks;long skipUntil;
 static void ResetMeter(){if(meter!=null){Marshal.ReleaseComObject(meter);meter=null;}}
 void LevelEvent(object sender,EventArgs a){
  if(!playing){ResetMeter();peaks.Stop();Array.Clear(levels,0,levels.Length);UpdateBar();return;}
  if(skipUntil>DateTime.UtcNow.Ticks)return;
  try{
   if(meter==null){
    var list=(IEndpointList)new EndpointList();IEndpoint endpoint=null;
    try{list.GetDefaultAudioEndpoint(0,1,out endpoint);Guid id=typeof(ILevel).GUID;endpoint.Activate(ref id,23,IntPtr.Zero,out meter);}
    finally{if(endpoint!=null)Marshal.ReleaseComObject(endpoint);Marshal.ReleaseComObject(list);}
   }
   float peak;meter.GetPeakValue(out peak);
   Array.Copy(levels,1,levels,0,levels.Length-1);levels[levels.Length-1]=Math.Min(1,Math.Max(0,peak));UpdateBar();
  }catch{ResetMeter();skipUntil=DateTime.UtcNow.AddSeconds(10).Ticks;}
 }
 void LevelLine(Graphics g){
  for(int i=0;i<levels.Length;i++){
   float t=i/(float)(levels.Length-1);
   float val=(float)Math.Sqrt(levels[i]);float amount=2.5f+18*val;
   float x=w/2-222+4*i;var c=Color.FromArgb((int)(98+115*Math.Sin(t*Math.PI)),(int)(130+88*t),194,245);
   Line(g,x,20,x,20-amount,c,1.5f);
  }
 }
}
