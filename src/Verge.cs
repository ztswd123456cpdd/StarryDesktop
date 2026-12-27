using System;
using System.IO;
using System.IO.Pipes;
using System.Security.Principal;
using System.Drawing;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using System.Text;
using System.Diagnostics;
using System.Threading;
using System.Net;
using System.Net.NetworkInformation;
using System.Web.Script.Serialization;
using Microsoft.Win32;
using System.Runtime.InteropServices;
using Json=System.Collections.Generic.Dictionary<string,object>;
partial class Dock{
 static class Verge{
  const string inet=@"Software\Microsoft\Windows\CurrentVersion\Internet Settings";
  static string config=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),@"io.github.clash-verge-rev.clash-verge-rev\clash-verge.yaml");
  static string pipe="";static int port;
  internal static string State="检查中",Current="",Selected="";
  internal static string Brief{
   get{
    int i=Current.LastIndexOf("  ·  ",StringComparison.Ordinal);
    if(i<=0)return Current;
    var info=System.Globalization.StringInfo.ParseCombiningCharacters(Current.Substring(0,i));
    return info.Length<=10?Current:Current.Substring(0,info[9])+"…"+Current.Substring(i);
   }
  }
  internal static string Indicator{get{return "系统代理  "+State;}}
  internal class Node{public string name,now;public int delay;public string[] options;public bool selector;}
  internal static List<Node> Groups=new List<Node>();
  internal static Dictionary<string,Node> nodes=new Dictionary<string,Node>();
  internal static int DelayCount{get{return nodes.Values.Count(n=>n.delay>0);}}
  static int busy;
  static readonly string starPath=Path.Combine(home,"node-stars.json");
  internal static HashSet<string> stars=ReadStars();
  internal static readonly List<string> recent=new List<string>();
  static HashSet<string> ReadStars(){
   try{
    var entries=new JavaScriptSerializer().Deserialize<string[]>(File.ReadAllText(starPath));
    return new HashSet<string>(entries.Take(160),StringComparer.Ordinal);
   }catch{return new HashSet<string>(StringComparer.Ordinal);}
  }
  internal static bool Star(string name){
   if(String.IsNullOrEmpty(name))return false;
   var next=new HashSet<string>(stars,StringComparer.Ordinal);
   if(!next.Remove(name)){if(next.Count>=160)return false;next.Add(name);}
   try{
    Prefs.Atomic(starPath,new JavaScriptSerializer().Serialize(next.ToArray()));stars=next;return true;
   }catch{return false;}
  }
  internal static void Remember(string name){
   recent.Remove(name);recent.Insert(0,name);if(recent.Count>8)recent.RemoveAt(8);
  }
  static long freshUntil;
  internal static bool Fresh{get{return Groups.Count!=0&&watch.ElapsedMilliseconds<freshUntil;}}
  // The UI can join a background read. Only one explicit node action may follow it.
  static Action<string> readers;
  static Action<bool> queuedNode;
  internal static bool Busy{get{return busy!=0;}}
  [DllImport("wininet.dll",SetLastError=true)]static extern bool InternetSetOption(IntPtr h,int option,IntPtr data,int length);
  [DllImport("kernel32.dll")]static extern bool GetNamedPipeServerProcessId(IntPtr pipe,out int pid);
  static string Val(Json j,string key){return j!=null&&j.ContainsKey(key)?Convert.ToString(j[key]):"";}
  static string ReadKey(string s){return s.Substring(s.IndexOf(':')+1).Trim().Trim('"','\'');}
  static void ReadLocal(){
   string name="";int mixed=0;
   foreach(var line in File.ReadLines(config).Take(160)){
    if(line.StartsWith("external-controller-pipe:"))name=ReadKey(line);
    if(line.StartsWith("mixed-port:"))int.TryParse(ReadKey(line),out mixed);
    if(mixed>0&&name!="")break;
   }
   if(!name.StartsWith(@"\\.\pipe\verge-mihomo-",StringComparison.OrdinalIgnoreCase)||mixed<1||mixed>65535)throw new IOException();
   pipe=Path.GetFileName(name);port=mixed;
  }
  static Json Request(string method,string endpoint,string body=""){
   using(var ch=new NamedPipeClientStream(".",pipe,PipeDirection.InOut,PipeOptions.Asynchronous,TokenImpersonationLevel.Identification)){
    ch.Connect(650);
    int id;if(!GetNamedPipeServerProcessId(ch.SafePipeHandle.DangerousGetHandle(),out id))throw new IOException();
    string owner=Path.GetFileNameWithoutExtension(Binary(id));
    if(owner!="verge-mihomo"&&owner!="verge-mihomo-alpha"&&owner!="mihomo")throw new IOException();
    byte[] data=Encoding.UTF8.GetBytes(method+" "+endpoint+" HTTP/1.0\r\nHost: localhost\r\nConnection: close\r\nContent-Type: application/json\r\nContent-Length: "+Encoding.UTF8.GetByteCount(body)+"\r\n\r\n"+body);
    ch.Write(data,0,data.Length);
    using(var r=new StreamReader(ch,Encoding.UTF8)){
     var op=r.ReadToEndAsync();if(!op.Wait(endpoint.Contains("/delay?")?7000:2400))throw new TimeoutException();
     string response=op.Result;int cut=response.IndexOf("\r\n\r\n",StringComparison.Ordinal);
     if(cut<0||!response.StartsWith("HTTP/1.")||response[9]!='2'||response.Length>6*1024*1024)throw new IOException();
     var json=response.Substring(cut+4);
     return String.IsNullOrWhiteSpace(json)?new Json():new JavaScriptSerializer{MaxJsonLength=6400000}.Deserialize<Json>(json);
    }
   }
  }
  internal static Dictionary<string,Node> Parse(Json response){
   var entries=(Json)response["proxies"];var dict=new Dictionary<string,Node>();
   foreach(var kv in entries){
    var j=kv.Value as Json;if(j==null)continue;
    var n=new Node{name=kv.Key,now=Val(j,"now"),selector=Val(j,"type")=="Selector",options=new string[0]};
    if(j.ContainsKey("all"))n.options=((IEnumerable)j["all"]).Cast<object>().Select(Convert.ToString).ToArray();
    if(j.ContainsKey("history")){var last=((IEnumerable)j["history"]).Cast<object>().LastOrDefault() as Json;int.TryParse(Val(last,"delay"),out n.delay);}
    dict[n.name]=n;
   }
   return dict;
  }
  internal static string Endpoint(string name){return "/proxies/"+Uri.EscapeDataString(name);}
  internal static string ReadState(){
   try{using(var reg=Registry.CurrentUser.OpenSubKey(inet)){
    string address=Convert.ToString(reg.GetValue("ProxyServer",""));
    if(Convert.ToString(reg.GetValue("AutoConfigURL",""))!="")return "PAC";
    bool on=Convert.ToInt32(reg.GetValue("ProxyEnable",0))!=0;
    if(address!="127.0.0.1:"+port&&address!="localhost:"+port)return on?"其他":"未绑定";
    return on?"开":"关";
   }}catch{return "未知";}
  }
  static string Switch(){
   string old=ReadState();if(old!="关"&&old!="开")return "请先在 Clash Verge 中启用一次系统代理";
   if(old=="关"&&!IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(x=>x.Port==port&&(IPAddress.IsLoopback(x.Address)||x.Address.Equals(IPAddress.Any)||x.Address.Equals(IPAddress.IPv6Any))))return "本机端口未就绪，已保留原设置";
   if(old!=ReadState())return "代理状态有变化，请重试";
   using(var reg=Registry.CurrentUser.OpenSubKey(inet,true))reg.SetValue("ProxyEnable",old=="开"?0:1,RegistryValueKind.DWord);
   bool ok=InternetSetOption(IntPtr.Zero,39,IntPtr.Zero,0);ok=InternetSetOption(IntPtr.Zero,37,IntPtr.Zero,0)&&ok;
   Thread.Sleep(250);string after=ReadState();
   return !ok||after==old?"请检查 Windows 代理状态":"系统代理已"+after;
  }
  internal static string Detail(string s){
   Node n;if(!nodes.TryGetValue(s,out n))return s;
   int delay=n.delay;var visited=new HashSet<string>();
   while(n.now!=""&&visited.Add(n.name)&&nodes.TryGetValue(n.now,out n)){s=n.name;delay=n.delay;}
   return s+(delay>0?"  ·  "+delay+" ms":"");
  }
  internal static void ChooseGroup(string name){
   var g=Groups.FirstOrDefault(x=>x.name==name)??Groups.FirstOrDefault(x=>x.name!="GLOBAL")??Groups.FirstOrDefault();
   Selected=g==null?"":g.name;Current=g==null?"":Detail(g.now);
  }
  internal static void Refresh(string action="",string group="",string node="",Action<string> done=null){
   int previous=Interlocked.CompareExchange(ref busy,action==""?1:2,0);
   if(previous!=0){
    if(action==""){if(done!=null)readers+=done;return;}
    if(previous==1&&queuedNode==null&&(action=="select"||action=="delay")){
     queuedNode=delegate(bool ok){
      if(ok)Refresh(action,group,node,done);
      else if(done!=null)done("节点列表已失效，请刷新后再试");
     };
    }else if(done!=null)done("正在处理上一次操作，请稍后再试");
    return;
   }
   var main=host;
   ThreadPool.QueueUserWorkItem(delegate{
    string result="";var all=new Dictionary<string,Node>();bool changed=false;
    try{
     ReadLocal();all=Parse(Request("GET","/proxies"));
     if(action=="toggle")result=Switch();
     if(action=="select"||action=="delay"){
      Node target;
      if(!all.TryGetValue(group,out target)||!target.selector||!target.options.Contains(node)||!all.ContainsKey(node))throw new IOException();
      if(action=="select"){
       Request("PUT",Endpoint(group),new JavaScriptSerializer().Serialize(new{name=node}));
       all=Parse(Request("GET","/proxies"));changed=all[group].now==node;result=changed?"已切换至 "+node:"切换未确认，请刷新";
      }else{
       var res=Request("GET",Endpoint(node)+"/delay?timeout=4500&url="+Uri.EscapeDataString("https://www.gstatic.com/generate_204"));
       int ms;if(!int.TryParse(Val(res,"delay"),out ms)||ms<=0)throw new TimeoutException();
       all[node].delay=ms;result="本次延迟  "+ms+" ms";
      }
     }
    }catch{result=action=="delay"?"测速未完成":action=="select"?"节点切换未确认，请刷新":"Clash 未就绪，请打开客户端"; }
    string state=ReadState();
    try{main.BeginInvoke((Action)delegate{
     Interlocked.Exchange(ref busy,0);
     var notifyReaders=readers;readers=null;
     var follow=queuedNode;queuedNode=null;
     string oldState=State,oldCaption=Current;
     State=state;nodes=all;Groups=all.Values.Where(x=>x.selector&&x.options.Length>0).OrderBy(x=>x.name=="GLOBAL").ToList();
     freshUntil=watch.ElapsedMilliseconds+3500;
     if(changed)Remember(node);
     ChooseGroup(changed?group:Selected);
     if(action!=""&&result!="")Notify(result);
     if(oldState!=state||oldCaption!=Current)RefreshOne(1);
     if(done!=null)done(result);
     if(notifyReaders!=null)notifyReaders(action==""?result:"");
     if(follow!=null)follow(Groups.Count>0);
    });}catch{Interlocked.Exchange(ref busy,0);}
   });
  }
 }
 static void ToggleProxy(){Verge.Refresh("toggle","","",msg=>{if(host!=null)host.Flash(msg);});}
 static void OpenVerge(){
  var item=catalog.FirstOrDefault(i=>i.label.IndexOf("Clash Verge",StringComparison.OrdinalIgnoreCase)>=0);
  if(item!=null){PaintKit.Launch(item.path);return;}
  foreach(var p in Process.GetProcessesByName("clash-verge"))using(p){string path=Binary(p.Id);if(path!=""){PaintKit.Launch(path);return;}}
  Notify("请先启动 Clash Verge");
 }
 static void Nodes(){
  if(host==null)return;host.DismissFlyout();
  if(proxyPanel!=null&&!proxyPanel.IsDisposed){proxyPanel.Activate();return;}
  proxyPanel=new NodePanel();proxyPanel.Show();proxyPanel.Activate();SetForegroundWindow(proxyPanel.Handle);
 }
 static NodePanel proxyPanel;
 class NodePanel:DarkForm{
  ComboBox combo;TextBox filter;ListBox list;Label status;Button shift,delay,toggle;
  Button starButton,scopeButton;int scope;
  bool inAction;
  void UpdateStar(){
   if(starButton==null)return;
   starButton.Enabled=!inAction&&SelectedNode!=null;
   starButton.Text=SelectedNode!=null&&Verge.stars.Contains(SelectedNode)?"取消收藏":"☆ 收藏";
  }
  void Mark(){
   var value=SelectedNode;if(value==null||inAction)return;
   if(!Verge.Star(value)){status.Text="未能保存收藏，请检查存储空间或收藏数量";return;}
   Fill(value);
  }
  string SelectedNode{get{return list.SelectedItem as string;}}
  public NodePanel():base("Clash · 节点",530,510){
   combo=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat};
   combo.DrawMode=DrawMode.OwnerDrawFixed;combo.ItemHeight=D(26);
   combo.DrawItem+=delegate(object sender,DrawItemEventArgs e){
    using(var fill=new SolidBrush((e.State&DrawItemState.Selected)!=0?sel:deep))e.Graphics.FillRectangle(fill,e.Bounds);
    if(e.Index>=0&&e.Index<combo.Items.Count)TextRenderer.DrawText(e.Graphics,combo.Items[e.Index].ToString(),Font,e.Bounds,white,TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine);
   };
   Add(combo,19,48,300,30);toggle=Btn("",329,46,180,34,()=>Run("toggle"));
   LabelAt("搜索",20,90,47,34);filter=Input(67,92,216);filter.TextChanged+=delegate{Fill();};
   scopeButton=Btn("全部  ▾",291,89,107,34,delegate{
    if(inAction)return;
    var m=MenuBox();string[] labels={"全部","收藏","最近使用"};
    for(int i=0;i<3;i++){int selected=i;Act(m,labels[i],delegate{scope=selected;scopeButton.Text=labels[scope]+"  ▾";Fill();});}
    m.Show(this,new Point(D(291),D(123)));
   });
   starButton=Btn("☆ 收藏",406,89,103,34,Mark);
   list=List(20,131,490,238);list.DrawItem+=Draw;list.SelectedIndexChanged+=delegate{UpdateStar();};
   status=LabelAt("",20,376,490,52);
   Btn("打开 Clash",18,452,110,37,OpenVerge);
   Btn("刷新",134,452,68,37,()=>Run(""));
   delay=Btn("测所选节点",211,452,122,37,()=>Run("delay"));
   shift=Btn("切换所选节点",343,452,166,37,()=>Run("select"));
   combo.SelectionChangeCommitted+=delegate{Verge.ChooseGroup(combo.SelectedItem as string);filter.Clear();RefreshOne(1);Fill();};
   Reload();Shown+=delegate{if(!testing&&(!Verge.Fresh||Verge.Busy))Run("");};
  }
  void Fill(string keep=null){
   var g=Verge.Groups.FirstOrDefault(x=>x.name==Verge.Selected);
   string term=filter.Text.Trim();
   list.BeginUpdate();
   try{
    list.Items.Clear();
    if(g!=null){
     IEnumerable<string> candidates=scope==1?g.options.Where(Verge.stars.Contains):scope==2?Verge.recent.Where(k=>g.options.Contains(k)):g.options;
     list.Items.AddRange(candidates.Where(v=>v.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0).ToArray());
     list.SelectedItem=keep!=null&&list.Items.Contains(keep)?keep:g.now;
     if(list.SelectedIndex<0&&list.Items.Count>0)list.SelectedIndex=0;
    }
   }finally{list.EndUpdate();}
   if(!inAction)status.Text=g==null?"未连接到 Clash Verge，请启动后刷新":"当前组  ·  "+g.now+"    "+Verge.Current;
   if(g!=null&&list.Items.Count==0&&!inAction)status.Text=term!=""?"没有匹配的节点":scope==2?"本次运行还未切换过该组节点":"此组暂无收藏，切回全部后可添加收藏";
   shift.Enabled=delay.Enabled=!inAction&&SelectedNode!=null;UpdateStar();
  }
  void Reload(string keep=null){
   combo.BeginUpdate();
   try{combo.Items.Clear();foreach(var g in Verge.Groups)combo.Items.Add(g.name);combo.SelectedItem=Verge.Selected;}
   finally{combo.EndUpdate();}
   toggle.Text=Verge.Indicator;Fill(keep);
  }
  void Run(string action){
   if(inAction)return;
   string group=Verge.Selected,node=SelectedNode;if((action=="select"||action=="delay")&&node==null){status.Text="请先选择一个节点";return;}
   if(action=="select"&&Verge.Groups.Any(x=>x.name==group&&x.now==node)){status.Text="当前已经选中此节点";return;}
   inAction=action!="";
   toggle.Enabled=false;
   if(inAction){
    combo.Enabled=filter.Enabled=list.Enabled=starButton.Enabled=scopeButton.Enabled=shift.Enabled=delay.Enabled=false;
    status.Text=action=="delay"?"正在测试所选节点…":action=="select"?"正在切换至 "+node+"…":"正在切换系统代理…";
   }else if(Verge.Groups.Count==0)status.Text="正在读取…";
   Verge.Refresh(action,group,node,delegate(string msg){
    if(IsDisposed||Disposing||(action==""&&inAction))return;
    var keep=action=="select"?null:action=="delay"?node:SelectedNode;
    inAction=false;combo.Enabled=filter.Enabled=list.Enabled=scopeButton.Enabled=toggle.Enabled=true;
    Reload(keep);if(msg!="")status.Text=msg;
   });
  }
  void Draw(object sender,DrawItemEventArgs e){
   if(e.Index<0||e.Index>=list.Items.Count)return;
   string name=(string)list.Items[e.Index];var g=Verge.Groups.FirstOrDefault(x=>x.name==Verge.Selected);
   bool now=g!=null&&g.now==name;Verge.Node n;string lag=Verge.nodes.TryGetValue(name,out n)&&n.delay>0?n.delay+" ms":"—";
   Row(e,(now?"●   ":"     ")+(Verge.stars.Contains(name)?"★  ":"")+name,lag,now);
  }
 }
}
