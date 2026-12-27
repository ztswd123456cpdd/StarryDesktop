using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Globalization;
using System.Net.NetworkInformation;

partial class Dock{
 const int lead=86,trail=442;
 const int StartKey=100,TaskKey=101,TrayKey=102,LanguageKey=103,NetKey=104,BlueKey=105,VolumeKey=106,LightKey=107,CellKey=108,ClockKey=109,BellKey=110,PowerKey=111,DeskKey=112;
 static readonly int[] stops={0,29,68,110,153,195,237,281,350,383,423,442};
 static readonly string[] systemLabels={
  "开始 · 右键打开系统工具","任务视图 · 右键窗口总览","系统托盘 · 右键更多选项","切换输入法 · 右键语言设置",
  "网络 · 右键快速设置","蓝牙 · 设备和开关","音量与快捷控制 · 滚轮调节，中键静音","亮度 · 滚轮调节","电池与电源模式","日历与通知","通知中心","电源 · 锁屏、睡眠、重启、关机","显示桌面"};
 int SystemHit(float x){
  if(x>=3&&x<lead+3)return x<46?StartKey:TaskKey;
  float rel=x-(w-trail);
  if(rel>=0&&rel<trail)for(int i=1;i<stops.Length;i++)if(rel<stops[i])return TrayKey+i-1;
  return -1;
 }
 float SystemX(int k){
  if(k==StartKey)return 26;if(k==TaskKey)return 67;
  int n=k-TrayKey;return w-trail+(stops[n]+stops[n+1])*.5f;
 }
 int ScreenX(int k){return Left+(int)(SystemX(k)*z);}
 int PanelEdge{get{return Top+(int)(24*z);}}
 static string LevelCaption(int v){return v<0?"—":v+"%";}
 string linkMode="检测中",language="中";
 int battery=-1;bool plugged;
 [DllImport("user32.dll")]static extern IntPtr GetKeyboardLayout(uint thread);
 [DllImport("imm32.dll")]static extern IntPtr ImmGetDefaultIMEWnd(IntPtr hwnd);
 static string ChineseMode(IntPtr foreground){
  IntPtr ime=ImmGetDefaultIMEWnd(foreground),mode,opened;
  if(ime!=IntPtr.Zero&&SendMessageTimeoutW(ime,0x283,(IntPtr)5,IntPtr.Zero,2,24,out opened)!=IntPtr.Zero&&opened!=IntPtr.Zero
    &&SendMessageTimeoutW(ime,0x283,(IntPtr)1,IntPtr.Zero,2,24,out mode)!=IntPtr.Zero){
    return (mode.ToInt64()&1)==0?"英":"中";
  }
  return "中";
 }
 string Language(){
  try{
   int pid;uint thread=GetWindowThreadProcessId(GetForegroundWindow(),out pid);if(pid==self)return language;
   int code=(int)(GetKeyboardLayout(thread).ToInt64()&0xffff);string name=CultureInfo.GetCultureInfo(code).TwoLetterISOLanguageName;
   if(name=="zh")return ChineseMode(GetForegroundWindow());if(name=="ja")return "日";if(name=="ko")return "韩";return name.ToUpperInvariant();
  }catch{return "键";}
 }
 static string LinkState(){
  try{
   bool cable=false;
   foreach(var adapter in NetworkInterface.GetAllNetworkInterfaces()){
    if(adapter.OperationalStatus!=OperationalStatus.Up)continue;
    if(adapter.NetworkInterfaceType==NetworkInterfaceType.Wireless80211)return "Wi-Fi";
    if(adapter.NetworkInterfaceType==NetworkInterfaceType.Ethernet&&adapter.GetIPProperties().GatewayAddresses.Count>0)cable=true;
   }
   return cable?"有线":"离线";
  }catch{return "网络";}
 }
 long ribbonStamp=-1;
 bool statusPending;
 async void ReadIndicators(bool network){
  if(statusPending||IsDisposed||Disposing)return;
  statusPending=true;
  try{
   var front=GetForegroundWindow();
   var info=await System.Threading.Tasks.Task.Run(()=>new {lang=Language(),link=network?LinkState():null});
   if(IsDisposed||Disposing)return;
   bool changed=false;
   if(front==GetForegroundWindow()&&info.lang!=language){language=info.lang;changed=true;}
   if(info.link!=null&&info.link!=linkMode){linkMode=info.link;changed=true;}
   if(changed&&ready&&!sleeping)UpdateBar();
  }catch(Exception ex){Log(ex);}
  finally{statusPending=false;}
 }
 void ReadRibbon(bool first){
  if(first||tick%(sleeping?10:2)==0||SlidersOpen)ReadLevels();
  ReadIndicators(first||tick%12==0);
  var power=SystemInformation.PowerStatus;var level=power.BatteryLifePercent;
  var current=level<0||level>1?-1:(int)Math.Round(level*100);
  var ac=power.PowerLineStatus==PowerLineStatus.Online;var time=DateTime.Now.Ticks/TimeSpan.TicksPerMinute;
  bool change=first||battery!=current||plugged!=ac||ribbonStamp!=time;
  plugged=ac;battery=current;ribbonStamp=time;
  if(change&&ready&&!sleeping)UpdateBar();
 }
 void Separator(Graphics g,float x){Line(g,x,18,x,56,A(68));}
 void SystemGlyph(Graphics g,int code,string glyph,string caption,Color ink,float size=19){
  float x=SystemX(code);
  if(zoom==code)R(g,A(33),x-18,10,36,54,11);
  I(g,glyph,x,caption==""?37:29,size,ink);
  if(caption!="")T(g,caption,x-21,42,42,17,10.5f,light,false,true);
 }
 void Ribbon(Graphics g){
  float x=SystemX(StartKey);
  if(zoom==StartKey)R(g,A(33),x-19,10,38,54,12);
  for(int n=0;n<4;n++)R(g,n<2?Color.FromArgb(144,212,255):Color.FromArgb(81,170,250),x-12+n%2*13,25+n/2*13,11,11,1.3f);
  SystemGlyph(g,TaskKey,"\uE7C4","",white,23);
  Separator(g,lead+2);Separator(g,w-trail-2);
  SystemGlyph(g,TrayKey,"\uE70E","",light,14);
  x=SystemX(LanguageKey);if(zoom==LanguageKey)R(g,A(33),x-15,14,30,46,9);
  T(g,language,x-18,16,36,25,15,white,true,true);T(g,"输入法",x-20,42,40,17,10,light,false,true);
  SystemGlyph(g,NetKey,linkMode=="有线"?"\uE839":linkMode=="离线"?"\uE774":"\uE701",linkMode,white,18);
  SystemGlyph(g,BlueKey,"\uE702",bluetoothState=="开"||bluetoothState=="关"?"蓝牙"+bluetoothState:"蓝牙",bluetoothState=="开"?Color.FromArgb(115,201,255):dim,19);
  int sound=audioLevel.Preview(barVolume),lightLevel=panelLevel.Preview(barLight);
  bool muted=audioLevel.Muted(barMuted);
  SystemGlyph(g,VolumeKey,muted||sound==0?"\uE74F":sound>65?"\uE995":sound>33?"\uE994":"\uE993",muted?"静音":LevelCaption(sound),muted?dim:white);
  SystemGlyph(g,LightKey,"\uE706",LevelCaption(lightLevel),Color.FromArgb(255,222,165),20);
  x=SystemX(CellKey);if(zoom==CellKey)R(g,A(33),x-20,10,40,54,11);
  using(var path=PaintKit.Shape(x-11,23,21,12,3))using(var p=new Pen(white,1.25f))g.DrawPath(p,path);
  R(g,white,x+11.6f,26,1.8f,6,.8f);
  if(battery>0)R(g,battery<16&&!plugged?Color.Salmon:plugged?mint:white,x-9,25,17*battery/100f,8,1.2f);
  if(plugged){Line(g,x+1,24,x-3,29,dark,1.4f);Line(g,x-3,29,x+2,29,dark,1.4f);Line(g,x+2,29,x-1,34,dark,1.4f);}
  T(g,battery<0?"电源":LevelCaption(battery),x-21,42,42,17,10.5f,light,false,true);
  x=SystemX(ClockKey);if(zoom==ClockKey)R(g,A(33),x-33,10,66,54,11);
  var tm=DateTime.Now;S(g,tm.ToString("HH:mm"),x-34,15,68,24,16,white,true,true);T(g,tm.ToString("M/d ddd",zh),x-37,40,74,17,10.3f,light,false,true);
  SystemGlyph(g,BellKey,"\uEA8F","",white,18);
  x=SystemX(PowerKey);if(zoom==PowerKey)R(g,A(33),x-18,10,36,54,11);
  using(var pen=new Pen(zoom==PowerKey?Color.FromArgb(255,168,161):white,2){StartCap=LineCap.Round,EndCap=LineCap.Round}){
   g.DrawArc(pen,x-8.5f,21,17,17,-54,288);g.DrawLine(pen,x,19,x,28);
  }
  T(g,"电源",x-19,42,38,17,10.5f,light,false,true);
  x=SystemX(DeskKey);R(g,A(zoom==DeskKey?210:92),x-1,21,2,32,1);
 }
 ToolTip dockTip;string tipText="";long tipDue;
 void HideTip(){tipDue=0;tipText="";if(dockTip!=null&&IsHandleCreated)dockTip.Hide(this);}
 void QueueTip(int index){
  HideTip();if(index<0)return;
  if(index>=StartKey&&index<=DeskKey)tipText=systemLabels[index-StartKey];
  else if(index>=0&&index<apps.Length){
   var key=apps[index];
   if(key=="设置")tipText="Windows 设置 · 右键星夜控制中心";
   else if(key=="工作台")tipText="聚焦搜索 · "+hk;
   else if(key!="桌面"&&key!="下载"&&Group(key).Count==0)tipText=key;
  }
  if(index==LanguageKey)tipText=KeyboardName()+" · 点击切换输入法";
  if(index==BlueKey)tipText="蓝牙 · "+bluetoothState+" · 设备和开关";
  if(tipText!="")tipDue=watch.ElapsedMilliseconds+360;
 }
 void CheckTip(){
  if(tipDue==0||watch.ElapsedMilliseconds<tipDue)return;tipDue=0;
  if(sleeping||moving||down||zoom<0||Held()||SlidersOpen||!Bounds.Contains(Cursor.Position))return;
  if(dockTip==null)dockTip=new ToolTip{ShowAlways=true,UseAnimation=false,UseFading=false};
  var point=PointToClient(Cursor.Position);dockTip.Show(tipText,this,Math.Max(0,point.X-70),-(int)(15*z),2400);
 }
 static void Settings(string path){PaintKit.Launch("ms-settings:"+path);}
 void SystemClick(int code,MouseButtons button){
  HideTip();DismissFlyout();bool right=button==MouseButtons.Right;
  if(code!=VolumeKey&&code!=LightKey)CloseSliders();
  switch(code){
   case StartKey:if(right)SystemTools();else ShowStart();break;
   case TaskKey:if(right)Overview();else OSKey(0x09);break;
   case TrayKey:if(right)TrayMenu();else OpenTray();break;
   case LanguageKey:if(right)LanguageMenu();else OSKey(0x20);break;
   case BlueKey:if(right)BluetoothSettings();else BluetoothMenu();break;
   case NetKey:if(right)OSKey(0x41);else Connectivity();break;
   case VolumeKey:case LightKey:
    if(right){CloseSliders();Settings(code==VolumeKey?"sound":"display");}
    else if(code==VolumeKey&&button==MouseButtons.Middle)ToggleMute();
    else OpenSliders(code==LightKey,ScreenX(code),PanelEdge);
    break;
   case CellKey:if(right)PowerMenu();else Settings("powersleep");break;
   case ClockKey:if(right)Settings("dateandtime");else CalendarMenu();break;
   case BellKey:if(right)Settings("notifications");else OSKey(0x4e);break;
   case PowerKey:if(right)Settings("powersleep");else PowerMenu();break;
   case DeskKey:DesktopToggle();break;
  }
 }
 void Roll(int i,int delta){
  if(i==VolumeKey||i==LightKey){HideTip();AdjustSlider(i==LightKey,Math.Sign(delta)*(i==LightKey?5:2));return;}
  if(i==TaskKey){VirtualDesktop(delta>0);return;}
  Cycle(i,delta);
 }
}
