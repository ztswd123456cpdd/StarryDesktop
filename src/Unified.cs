using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Threading;
using System.Threading.Tasks;

partial class Dock{
 readonly List<FileSystemWatcher> fileWatchers=new List<FileSystemWatcher>();
 static readonly object syncNames=new object();
 static readonly Dictionary<string,bool> changes=new Dictionary<string,bool>(StringComparer.OrdinalIgnoreCase);
 static readonly List<string> arrived=new List<string>();
 static readonly HashSet<string> missing=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 static volatile bool dirtyNames,missedNames;
 long nextFiles;
 bool loadingNames;
 static string DownloadRoot{get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads");}}
 static bool GoodName(string path){
  string ext=Path.GetExtension(path).ToLowerInvariant();
  return !path.EndsWith("~")&&!Path.GetFileName(path).StartsWith("~$")&&ext!=".crdownload"&&ext!=".tmp"&&ext!=".partial"&&ext!=".part"&&ext!=".download";
 }
 static void ChangedName(string path,bool present){
  if(!GoodName(path))return;
  lock(syncNames){
   if(changes.Count>=256){changes.Clear();missedNames=true;}
   changes[path]=present;dirtyNames=true;
  }
 }
 void StartFileChanges(){
  foreach(var path in new[]{Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),DownloadRoot,
    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)}.Distinct(StringComparer.OrdinalIgnoreCase)){
   if(!Finder.Local(path)||!Directory.Exists(path))continue;
   try{
    var monitor=new FileSystemWatcher(path){IncludeSubdirectories=false,NotifyFilter=NotifyFilters.FileName|NotifyFilters.DirectoryName};
    monitor.Created+=delegate(object o,FileSystemEventArgs e){ChangedName(e.FullPath,true);};
    monitor.Deleted+=delegate(object o,FileSystemEventArgs e){ChangedName(e.FullPath,false);};
    monitor.Renamed+=delegate(object o,RenamedEventArgs e){ChangedName(e.OldFullPath,false);ChangedName(e.FullPath,true);};
    monitor.Error+=delegate{missedNames=dirtyNames=true;};
    fileWatchers.Add(monitor);monitor.EnableRaisingEvents=true;
   }catch{missedNames=true;}
  }
 }
 void StopFileChanges(){foreach(var f in fileWatchers)f.Dispose();fileWatchers.Clear();}
 async void ApplyFileChanges(){
  if(loadingNames||!dirtyNames||watch.ElapsedMilliseconds<nextFiles)return;
  nextFiles=watch.ElapsedMilliseconds+170;loadingNames=true;
  KeyValuePair<string,bool>[] batch;
  lock(syncNames){batch=changes.ToArray();changes.Clear();dirtyNames=false;}
  try{
   var paths=await Task.Run(()=>batch.Where(pair=>{
    if(!pair.Value)return false;
    try{return (File.GetAttributes(pair.Key)&(FileAttributes.Hidden|FileAttributes.System|FileAttributes.ReparsePoint|FileAttributes.Offline))==0;}catch{return false;}
   }).Select(p=>p.Key).ToArray());
   if(IsDisposed||Disposing)return;
   foreach(var entry in batch){arrived.RemoveAll(s=>String.Equals(s,entry.Key,StringComparison.OrdinalIgnoreCase));missing.Add(entry.Key);}
   foreach(var path in paths){missing.Remove(path);arrived.Insert(0,path);}
   if(arrived.Count>240)arrived.RemoveRange(240,arrived.Count-240);
   if(missing.Count>480){missing.Clear();missedNames=true;}
   bool rebuild=missedNames;missedNames=false;
   Finder.FilesChanged(rebuild);
   if(stack!=null&&!stack.IsDisposed&&!stack.stored&&batch.Any(p=>Path.GetDirectoryName(p.Key)==DownloadRoot))stack.Reload();
   if(batch.Any(p=>Path.GetDirectoryName(p.Key)==Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)))RefreshCatalog();
  }catch(Exception ex){Log(ex);}finally{loadingNames=false;}
 }
 static long lastSearch;
 static void TrimCaches(){
  if(finder==null||finder.IsDisposed){
   if(watch.ElapsedMilliseconds-lastSearch>180000)Finder.ReleaseCache();
  }
  if(cache.Count>118){
   var keep=new HashSet<string>(catalog.Select(k=>k.path),StringComparer.OrdinalIgnoreCase);
   foreach(var key in cache.Keys.Where(k=>k!="folder"&&!keep.Contains(k)).ToArray()){
    DropIcon(key);
   }
  }
 }
 partial class Finder{
  static int generation;
  internal static void ReleaseCache(){
   if(warmFinder!=null){warmFinder.Dispose();warmFinder=null;}
   if(indexing==null){cached=null;nextIndex=0;}
   foreach(var pair in folders.ToArray())if(!pair.Value.Busy)folders.Remove(pair.Key);
   if(!startMenu.Busy)startMenu.current=null;
   if(!recentFiles.Busy)recentFiles.current=null;
  }
  internal static void FilesChanged(bool rebuild){
   foreach(var f in folders.Values)f.Expire();
   if(rebuild){generation++;nextIndex=0;}
   if(finder==null||finder.IsDisposed||finder.closed)return;
   if(finder.global){finder.Filter();if(rebuild)finder.Index();}
   else if(finder.origin!=null&&finder.origin!=startMenu&&finder.origin!=recentFiles)finder.RefreshSource(finder.origin);
  }
  Source<string> origin;
  sealed class Direct{
   public string name,category,terms;
   public Action execute;
  }
  Dictionary<string,Direct> actions=new Dictionary<string,Direct>();
  static readonly string[] pages={
   "声音设置|sound|音量 扬声器 麦克风 volume sound","显示设置|display|屏幕 亮度 display","蓝牙设置|bluetooth|bluetooth 耳机","Wi-Fi 设置|network-wifi|wifi 无线 网络",
   "系统设置||设置 settings","通知设置|notifications|通知","电源和电池|powersleep|电源 节能 battery","输入法设置|typing|键盘 输入法 ime","已安装的应用|appsfeatures|应用 软件 卸载","存储空间|storagesense|存储 磁盘","个性化|personalization|个性化","Windows 更新|windowsupdate|更新 update"};
  static Dictionary<string,Direct> Commands(){
   var map=new Dictionary<string,Direct>();
   foreach(string s in pages){
    var v=s.Split('|');map["!setting:"+v[1]]=new Direct{name=v[0],category="设置",terms=v[2]+" "+Pinyin(v[0]),execute=()=>Settings(v[1])};
   }
   if(host!=null){
    map["!quick"]=new Direct{name="快捷控制",category="设置",terms="控制中心 音量 亮度 网络 蓝牙 kz",execute=()=>host.OpenHub()};
    map["!mix"]=new Direct{name="音频输出与应用音量",category="设置",terms="混音 耳机 扬声器 mixer 声音",execute=()=>host.OpenMixer()};
    foreach(var task in host.running){
     var t=task;
     map["!win:"+t.id]=new Direct{name=t.title,category="窗口",terms=t.key+" "+Pinyin(t.key),execute=delegate{if(t.Alive())ActivateTask(t);else Notify("窗口已经关闭");}};
    }
   }
   return map;
  }
  static bool Fuzzy(string text,string term){
   if(term.Length<2||term.Length>32||text==null||term.Length>text.Length)return false;
   if(term.Length==2&&term.All(ch=>ch<128))return false;
   if(term.All(Char.IsDigit))return false;
   int pos=0,start=-1;
   for(int j=0;j<term.Length;j++){
    char wanted=Char.ToUpperInvariant(term[j]);int index=-1;
    for(int k=pos;k<text.Length;k++)if(wanted==Char.ToUpperInvariant(text[k])){index=k;break;}
    if(index<0)return false;
    if(start<0)start=index;
    pos=index+1;
   }
   return pos-start<=term.Length*3+2;
  }
  static string Scope(ref string value){
   int index=value.IndexOfAny(new[]{':','：'});
   if(index<1||index>9)return "";
   string s=value.Substring(0,index).ToLowerInvariant();
   switch(s){
    case "窗口":case "win":s="win";break;case "设置":case "set":s="set";break;
    case "文件夹":case "dir":s="dir";break;case "应用":case "app":s="app";break;
    case "图片":case "img":s="img";break;case "文档":case "doc":s="doc";break;
    case "文件":case "file":s="file";break;
    default:if(s.Length<2||s.Any(c=>!Char.IsLetterOrDigit(c)))return "";break;
   }
   value=value.Substring(index+1).Trim();return s;
  }
  static bool Accept(string scope,string path,bool? dir){
   if(scope=="")return true;
   string ext=Path.GetExtension(path).TrimStart('.').ToLowerInvariant();
   if(scope=="dir")return dir??Directory.Exists(path);
   if(dir==true)return false;
   if(scope=="app")return ext=="lnk"||ext=="exe"||ext=="url"||path.StartsWith("shell:AppsFolder");
   if(scope=="img")return "|png|jpg|jpeg|webp|bmp|tiff|gif|".Contains("|"+ext+"|");
   if(scope=="doc")return "|doc|docx|pdf|ppt|pptx|xlsx|xls|md|txt|".Contains("|"+ext+"|");
   if(scope=="file")return ext!=""&&ext!="lnk"&&ext!="exe"&&ext!="url";
   return ext==scope;
  }
  string[] Ranked(int id,string term,Record[] index,Dictionary<string,Direct> shortcuts,string[] latest,HashSet<string> removed){
   string scope=Scope(ref term);
   var words=term.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
   var strong=new List<string>();var ordinary=new List<string>();var loose=new List<string>();
   var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   if(scope==""||scope=="win"||scope=="set")foreach(var pair in shortcuts){
    var item=pair.Value;
    if(scope!=""&&scope!=(item.category=="窗口"?"win":"set"))continue;
    if(!Matches(item.name+" "+item.terms,words))continue;
    (scope!=""||item.name.StartsWith(term,StringComparison.OrdinalIgnoreCase)?strong:ordinary).Add(pair.Key);
   }
   if(scope!="win"&&scope!="set"){
    // Keep local changes ahead of older index entries.
    foreach(var item in latest.Select(path=>new Record(path)).Concat(aliases).Concat(recentAliases).Concat(index??new Record[0])){
     if(closed||id!=revision)return null;
     if(removed.Contains(item.path))continue;
     bool exact=Matches(item.alias,words);
     if(!exact&&(words.Length!=1||loose.Count>=25||!Fuzzy(item.name,term)))continue;
     if(!Accept(scope,item.path,item.folder)||!seen.Add(item.path))continue;
     var bucket=!exact?loose:item.name.StartsWith(term,StringComparison.OrdinalIgnoreCase)?strong:ordinary;
     if(bucket.Count<150)bucket.Add(item.path);
     if(strong.Count>=150)break;
    }
   }
   return strong.Concat(ordinary).Concat(loose).Take(150).ToArray();
  }
  internal static void UpdateWindows(){
   if(finder==null||finder.IsDisposed||!finder.global)return;
   string term=finder.input.Text.Trim();
   if(term!=""&&Scope(ref term)=="win")finder.Filter();
  }
  void ReloadSearch(){
   if(global){generation++;nextIndex=0;startMenu.Expire();Index();if(host!=null)host.QueueWindows();}
   if(origin!=null){origin.Expire();RefreshSource(origin);}
   Filter();
  }
  void MovePreview(int delta){
   if(closed||IsDisposed||PathNow==null)return;
   for(int i=list.SelectedIndex+delta;i>=0&&i<results.Length;i+=delta){
    if(!Local(results[i])||actions.ContainsKey(results[i]))continue;
    list.SelectedIndex=i;Look();return;
   }
  }
 }
}
