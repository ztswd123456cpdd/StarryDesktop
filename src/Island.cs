using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Linq;

[ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IVolumePort{void Activate(ref Guid id,int cls,IntPtr param,[MarshalAs(UnmanagedType.Interface)]out ISpeakerVolume unit);}
[ComImport,Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface ISpeakerVolume{
 void RegisterControlChangeNotify();void UnregisterControlChangeNotify();void GetChannelCount();void SetMasterVolumeLevel();void SetMasterVolumeLevelScalar(float level,IntPtr context);
 void GetMasterVolumeLevel();void GetMasterVolumeLevelScalar(out float x);
 void SetChannelVolumeLevel();void SetChannelVolumeLevelScalar();void GetChannelVolumeLevel();void GetChannelVolumeLevelScalar();void SetMute([MarshalAs(UnmanagedType.Bool)]bool mute,IntPtr context);void GetMute([MarshalAs(UnmanagedType.Bool)]out bool mute);
}
partial class Dock{
 static string message="",sign="";
 static long until;
 static float expand=0;
 static int currentVolume=-2;
 static ISpeakerVolume output;
 static PowerLineStatus powerState;
 static void Notice(string text,string symbol,int seconds){message=text;sign=symbol;until=watch.ElapsedMilliseconds+seconds*1000;}
 static void CloseAudio(){if(output!=null){Marshal.ReleaseComObject(output);output=null;}}
 static int SpeakerLevel(){
  try{
   if(output==null){
    var list=(IEndpointList)new EndpointList();IEndpoint endpoint=null;
    try{list.GetDefaultAudioEndpoint(0,1,out endpoint);Guid id=typeof(ISpeakerVolume).GUID;((IVolumePort)endpoint).Activate(ref id,23,IntPtr.Zero,out output);}
    finally{if(endpoint!=null)Marshal.ReleaseComObject(endpoint);Marshal.ReleaseComObject(list);}
   }
   bool mute;float x;output.GetMute(out mute);output.GetMasterVolumeLevelScalar(out x);
   return mute?-1:(int)Math.Round(x*100);
  }catch{CloseAudio();return -2;}
 }
 static string lastTrack="";
 static long checkAt;static bool expanded;static string prior="";
 static volatile bool incoming;
 FileSystemWatcher observer;
 void Downloads(){
  if(observer!=null){observer.Dispose();observer=null;}
  var downloads=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads");
  if(!opt.downloads||!Directory.Exists(downloads))return;
  try{
   observer=new FileSystemWatcher(downloads);observer.IncludeSubdirectories=false;observer.NotifyFilter=NotifyFilters.FileName;
   observer.Renamed+=delegate(object sender,RenamedEventArgs e){
    string old=Path.GetExtension(e.OldName).ToLowerInvariant(),next=Path.GetExtension(e.Name).ToLowerInvariant();
    var tmp=new[]{".part",".crdownload",".download",".partial"};
    if(tmp.Contains(old)&&!tmp.Contains(next))incoming=true;
   };
   observer.EnableRaisingEvents=true;
  }catch(Exception e){Log(e);}
 }
 Timer events;
 void IslandEvents(object sender,EventArgs e){
  if(!Visible)return;
  long now=watch.ElapsedMilliseconds;
  if(now>checkAt){
   checkAt=now+(quiet||covered?2000:375);
   if(opt.island){
    var power=SystemInformation.PowerStatus.PowerLineStatus;
    if(power!=powerState){powerState=power;Notice(power==PowerLineStatus.Online?"已连接电源":"正在使用电池","\uE945",4);}
    if(!covered&&!quiet){
     int vol=SpeakerLevel();
     if(vol>=-1&&currentVolume!=-2&&currentVolume!=vol)Notice(vol<0?"已静音":"音量   "+vol+"%",vol<0?"\uE74F":"\uE767",2);
     currentVolume=vol;
    }
    if(incoming){incoming=false;Notice("下载已完成","\uE896",4);}
    if(playing&&track!=lastTrack&&track.Length>0){lastTrack=track;Notice(track,"\uE8D6",5);}
   }
  }
  bool alert=opt.island&&now<until;
  bool wide=alert||focusing||paused||done||(opt.island&&playing&&track!="");
  float end=wide?1:0;
  bool motion=Math.Abs(end-expand)>.01f;
  if(motion){expand+=.27f*(end-expand);if(Math.Abs(end-expand)<.012f||quiet||covered)expand=end;}
  expanded=wide;
  string status=alert?message:wide?playing?track:"计时":"电量";
  if((motion||status!=prior)&&!moving)UpdateBar();
  prior=status;
  events.Interval=motion?24:covered||quiet?1200:200;
 }
 void StartupIsland(){
  powerState=SystemInformation.PowerStatus.PowerLineStatus;
  events=new Timer(){Interval=290};events.Tick+=IslandEvents;events.Start();
 }
 void DrawIsland(Graphics g){
  float width=144+expand*218,hh=39+expand*18,xx=(w-width)/2;
  var back=PaintKit.Shape(xx+1,1,width-2,hh-2,hh/2-1);
  using(back)using(var b=new LinearGradientBrush(new Point(0,0),new Point(0,(int)hh),Color.FromArgb(246,13,22,35),Color.FromArgb(253,2,6,13)))
  using(var pen=new Pen(A(72),1)){g.FillPath(b,back);g.DrawPath(pen,back);}
  bool alert=opt.island&&watch.ElapsedMilliseconds<until;
  if(expand<.55f||(!alert&&!expanded&&!focusing&&!paused&&!done)){
   var state=g.Save();g.TranslateTransform((w-144)/2,(hh-39)/2);
   Island(g);g.Restore(state);return;
  }
  string text=alert?message:done?"专注结束，休息一下":paused?"已暂停":focusing?"专注中":track;
  string sym=alert?sign:done?"\uE73E":paused?"\uE768":focusing?"\uE916":"\uE8D6";
  bool volume=alert&&(sign=="\uE767"||sign=="\uE74F");
  float mid=hh/2;
  Dot(g,xx+32,mid,16,A(27));I(g,sym,xx+32,mid,16,sky);
  if(volume){
   T(g,text,xx+58,mid-15,99,29,13,white,true);
   R(g,A(46),xx+152,mid-3,width-178,6,3);R(g,sky,xx+152,mid-3,(width-178)*Math.Max(0,currentVolume)/100,6,3);
  }else if(!alert&&(focusing||paused)){
   TimeSpan left=paused?remain:finish-DateTime.Now;
   T(g,text,xx+58,mid-16,81,31,14,white,true);
   S(g,left.ToString(@"mm\:ss"),xx+width-89,mid-17,72,32,20,mint,true,true);
   R(g,A(42),xx+128,mid-2,width-230,4,2);R(g,mint,xx+128,mid-2,(float)((width-230)*(1-Math.Max(0,left.TotalSeconds)/1500)),4,2);
  }else{
   bool music=sym=="\uE8D6";
   T(g,text,xx+55,mid-(music?21:15),width-112,music?24:30,13,white,true);
   if(music){T(g,artist.Length==0?"正在播放":artist,xx+55,mid+1,width-112,19,11,dim);
    for(int j=0;j<6;j++){float a=4+levels[levels.Length-1-j]*23;R(g,mint,xx+width-48+j*4,mid-a*.5f,2,a,1);}
   }else Dot(g,xx+width-30,mid,3,mint);
  }
 }
}
