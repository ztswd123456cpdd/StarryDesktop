using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

// Core Audio ABI. Only the default playback endpoint is inspected for sessions.
// The controls keep identifiers, never COM pointers or borrowed process handles.
partial class Dock{
 [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface RenderDevices{
  void Enumerate(int flow,int flags,out Outputs items);
  void Default(int flow,int role,out Output endpoint);
 }
 [ComImport,Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Outputs{void Count(out uint count);void At(uint i,out Output item);}
 [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Output{
  void Activate(ref Guid iid,int flags,IntPtr data,out SessionSource source);
  void Properties(uint mode,out OutputProperties store);
  void Id([MarshalAs(UnmanagedType.LPWStr)]out string id);
 }
 [StructLayout(LayoutKind.Sequential)]struct PropertyId{public Guid category;public int id;}
 [StructLayout(LayoutKind.Explicit,Size=24)]struct PropertyValue{
  [FieldOffset(0)]public ushort type;
  [FieldOffset(8)]public IntPtr text;
 }
 [DllImport("ole32.dll")]static extern int PropVariantClear(ref PropertyValue value);
 [ComImport,Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface OutputProperties{void Count();void At();void Value(ref PropertyId key,out PropertyValue value);}
 [ComImport,Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface SessionSource{void Control();void Volume();void Sessions(out PlaybackSessions items);}
 [ComImport,Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface PlaybackSessions{void Count(out int count);void At(int index,[MarshalAs(UnmanagedType.IUnknown)]out object session);}
 [ComImport,Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Playback{
  void State(out int state);void Name();void Rename();void Icon();void SetIcon();void Group();void Regroup();void Register();void Unregister();void Identity();
  void Instance([MarshalAs(UnmanagedType.LPWStr)]out string value);void Pid(out int value);
 }
 [ComImport,Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Gain{
  void Set(float scalar,ref Guid eventId);void Get(out float scalar);
  void Mute([MarshalAs(UnmanagedType.Bool)]bool mute,ref Guid eventId);void Muted([MarshalAs(UnmanagedType.Bool)]out bool mute);
 }
 [ComImport,Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")]class PolicyClient{}
 [ComImport,Guid("F8679F50-850A-41CF-9C72-430F290290C8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface DefaultOutput{
  void V0();void V1();void V2();void V3();void V4();void V5();void V6();void V7();void V8();void V9();
  void Choose([MarshalAs(UnmanagedType.LPWStr)]string id,int role);
 }
 sealed class OutputChoice{
  public string id,label;
  public override string ToString(){return label;}
 }
 sealed class StreamInfo{
  public string device,id,label;public bool muted;public int value;
 }
 sealed class MixerData{
  public string current,console;
  public List<OutputChoice> devices=new List<OutputChoice>();
  public List<StreamInfo> streams=new List<StreamInfo>();
 }
 static void ReleaseAudio(object instance){if(instance!=null&&Marshal.IsComObject(instance))Marshal.ReleaseComObject(instance);}
 static string SpeakerName(Output endpoint){
  OutputProperties info=null;var value=new PropertyValue();
  try{
   var key=new PropertyId{category=new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"),id=14};
   endpoint.Properties(0,out info);info.Value(ref key,out value);
   if(value.type==31)return Marshal.PtrToStringUni(value.text);
  }catch{}finally{PropVariantClear(ref value);ReleaseAudio(info);}
  return null;
 }
 static string RoleId(RenderDevices devices,int role){
  Output current=null;string id;
  try{devices.Default(0,role,out current);current.Id(out id);return id;}
  catch{return "";}finally{ReleaseAudio(current);}
 }
 static MixerData ReadMixer(){
  var data=new MixerData();RenderDevices api=null;Outputs all=null;
  try{
   api=(RenderDevices)new EndpointList();
   data.current=RoleId(api,1);data.console=RoleId(api,0);
   api.Enumerate(0,1,out all);uint count;all.Count(out count);
   for(uint n=0;n<count;n++){
    Output item=null;
    try{
     string id;all.At(n,out item);item.Id(out id);
     var label=SpeakerName(item);
     data.devices.Add(new OutputChoice{id=id,label=String.IsNullOrEmpty(label)?"音频设备 "+(n+1):label});
    }catch{}finally{ReleaseAudio(item);}
   }
   if(data.current!="")ReadStreams(api,data,null,null);
   return data;
  }finally{ReleaseAudio(all);ReleaseAudio(api);}
 }
 static void ReadStreams(RenderDevices api,MixerData data,StreamInfo target,int? change){
  Output output=null;SessionSource source=null;PlaybackSessions items=null;
  try{
   api.Default(0,1,out output);string id;output.Id(out id);
   if(id!=data.current||target!=null&&id!=target.device)throw new InvalidOperationException();
   var guid=typeof(SessionSource).GUID;output.Activate(ref guid,23,IntPtr.Zero,out source);
   source.Sessions(out items);int count;items.Count(out count);
   for(int j=0;j<count;j++){
    object instance=null;
    try{
     items.At(j,out instance);
     var session=(Playback)instance;var gain=(Gain)instance;
     int state;session.State(out state);if(state==2)continue;
     string unique;session.Instance(out unique);if(String.IsNullOrEmpty(unique))continue;
     if(target!=null&&unique!=target.id)continue;
     if(target!=null){
      if(testing)throw new InvalidOperationException();
      Guid sourceId=Guid.Empty;
      if(change.HasValue)gain.Set(LimitPercent(change.Value)/100f,ref sourceId);
      else gain.Mute(!target.muted,ref sourceId);
     }
     float scalar;bool muted;int pid;
     gain.Get(out scalar);gain.Muted(out muted);session.Pid(out pid);
     string exe=pid==0?"系统声音":Path.GetFileNameWithoutExtension(Binary(pid));
     if(String.IsNullOrEmpty(exe))exe="应用 "+pid;
     data.streams.Add(new StreamInfo{label=exe,device=id,id=unique,muted=muted,value=LimitPercent((int)Math.Round(100*scalar))});
    }catch{if(target!=null&&instance==null)continue;if(target!=null)throw;}
    finally{ReleaseAudio(instance);}
   }
  }finally{ReleaseAudio(items);ReleaseAudio(source);ReleaseAudio(output);}
 }
 static StreamInfo AdjustStream(StreamInfo target,int? value){
  if(testing)throw new InvalidOperationException();
  RenderDevices api=null;
  try{
   api=(RenderDevices)new EndpointList();var data=new MixerData{current=target.device};
   ReadStreams(api,data,target,value);return data.streams.Single();
  }finally{ReleaseAudio(api);}
 }
 static void ChooseOutput(OutputChoice item,string expected){
  if(testing||item==null)throw new InvalidOperationException();
  var data=ReadMixer();
  if(data.current!=expected||!data.devices.Any(d=>d.id==item.id))throw new InvalidOperationException();
  if(data.current==item.id)return;
  DefaultOutput config=null;RenderDevices api=null;
  try{
   api=(RenderDevices)new EndpointList();config=(DefaultOutput)new PolicyClient();
   // Preserve the separate communications device.
   config.Choose(item.id,0);config.Choose(item.id,1);
   if(RoleId(api,1)!=item.id||RoleId(api,0)!=item.id)throw new InvalidOperationException();
  }catch{
   if(config!=null&&api!=null)try{
    if(data.console!=""&&RoleId(api,0)==item.id)config.Choose(data.console,0);
    if(data.current!=""&&RoleId(api,1)==item.id)config.Choose(data.current,1);
   }catch{}
   throw;
  }finally{ReleaseAudio(config);ReleaseAudio(api);}
 }
 MixerPanel mixer;
 void OpenMixer(){
  if(mixer!=null&&!mixer.IsDisposed){mixer.Activate();return;}
  DismissFlyout();CloseSliders();mixer=new MixerPanel(this);
  var bounds=Screen.PrimaryScreen.Bounds;
  mixer.Location=new Point(Clamp(ScreenX(VolumeKey)-mixer.Width/2,bounds.Left+6,bounds.Right-mixer.Width-6),Clamp(PanelEdge-mixer.Height,bounds.Top+6,bounds.Bottom-mixer.Height-6));
  mixer.Show();mixer.Activate();
 }
 sealed class MixerPanel:DarkForm{
  readonly Dock parent;
  ComboBox devices;ListBox streams;Label status,info;LevelTrack slider;
  Button use,mute,reload;MixerData data;
  readonly Timer settle=new Timer{Interval=70};
  StreamInfo selected;
  bool working;
  public MixerPanel(Dock owner):base("音频输出与应用音量",465,442){
   parent=owner;
   devices=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat,DropDownWidth=D(500)};
   devices.DrawMode=DrawMode.OwnerDrawFixed;devices.ItemHeight=D(27);
   devices.DrawItem+=delegate(object sender,DrawItemEventArgs e){
    using(var fill=new SolidBrush((e.State&DrawItemState.Selected)!=0?sel:deep))e.Graphics.FillRectangle(fill,e.Bounds);
    if(e.Index>=0&&e.Index<devices.Items.Count)TextRenderer.DrawText(e.Graphics,devices.Items[e.Index].ToString(),Font,e.Bounds,white,TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine);
   };
   Add(devices,17,50,340,32);
   use=Btn("切换",365,48,82,35,ChangeDevice);
   info=LabelAt("当前输出设备上的应用",18,93,427,28);
   streams=List(18,127,429,150,30);
   streams.DrawItem+=delegate(object o,DrawItemEventArgs e){
    if(data==null||e.Index<0||e.Index>=streams.Items.Count)return;
    var row=(StreamInfo)streams.Items[e.Index];Row(e,row.label,row.muted?"已静音":row.value+"%");
   };
   streams.SelectedIndexChanged+=delegate{ShowGain();};
   mute=Btn("静音",18,291,97,32,delegate{Submit(null);});
   slider=new LevelTrack(parent,false,scale){AccessibleName="所选应用音量"};
   Add(slider,123,292,324,34);slider.External=delegate(int requested){
    if(selected==null||working)return;
    settle.Stop();settle.Start();status.Text=selected.label+"   "+slider.Value+"%";
   };
   settle.Tick+=delegate{if(slider.Sliding)return;settle.Stop();Submit(slider.Value);};
   status=LabelAt("正在读取输出设备…",18,330,430,40);
   reload=Btn("刷新",18,385,90,36,delegate{Reload("");});
   Btn("系统混音器",117,385,158,36,()=>Settings("apps-volume"));
   Btn("声音设置",285,385,162,36,()=>Settings("sound"));
   FormClosed+=delegate{settle.Dispose();};
   Lock(true);Shown+=delegate{Reload("");};
  }
  void Lock(bool busy){
   working=busy;use.Enabled=devices.Enabled=streams.Enabled=reload.Enabled=!busy;
   mute.Enabled=slider.Enabled=!busy&&selected!=null;
  }
  void ShowGain(){
   settle.Stop();selected=streams.SelectedItem as StreamInfo;
   if(selected!=null){
    slider.ShowValue(selected.value,selected.muted);mute.Text=selected.muted?"取消静音":"静音";
    status.Text=selected.label+"  ·  "+selected.value+"%";
   }else{slider.ShowValue(-1,false);mute.Text="静音";}
   Lock(working);
  }
  async void Reload(string note){
   settle.Stop();Lock(true);
   try{
    var snapshot=await Task.Run(()=>ReadMixer());
    if(IsDisposed)return;
    string previous=selected==null?"":selected.id;
    streams.Items.Clear();devices.Items.Clear();data=snapshot;
    devices.Items.AddRange(data.devices.ToArray());devices.SelectedItem=data.devices.FirstOrDefault(d=>d.id==data.current);
    streams.Items.AddRange(data.streams.ToArray());
    if(streams.Items.Count>0)streams.SelectedIndex=Math.Max(0,data.streams.FindIndex(a=>a.id==previous));
    else status.Text="暂无应用播放声音，开始播放后点刷新";
    if(note!="")status.Text=note;
    if(devices.Items.Count==0)status.Text="暂无输出设备，可打开声音设置检查";
   }catch{if(!IsDisposed)status.Text="读取失败，请使用系统混音器";}
   finally{if(!IsDisposed)Lock(false);}
  }
  async void ChangeDevice(){
   var target=devices.SelectedItem as OutputChoice;if(target==null||working||testing)return;
   settle.Stop();Lock(true);string message;
   try{
    await Task.Run(()=>ChooseOutput(target,data.current));
    CloseAudio();ResetMeter();if(!parent.IsDisposed)parent.ReadLevels();
    message="当前输出  ·  "+target.label;
   }catch{message="未确认切换，请在声音设置中检查";}
   if(!IsDisposed)Reload(message);
  }
  async void Submit(int? level){
   if(working||selected==null||testing)return;
   settle.Stop();var row=selected;Lock(true);
   try{
    var actual=await Task.Run(()=>AdjustStream(row,level));if(IsDisposed)return;
    row.value=actual.value;row.muted=actual.muted;streams.Invalidate();ShowGain();
   }catch{if(!IsDisposed)status.Text="音频会话已变化，请刷新后再试";}
   finally{if(!IsDisposed)Lock(false);}
  }
 }
}
