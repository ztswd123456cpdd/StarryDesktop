using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

partial class Dock {
 // Show the pending target immediately, then reconcile with hardware. Only a slider
 // gesture, a wheel event or the mute button can enqueue a write.
 int barVolume=-1, barLight=-1;
 bool barMuted;
 sealed class LevelDevice {
  public bool busy;
  public int? next, writing, accepted;
  public bool? nextMute, writingMute;
  public int Preview(int actual){return next??writing??accepted??actual;}
  public bool Muted(bool actual){return nextMute??writingMute??actual;}
 }
 readonly LevelDevice audioLevel=new LevelDevice(), panelLevel=new LevelDevice();
 SystemLevels levelsWindow;
 bool SlidersOpen{get{return levelsWindow!=null&&!levelsWindow.IsDisposed&&levelsWindow.Visible;}}
 long ignoreSliderUntil;
 bool ignoreBrightness;

 static int LimitPercent(int value){return Math.Max(0,Math.Min(100,value));}
 // Create an independent Core Audio endpoint on the worker. The existing
 // island owns its own RCW on the UI thread and may release it at any time.
 static int EndpointLevel(int? value,bool? mute,out bool muted){
  IEndpointList enumeration=null;IEndpoint endpoint=null;ISpeakerVolume unit=null;
  try{
   enumeration=(IEndpointList)new EndpointList();
   enumeration.GetDefaultAudioEndpoint(0,1,out endpoint);
   Guid iid=typeof(ISpeakerVolume).GUID;
   ((IVolumePort)endpoint).Activate(ref iid,23,IntPtr.Zero,out unit);
   if(value.HasValue)unit.SetMasterVolumeLevelScalar(LimitPercent(value.Value)/100f,IntPtr.Zero);
   if(mute.HasValue)unit.SetMute(mute.Value,IntPtr.Zero);
   float actual;unit.GetMasterVolumeLevelScalar(out actual);unit.GetMute(out muted);
   return LimitPercent((int)Math.Round(actual*100));
  }finally{
   if(unit!=null)Marshal.ReleaseComObject(unit);
   if(endpoint!=null)Marshal.ReleaseComObject(endpoint);
   if(enumeration!=null)Marshal.ReleaseComObject(enumeration);
  }
 }
 static int ReadPanel(string match,out string instance,out byte[] steps){
  instance="";steps=null;
  using(var query=new ManagementObjectSearcher(@"root\WMI","SELECT InstanceName, CurrentBrightness, Level FROM WmiMonitorBrightness WHERE Active=True")){
   query.Options.Timeout=TimeSpan.FromSeconds(2);
   using(var entries=query.Get())foreach(ManagementObject row in entries)using(row){
    string name=Convert.ToString(row["InstanceName"]);
    if(name.Length==0||row["CurrentBrightness"]==null||(match!=""&&!String.Equals(name,match,StringComparison.OrdinalIgnoreCase)))continue;
    instance=name;steps=row["Level"] as byte[];
    return LimitPercent(Convert.ToInt32(row["CurrentBrightness"]));
   }
  }
  return -1;
 }
 // Accessed only by the single brightness worker. A successful write is a
 // target, not a measurement. Verify the settled level after the last write.
 string panelName="";
 byte[] panelSteps;
 long panelExpires;
 int panelTarget=-1;
 int MonitorLevel(int? value){
  if(!value.HasValue||panelTarget<0||watch.ElapsedMilliseconds>=panelExpires){
   panelTarget=ReadPanel("",out panelName,out panelSteps);
   panelExpires=watch.ElapsedMilliseconds+3000;
  }
  int actual=panelTarget;
  if(!value.HasValue||actual<0)return actual;
  string instance=panelName;byte[] steps=panelSteps;
  int requested=LimitPercent(value.Value),target=requested;
  if(steps!=null&&steps.Length!=0){
   // A small wheel movement must still reach the next supported hardware step.
   var allowed=steps.Select(x=>(int)x).Where(x=>x<=100);
   target=allowed.OrderBy(v=>Math.Abs(v-requested)).DefaultIfEmpty(actual).First();
   if(target==actual&&requested>actual)target=allowed.Where(v=>v>actual).DefaultIfEmpty(actual).Min();
   if(target==actual&&requested<actual)target=allowed.Where(v=>v<actual).DefaultIfEmpty(actual).Max();
  }
  if(target==actual)return actual;
  bool changed=false;
  using(var query=new ManagementObjectSearcher(@"root\WMI","SELECT * FROM WmiMonitorBrightnessMethods WHERE Active=True")){
   query.Options.Timeout=TimeSpan.FromSeconds(2);
   using(var entries=query.Get())foreach(ManagementObject device in entries)using(device){
    if(!String.Equals(instance,Convert.ToString(device["InstanceName"]),StringComparison.OrdinalIgnoreCase))continue;
    using(var args=device.GetMethodParameters("WmiSetBrightness")){
     args["Timeout"]=(uint)0;args["Brightness"]=(byte)target;
     using(var reply=device.InvokeMethod("WmiSetBrightness",args,new InvokeMethodOptions{Timeout=TimeSpan.FromSeconds(2)}))
      changed=reply!=null&&reply["ReturnValue"]!=null&&Convert.ToUInt32(reply["ReturnValue"])==0;
    }
    break;
   }
  }
  if(!changed){panelExpires=0;return -1;}
  panelTarget=target;
  return target;
 }
 System.Windows.Forms.Timer levelFrame,verifyPanel;
 void DrawLevelsSoon(){
  SyncSliders();
  if(sleeping||!ready||IsDisposed||Disposing)return;
  if(levelFrame==null){
   levelFrame=new System.Windows.Forms.Timer{Interval=17};
   levelFrame.Tick+=delegate{levelFrame.Stop();if(!IsDisposed&&!sleeping)UpdateBar();};
  }
  levelFrame.Start();
 }
 void CheckBrightnessSoon(){
  if(verifyPanel==null){
   verifyPanel=new System.Windows.Forms.Timer{Interval=125};
   verifyPanel.Tick+=delegate{verifyPanel.Stop();PollLevel(true);};
  }
  verifyPanel.Stop();verifyPanel.Start();
 }
 void StopLevels(){
  if(levelFrame!=null)levelFrame.Dispose();
  if(verifyPanel!=null)verifyPanel.Dispose();
 }
 // One worker per device at most. While dragging, keep only the newest
 // requested position and never apply responses to a slider as input.
 void PollLevel(bool bright){
  var device=bright?panelLevel:audioLevel;
  if(device.busy||IsDisposed||Disposing||!IsHandleCreated)return;
  if(bright&&verifyPanel!=null&&verifyPanel.Enabled){
   if(!device.next.HasValue)return;
   verifyPanel.Stop();
  }
  device.busy=true;
  int? target=device.writing=device.next;
  bool? mute=device.writingMute=device.nextMute;
  device.next=null;device.nextMute=null;
  ThreadPool.QueueUserWorkItem(delegate{
   int result=-1;bool muted=false;
   try{result=bright?MonitorLevel(target):EndpointLevel(target,mute,out muted);}catch{if(bright)panelExpires=0;result=-1;}
   try{BeginInvoke((Action)delegate{
    if(IsDisposed||Disposing)return;
    int before=device.Preview(bright?barLight:barVolume);
    bool wasMuted=device.Muted(barMuted);
    device.busy=false;device.writing=null;device.writingMute=null;
    if(bright){
     if(target.HasValue&&result>=0){
      device.accepted=result;
      if(!device.next.HasValue)CheckBrightnessSoon();
     }else{barLight=result;device.accepted=null;}
    }else{barVolume=result;barMuted=muted;}
    if(result<0){
     device.next=null;device.nextMute=null;
     if(target.HasValue||mute.HasValue)Flash(bright?"亮度调节未完成，请检查显示设置":"音量调节未完成，请检查声音设置");
    }else if(device.next.HasValue||device.nextMute.HasValue)PollLevel(bright);
    if(before!=device.Preview(bright?barLight:barVolume)||(!bright&&wasMuted!=device.Muted(barMuted)))DrawLevelsSoon();
   });}catch(InvalidOperationException){}
  });
 }
 void ReadLevels(){PollLevel(false);PollLevel(true);}
 void SyncSliders(){
  if(levelsWindow!=null&&!levelsWindow.IsDisposed)levelsWindow.Sync();
 }
 void RequestLevel(bool bright,int value){
  if((bright?barLight:barVolume)<0)return;
  var channel=bright?panelLevel:audioLevel;
  channel.next=LimitPercent(value);
  if(!bright&&value>0&&channel.Muted(barMuted))channel.nextMute=false;
  PollLevel(bright);DrawLevelsSoon();
 }
 void AdjustSlider(bool forBrightness,int delta){
  if(delta==0)return;
  var channel=forBrightness?panelLevel:audioLevel;
  int value=channel.Preview(forBrightness?barLight:barVolume);
  if(value<0){PollLevel(forBrightness);return;}
  RequestLevel(forBrightness,value+delta);
 }
 void ToggleMute(){
  if(barVolume<0){PollLevel(false);return;}
  audioLevel.nextMute=!audioLevel.Muted(barMuted);PollLevel(false);DrawLevelsSoon();
 }
 void CloseSliders(){
  if(levelsWindow!=null&&!levelsWindow.IsDisposed)levelsWindow.Close();
  levelsWindow=null;
 }
 void OpenHub(){
  if(SlidersOpen){CloseSliders();return;}
  OpenSliders(false,ScreenX(VolumeKey),PanelEdge);
 }
 void OpenSliders(bool forBrightness,int centerX,int anchorY){
  if(!SlidersOpen&&ignoreBrightness==forBrightness&&watch.ElapsedMilliseconds<ignoreSliderUntil){
   ignoreSliderUntil=0;return;
  }
  ignoreSliderUntil=0;
  if(levelsWindow!=null&&!levelsWindow.IsDisposed){
   if(levelsWindow.bright==forBrightness){CloseSliders();return;}
   CloseSliders();
  }
  DismissFlyout();
  var win=new SystemLevels(this,forBrightness);levelsWindow=win;
  var bounds=Screen.FromPoint(new Point(centerX,anchorY)).Bounds;
  int pad=win.D(9);
  win.Location=new Point(
   Math.Max(bounds.Left+pad,Math.Min(centerX-win.Width/2,bounds.Right-pad-win.Width)),
   Math.Max(bounds.Top+pad,Math.Min(anchorY-pad-win.Height,bounds.Bottom-pad-win.Height)));
  win.FormClosed+=delegate{if(levelsWindow==win)levelsWindow=null;};
  win.Show();win.Activate();ReadLevels();
 }
 sealed class SystemLevels:DarkForm{
  readonly Dock parent;
  public readonly bool bright;
  readonly LevelTrack sound,screen;
  readonly Button mute;Button wifi,blue;
  async void ReadRadios(){
   try{
    var state=await System.Threading.Tasks.Task.Run(()=>WifiStatus());
    if(!IsDisposed){wifi.Text=state==""?"Wi-Fi 设置":"Wi-Fi   "+state;wifi.Tag=state;}
   }catch{if(!IsDisposed)wifi.Text="Wi-Fi 设置";}
  }
  readonly Label volumeValue,screenValue;
  public SystemLevels(Dock owner,bool requested):base("快捷控制",372,397){
   parent=owner;bright=requested;
   LabelAt("输出音量",24,46,96,30);
   mute=Btn("静音",124,45,82,30,owner.ToggleMute);
   volumeValue=LabelAt("",213,46,135,30);
   volumeValue.TextAlign=ContentAlignment.MiddleRight;
   sound=new LevelTrack(owner,false,scale);Add(sound,19,79,334,32);
   LabelAt("屏幕亮度",24,121,140,30);
   screenValue=LabelAt("",171,121,177,30);screenValue.TextAlign=ContentAlignment.MiddleRight;
   screen=new LevelTrack(owner,true,scale);Add(screen,19,154,334,32);
   Btn("音频输出与应用音量   ›",19,195,334,36,delegate{Close();parent.OpenMixer();});
   wifi=Btn("Wi-Fi",19,242,105,36,delegate{
    var value=wifi.Tag as string;Close();
    if(String.IsNullOrEmpty(value))Settings("network-wifi");else parent.ChangeWifi(value=="关");
   });
   blue=Btn("蓝牙",133,242,106,36,delegate{
    Close();if(parent.oneBluetooth&&(parent.bluetoothState=="开"||parent.bluetoothState=="关"))parent.ChangeBluetooth(parent.bluetoothState=="关");else BluetoothSettings();
   });
   Btn("电源",247,242,106,36,delegate{Close();parent.PowerMenu();});
   Btn("可用网络",19,287,105,36,delegate{Close();PaintKit.Launch("ms-availablenetworks:");});
   Btn("蓝牙设备",133,287,106,36,delegate{Close();parent.BluetoothMenu();});
   Btn("网络选项",247,287,106,36,delegate{Close();parent.Connectivity();});
   Btn("声音设置",19,345,105,35,()=>LaunchSettings("sound"));
   Btn("显示设置",133,345,106,35,()=>LaunchSettings("display"));
   Btn("系统设置",247,345,106,35,()=>LaunchSettings(""));
   Sync();Shown+=delegate{(bright?screen:sound).Focus();if(!testing)ReadRadios();};
   Deactivate+=delegate{
    if(IsDisposed||Disposing)return;
    if(parent.Bounds.Contains(Cursor.Position)&&Control.MouseButtons==MouseButtons.Left){
     parent.ignoreBrightness=bright;parent.ignoreSliderUntil=watch.ElapsedMilliseconds+450;
    }
    Close();
   };
  }
  void LaunchSettings(string page){Close();PaintKit.Launch("ms-settings:"+page);}
  public void Sync(){
   int v=parent.audioLevel.Preview(parent.barVolume),l=parent.panelLevel.Preview(parent.barLight);
   bool silent=parent.audioLevel.Muted(parent.barMuted);
   blue.Text=parent.bluetoothState=="开"||parent.bluetoothState=="关"?"蓝牙   "+parent.bluetoothState:"蓝牙设置";
   sound.ShowValue(v,silent);screen.ShowValue(l,false);
   mute.Enabled=v>=0;mute.Text=silent?"取消静音":"静音";
   volumeValue.Text=v<0?"暂无音频设备":(silent?"已静音  ":"")+v+"%";
   screenValue.Text=l<0?"此屏幕暂不支持":l+"%";
   volumeValue.ForeColor=v<0||silent?dim:sky;screenValue.ForeColor=l<0?dim:sky;
  }
 }
 sealed class LevelTrack:Control{
  readonly Dock owner;readonly bool bright;readonly float scale;
  int percent=-1;bool silent,drag;
  public Action<int> External;
  public bool Sliding{get{return drag;}}
  public int Value{get{return percent;}}
  void Request(int value){
   if(External==null){owner.RequestLevel(bright,value);return;}
   value=LimitPercent(value);ShowValue(value,silent);External(value);
  }
  void Adjust(int delta){if(External==null)owner.AdjustSlider(bright,delta);else Request(percent+delta);}
  public LevelTrack(Dock host,bool isLight,float unit){
   owner=host;bright=isLight;scale=unit;
   SetStyle(ControlStyles.UserPaint|ControlStyles.Selectable|ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint,true);
   TabStop=true;Cursor=Cursors.Hand;
   AccessibleRole=AccessibleRole.Slider;AccessibleName=bright?"屏幕亮度":"输出音量";
  }
  public void ShowValue(int value,bool muted){
   Enabled=value>=0;
   if(value==percent&&silent==muted)return;
   percent=value;silent=muted;AccessibleDescription=value<0?"设备不可用":value+"%";Invalidate();
  }
  float MarginX{get{return 11*scale;}}
  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;g.Clear(dark);g.SmoothingMode=SmoothingMode.AntiAlias;
   float x=MarginX,y=Height*.5f,width=Width-2*x;
   var accent=silent?dim:bright?Color.FromArgb(255,210,145):sky;
   Line(g,x,y,x+width,y,Enabled?sel:deep,6*scale);
   if(!Enabled)return;
   float end=x+width*percent/100f;
   if(percent>0)Line(g,x,y,end,y,accent,6*scale);
   if(Focused||drag)Dot(g,end,y,10*scale,Color.FromArgb(60,accent));
   Dot(g,end,y,7*scale,white);
   Dot(g,end,y,4.5f*scale,accent);
  }
  void Slide(int x){
   int requested=LimitPercent((int)Math.Round(100d*(x-MarginX)/Math.Max(1,Width-2*MarginX)));
   if(requested!=percent)Request(requested);
  }
  protected override void OnMouseDown(MouseEventArgs e){
   if(!Enabled||e.Button!=MouseButtons.Left)return;
   Focus();drag=true;Capture=true;Slide(e.X);Invalidate();
  }
  protected override void OnMouseMove(MouseEventArgs e){if(drag&&Capture&&e.Button==MouseButtons.Left)Slide(e.X);}
  protected override void OnMouseUp(MouseEventArgs e){if(drag&&e.Button==MouseButtons.Left)Slide(e.X);drag=false;Capture=false;Invalidate();}
  protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture)drag=false;base.OnMouseCaptureChanged(e);}
  protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
  protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
  protected override void OnMouseWheel(MouseEventArgs e){Adjust(Math.Sign(e.Delta)*(bright?5:2));}
  protected override bool IsInputKey(Keys code){
   switch(code&Keys.KeyCode){case Keys.Left:case Keys.Right:case Keys.Up:case Keys.Down:case Keys.Home:case Keys.End:return true;}
   return base.IsInputKey(code);
  }
  protected override void OnKeyDown(KeyEventArgs e){
   switch(e.KeyCode){
    case Keys.Home:Request(0);break;
    case Keys.End:Request(100);break;
    case Keys.Left:case Keys.Down:Adjust(-1);break;
    case Keys.Right:case Keys.Up:Adjust(1);break;
    default:base.OnKeyDown(e);return;
   }
   e.SuppressKeyPress=true;
  }
 }
}
