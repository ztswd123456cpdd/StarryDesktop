using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Windows.Devices.Radios;

partial class Dock {
 string bluetoothState="检测中";
 bool readingBluetooth,changingBluetooth,oneBluetooth;
 int bluetoothEpoch;

 // Query radios only. No access prompt, device discovery or name lookup here.
 static Radio[] LocalBluetoothRadios(){
  return Result(Radio.GetRadiosAsync()).Where(r=>r.Kind==RadioKind.Bluetooth).ToArray();
 }
 static string BluetoothStatus(Radio[] adapters){
  if(adapters.Length==0)return "未检测";
  if(adapters.Any(r=>r.State==RadioState.On))return "开";
  if(adapters.All(r=>r.State==RadioState.Off))return "关";
  return "不可用";
 }
 void DisplayBluetooth(string status,bool single){
  oneBluetooth=single;
  if(bluetoothState==status)return;
  bluetoothState=status;SyncSliders();
  if(ready&&!sleeping&&!IsDisposed&&!Disposing)UpdateBar();
 }
 void PollBluetooth(){
  if(readingBluetooth||changingBluetooth||IsDisposed||Disposing||!IsHandleCreated)return;
  readingBluetooth=true;
  int epoch=bluetoothEpoch;
  ThreadPool.QueueUserWorkItem(delegate{
   string state="不可用";bool single=false;
   try{
    var radios=LocalBluetoothRadios();
    state=BluetoothStatus(radios);single=radios.Length==1;
   }catch{}
   try{BeginInvoke((Action)delegate{
    readingBluetooth=false;
    if(!IsDisposed&&!Disposing&&!changingBluetooth&&epoch==bluetoothEpoch)DisplayBluetooth(state,single);
   });}catch(InvalidOperationException){}
  });
 }
 static void BluetoothSettings(){PaintKit.Launch("ms-settings:bluetooth");}
 // Called only by the explicit on/off command, on the WinForms UI thread.
 // Use the state named by the command, even if Windows changed since opening.
 static async Task<T> RadioResult<T>(Windows.Foundation.IAsyncOperation<T> op){
  for(int i=0;i<600&&(int)op.Status==0;i++)await Task.Delay(75);
  if((int)op.Status!=1)throw new InvalidOperationException();
  return op.GetResults();
 }
 async void ChangeBluetooth(bool enable){
  if(changingBluetooth||IsDisposed||Disposing)return;
  changingBluetooth=true;bluetoothEpoch++;
  bool success=false;
  try{
   var permission=await RadioResult(Radio.RequestAccessAsync());
   if(permission==RadioAccessStatus.Allowed&&!IsDisposed&&!Disposing){
    var all=await RadioResult(Radio.GetRadiosAsync());
    var adapters=all.Where(r=>r.Kind==RadioKind.Bluetooth).ToArray();
    if(adapters.Length==1&&!IsDisposed&&!Disposing){
     var adapter=adapters[0];
     RadioState target=enable?RadioState.On:RadioState.Off;
     if(adapter.State!=target&&(adapter.State==RadioState.On||adapter.State==RadioState.Off)){
      var accepted=await RadioResult(adapter.SetStateAsync(target));
      if(accepted==RadioAccessStatus.Allowed){
       // Permission only means that the hardware received the request.
       for(int i=0;i<18&&adapter.State!=target&&!IsDisposed;i++)await Task.Delay(160);
      }
     }
     success=adapter.State==target;
    }
   }
  }catch{success=false;}
  finally{changingBluetooth=false;}
  if(IsDisposed||Disposing)return;
  if(success){
   DisplayBluetooth(enable?"开":"关",true);
   Flash(enable?"蓝牙已开启":"蓝牙已关闭");
  }else{
   Flash("蓝牙切换未确认，请在系统设置中检查");
   BluetoothSettings();
  }
  PollBluetooth();
 }
 static string WifiStatus(){
  var devices=Result(Radio.GetRadiosAsync()).Where(r=>r.Kind==RadioKind.WiFi).ToList();
  return devices.Count!=1?"":devices[0].State==RadioState.On?"开":devices[0].State==RadioState.Off?"关":"";
 }
 bool changingWifi;
 async void ChangeWifi(bool on){
  if(changingWifi||testing||IsDisposed)return;
  changingWifi=true;
  try{
   if(await RadioResult(Radio.RequestAccessAsync())!=RadioAccessStatus.Allowed)throw new UnauthorizedAccessException();
   var radios=await RadioResult(Radio.GetRadiosAsync());
   var wifi=radios.Single(x=>x.Kind==RadioKind.WiFi);
   var target=on?RadioState.On:RadioState.Off;
   if(IsDisposed||Disposing)return;
   if(wifi.State!=target){
    if(wifi.State!=RadioState.On&&wifi.State!=RadioState.Off)throw new InvalidOperationException();
    if(await RadioResult(wifi.SetStateAsync(target))!=RadioAccessStatus.Allowed)throw new UnauthorizedAccessException();
    for(int n=0;n<15&&wifi.State!=target;n++)await Task.Delay(130);
   }
   if(wifi.State!=target)throw new InvalidOperationException();
   if(!IsDisposed){Flash(on?"Wi-Fi 已开启":"Wi-Fi 已关闭");ReadIndicators(true);}
  }catch{if(!IsDisposed){Flash("未确认 Wi-Fi 状态，请在设置中检查");Settings("network-wifi");}}
  finally{changingWifi=false;}
 }
 void BluetoothMenu(){
  var menu=MenuBox();
  bool enable=bluetoothState=="关";
  if(!changingBluetooth&&oneBluetooth&&(enable||bluetoothState=="开")){
   Act(menu,"蓝牙  ·  "+bluetoothState+(enable?"       开启蓝牙":"       关闭蓝牙"),()=>ChangeBluetooth(enable));
  }else{
   Act(menu,changingBluetooth?"蓝牙  ·  切换中":"蓝牙  ·  "+bluetoothState+"       在设置中管理",BluetoothSettings).Enabled=!changingBluetooth;
  }
  Sep(menu);
  Act(menu,"已连接设备",()=>PaintKit.Launch("ms-settings:connecteddevices"));
  Act(menu,"添加设备…",delegate{
   string wizard=Path.Combine(Environment.SystemDirectory,"DevicePairingWizard.exe");
   if(File.Exists(wizard))PaintKit.Launch(wizard);else BluetoothSettings();
  });
  Act(menu,"蓝牙设置",BluetoothSettings);
  Pop(menu);
  PollBluetooth();
 }
}
