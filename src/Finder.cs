using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Threading.Tasks;
using System.Text;
using System.Data;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Diagnostics;
partial class Dock{
 static Finder finder,warmFinder;
 static void FindFiles(string title="聚焦搜索",string[] data=null){
  OpenFinder(title,data,null);
 }
 static void FindRecent(){OpenFinder("最近使用",null,Finder.recentFiles);}
 static void FindPrograms(){OpenFinder("所有应用",null,Finder.startMenu);}
 static void FindFolder(string title,string path){OpenFinder(title,null,Finder.Folder(path));}
 static void OpenFinder(string title,string[] data,Finder.Source<string> source){
  if(host!=null)host.DismissFlyout();
  if(finder!=null&&!finder.IsDisposed)finder.Close();
  if(warmFinder!=null&&warmFinder.IsDisposed)warmFinder=null;
  if(data==null&&source==null&&title=="聚焦搜索"&&warmFinder!=null){
   finder=warmFinder;warmFinder=null;finder.ResumeSearch();
  }else{
   finder=new Finder(title,data,source);
   if(testing)finder.Location=new Point(-12000,-12000);
   finder.Show();
  }
  if(!testing){finder.Activate();SetForegroundWindow(finder.Handle);}
 }
 partial class Finder:DarkForm{
  // Cache ownership and continuation delivery stay on the WinForms thread.
  // Concurrent requests await the same read, even across close/reopen.
  internal sealed class Source<T>{
   readonly Func<T[]> read;
   readonly int lifetime;
   Task<T[]> pending;
   long until;
   internal T[] current;
   internal void Expire(){until=0;}
   internal bool Busy{get{return pending!=null;}}
   internal Source(int milliseconds,Func<T[]> read){this.lifetime=milliseconds;this.read=read;}
   internal async Task<T[]> Fetch(){
    if(current!=null&&watch.ElapsedMilliseconds<until)return current;
    if(pending!=null)return await pending;
    try{
     pending=Task.Run(read);
     current=await pending;
     until=watch.ElapsedMilliseconds+lifetime;
    }finally{pending=null;}
    return current;
   }
  }
  internal static readonly Source<string> recentFiles=new Source<string>(5000,Recent);
  internal static readonly Source<string> startMenu=new Source<string>(90000,Programs);
  static readonly Dictionary<string,Source<string>> folders=new Dictionary<string,Source<string>>(StringComparer.OrdinalIgnoreCase);
  internal static Source<string> Folder(string dir){
   Source<string> entry;
   if(folders.TryGetValue(dir,out entry))return entry;
   if(folders.Count>=8){
    var expired=folders.FirstOrDefault(p=>!p.Value.Busy).Key;
    if(expired!=null)folders.Remove(expired);
   }
   return folders[dir]=new Source<string>(2500,()=>Children(dir,1000));
  }
  protected override void OnFormClosing(FormClosingEventArgs e){
   // A single local search surface stays warm for up to three minutes. Hide
   // and empty the controls before returning focus to the previous app.
   if(global&&Text=="聚焦搜索"&&finder==this&&host!=null&&!host.Disposing&&
      !host.IsDisposed&&e.CloseReason==CloseReason.UserClosing&&warmFinder==null){
    e.Cancel=true;closed=true;++revision;lastSearch=watch.ElapsedMilliseconds;
    finder=null;warmFinder=this;Hide();
    input.Clear();answer=displayedTerm="";launchAfterFilter=userSelected=false;
    results=recent=pool=new string[0];actions.Clear();list.Items.Clear();status.Text="";
    return;
   }
   base.OnFormClosing(e);
  }
  internal void ResumeSearch(){
   closed=false;lastSearch=watch.ElapsedMilliseconds;
   recent=pool=recentFiles.current??new string[0];loading=recentFiles.current==null;
   if(host!=null)host.QueueWindows();
   Show();input.Focus();Filter();RefreshSource(recentFiles);Index();
  }
  TextBox input;ListBox list;Label status;string[] pool,recent;bool global;
  string[] results=new string[0];Point start;
  static readonly char[] initials="ABCDEFGHJKLMNOPQRSTWXYZ".ToCharArray();
  static readonly int[] bounds={-20319,-20283,-19775,-19218,-18710,-18526,-18239,-17922,-17417,-16474,-16212,-15640,-15165,-14922,-14914,-14630,-14149,-14090,-13318,-12838,-12556,-11847,-11055};
  static Encoding gb=Encoding.GetEncoding(936);
  internal static string Pinyin(string name){
   var sb=new StringBuilder(name.Length);
   char[] single=null;byte[] bytes=null;
   foreach(char c in name){
    if(c<128){if(Char.IsLetterOrDigit(c))sb.Append(c);continue;}
    if(single==null){single=new char[1];bytes=new byte[gb.GetMaxByteCount(1)];}
    single[0]=c;if(gb.GetBytes(single,0,1,bytes,0)!=2)continue;
    int code=bytes[0]*256+bytes[1]-65536;if(code> -10247)continue;
    for(int j=bounds.Length-1;j>=0;j--)if(code>=bounds[j]){sb.Append(initials[j]);break;}
   }return sb.ToString();
  }
  internal static bool Local(string f){
   if(String.IsNullOrEmpty(f)||f.Length<3||f[1]!=':'||f[2]!='\\')return false;
   try{return new DriveInfo(f.Substring(0,3)).DriveType==DriveType.Fixed;}catch{return false;}
  }
  internal static string[] Children(string dir,int max){
   if(!Local(dir))return new string[0];
   try{
    var compare=Comparer<FileSystemInfo>.Create((x,y)=>{int n=y.LastWriteTimeUtc.CompareTo(x.LastWriteTimeUtc);return n!=0?n:StringComparer.Ordinal.Compare(x.Name,y.Name);});
    var ordered=new SortedSet<FileSystemInfo>(compare);
    foreach(var f in new DirectoryInfo(dir).EnumerateFileSystemInfos()){
     if((f.Attributes&(FileAttributes.Hidden|FileAttributes.System|FileAttributes.Offline))!=0||!GoodName(f.Name))continue;
     if(ordered.Count>=max&&compare.Compare(f,ordered.Max)>=0)continue;
     ordered.Add(f);if(ordered.Count>max)ordered.Remove(ordered.Max);
    }
    return ordered.Select(f=>f.FullName).ToArray();
   }catch{return new string[0];}
  }
  internal static string[] Recent(){
   var files=new List<string>();object shell=null;
   try{
    // COM dispatch avoids spinning up the C# dynamic binder on the first search.
    Type shellType=Type.GetTypeFromProgID("WScript.Shell");
    shell=Activator.CreateInstance(shellType);
    foreach(var link in Children(Environment.GetFolderPath(Environment.SpecialFolder.Recent),90).Where(s=>s.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase))){
     object shortcut=null;
     try{
      shortcut=shellType.InvokeMember("CreateShortcut",System.Reflection.BindingFlags.InvokeMethod,null,shell,new object[]{link});
      string f=shortcut.GetType().InvokeMember("TargetPath",System.Reflection.BindingFlags.GetProperty,null,shortcut,null) as string;
      if(Local(f)&&!f.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)&&(File.Exists(f)||Directory.Exists(f)))files.Add(f);
     }catch{}finally{if(shortcut!=null)Marshal.ReleaseComObject(shortcut);}
    }
   }catch{}finally{if(shell!=null)Marshal.ReleaseComObject(shell);}
   return files.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
  }
  static readonly HashSet<string> skippedDirs=new HashSet<string>{"node_modules","bin","obj","__pycache__","venv",".git",".codex-attachments"};
  static IEnumerable<string> Walk(string[] dirs,int limit,bool linksOnly,HashSet<string> knownDirs=null){
   var queue=new Queue<string>(dirs.Where(Local));int count=0;
   var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   while(queue.Count>0&&count<limit){
    var dir=queue.Dequeue();if(!seen.Add(dir))continue;
    // Reuse the attributes supplied by directory enumeration.
    FileSystemInfo[] entries;try{entries=new DirectoryInfo(dir).EnumerateFileSystemInfos().Take(25000).ToArray();}catch{continue;}
    foreach(var entry in entries){
     FileAttributes a;try{a=entry.Attributes;}catch{continue;}
     if((a&(FileAttributes.Hidden|FileAttributes.System|FileAttributes.ReparsePoint|FileAttributes.Offline))!=0)continue;
     bool isDir=(a&FileAttributes.Directory)!=0;
     if(isDir&&skippedDirs.Contains(entry.Name)||!GoodName(entry.Name))continue;
     string f=entry.FullName;
     if(isDir){queue.Enqueue(f);if(knownDirs!=null)knownDirs.Add(f);}
     if(linksOnly&&!f.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase))continue;
     yield return f;if(++count>=limit)break;
    }
   }
  }
  internal static string[] Programs(){return Walk(new[]{Environment.GetFolderPath(Environment.SpecialFolder.Programs),Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms)},3500,true).OrderBy(x=>Path.GetFileName(x)).ToArray();}
  class Record{
   public string path,name,alias;public bool? folder;
   public Record(string path,string extra=""){this.path=path;name=Path.GetFileName(path);alias=extra+" "+name+" "+Pinyin(name);}
  }
  static Record[] BuildRecords(string[] programs){
   var dirs=new[]{Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads"),Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)};
   var known=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   return programs.Concat(Walk(dirs,25000,false,known)).Select(s=>new Record(s){folder=known.Contains(s)}).ToArray();
  }
  static Record[] cached;
  static Task<Record[]> indexing;static int indexingGeneration;
  static long nextIndex;
  volatile bool closed;
  static async Task<Record[]> BuildIndex(){
   var programs=await startMenu.Fetch();
   return await Task.Run(()=>BuildRecords(programs));
  }
  async void Index(){
   if(cached!=null&&watch.ElapsedMilliseconds<nextIndex)return;
   if(indexing==null){indexingGeneration=generation;indexing=BuildIndex();}
   var work=indexing;int build=indexingGeneration;
   try{
    var records=await work;
    if(work==indexing){cached=records;nextIndex=build==generation?watch.ElapsedMilliseconds+90000:0;}
    if(!closed&&!IsDisposed&&input.Text.Trim().Length!=0)Filter();
   }catch{if(!closed&&!IsDisposed&&cached==null)status.Text="部分本地文件暂不可用";}
   finally{if(indexing==work){indexing=null;if(build!=generation&&finder!=null&&!finder.IsDisposed&&finder.global)finder.Index();}}
  }
  bool loading;
  async void RefreshSource(Source<string> source){
   try{
    var values=await source.Fetch();
    if(closed||IsDisposed)return;
    loading=false;
    if(values==(global?recent:pool))return;
    if(global)recent=values;else pool=values;
    Filter();
   }catch{if(!closed&&!IsDisposed){loading=false;status.Text="暂时无法读取文件列表";}}
  }
  static Dictionary<string,double> units=new Dictionary<string,double>{{"mm",.001},{"cm",.01},{"m",1},{"km",1000},{"in",.0254},{"ft",.3048},{"毫米",.001},{"厘米",.01},{"米",1},{"千米",1000},{"g",.001},{"kg",1},{"t",1000},{"克",.001},{"千克",1},{"吨",1000},{"pa",1},{"kpa",1000},{"mpa",1000000},{"gpa",1e9},{"n",1},{"kn",1000},{"min",60},{"s",1},{"h",3600}};
  static int Family(string u){return u.EndsWith("pa")?2:new[]{"g","kg","t","克","千克","吨"}.Contains(u)?3:u=="n"||u=="kn"?4:new[]{"s","min","h"}.Contains(u)?5:1;}
  internal static string Calc(string term){
   if(term.Length==0||term.Length>95)return "";
   string v=term.Trim().ToLowerInvariant().Replace("×","*").Replace("÷","/").TrimStart('=');
   try{
    var m=Regex.Match(v,@"^(-?[\d.]+)\s*([a-z\u4e00-\u9fa5]+?)\s*(?:转|到|to|=|→)\s*([a-z\u4e00-\u9fa5]+)$");
    string a=m.Groups[2].Value,b=m.Groups[3].Value;
    if(m.Success&&units.ContainsKey(a)&&units.ContainsKey(b)&&Family(a)==Family(b))
     return (double.Parse(m.Groups[1].Value,CultureInfo.InvariantCulture)*units[a]/units[b]).ToString("G12")+" "+b;
    if(Regex.IsMatch(v,@"^[0-9() .+*/%-]+$")&&Regex.IsMatch(v,@"[+*/%-]")){
     using(var table=new DataTable()){table.Locale=CultureInfo.InvariantCulture;double result=Convert.ToDouble(table.Compute(v,""));if(!double.IsNaN(result)&&!double.IsInfinity(result))return result.ToString("G12");}
    }
   }catch{}return "";
  }
  string CurrentKey{get{return displayedTerm==input.Text.Trim()&&list.SelectedIndex>=0&&list.SelectedIndex<results.Length?results[list.SelectedIndex]:null;}}
  string PathNow{get{var selected=CurrentKey;return selected==null||answer!=""||actions.ContainsKey(selected)?null:selected;}}
  string answer="";
  public Finder(string title,string[] data):this(title,data,null){}
  internal Finder(string title,string[] data,Source<string> source):base(title,650,458){
   global=data==null&&source==null;
   if(global)source=recentFiles;
   Disposed+=delegate{if(warmFinder==this)warmFinder=null;if(finder==this)finder=null;};
   origin=source;lastSearch=watch.ElapsedMilliseconds;if(global&&host!=null)host.QueueWindows();
   loading=source!=null&&source.current==null;
   pool=data??(source==null?null:source.current)??new string[0];
   recent=global?pool:new string[0];
   input=Input(20,48,global?502:610);
   if(global)Btn("筛选  ▾",530,46,100,34,delegate{
    var m=MenuBox();foreach(string scope in new[]{"窗口","设置","应用","文件夹","文档","图片","pdf","dwg","xlsx"}){
     var key=scope;Act(m,key,delegate{string value=input.Text;Scope(ref value);input.Text=key+":"+value;input.Focus();input.SelectionStart=input.Text.Length;});
    }
    Act(m,"刷新    F5",ReloadSearch);m.Show(this,new Point(D(525),D(82)));
   });
   list=List(20,92,610,272);status=LabelAt("",20,369,611,36);
   list.DrawItem+=delegate(object s,DrawItemEventArgs e){
    if(e.Index<0||e.Index>=results.Length)return;string path=results[e.Index];
    Direct a;if(actions.TryGetValue(path,out a)){Row(e,a.name,a.category,true);return;}
    var it=catalog.FirstOrDefault(x=>x.path==path);
    Row(e,answer!=""?"=   "+answer:it==null?Path.GetFileName(path):it.label,answer!=""?"回车复制":it==null?Path.GetFileName(Path.GetDirectoryName(path)):it.note);
   };
   list.SelectedIndexChanged+=delegate{
    if(!updatingList)userSelected=true;
    Direct a;string key=CurrentKey;
    if(key!=null)status.Text=answer!=""?"回车复制结果":actions.TryGetValue(key,out a)?a.category+"   ·   "+a.name+"    ↵":key;
   };
   input.TextChanged+=delegate{launchAfterFilter=false;userSelected=false;if(!closed)Filter();};
   list.DoubleClick+=delegate{Launch();};
   KeyDown+=delegate(object s,KeyEventArgs e){
    if(e.KeyCode==Keys.F5){ReloadSearch();e.SuppressKeyPress=true;}
    else if(e.KeyCode==Keys.Enter){Launch();e.SuppressKeyPress=true;}
    else if((e.KeyCode==Keys.Up||e.KeyCode==Keys.Down)&&input.Focused&&results.Length>0){list.SelectedIndex=Math.Min(results.Length-1,Math.Max(0,list.SelectedIndex+(e.KeyCode==Keys.Up?-1:1)));e.SuppressKeyPress=true;}
    else if(e.KeyCode==Keys.Space&&(list.Focused||(input.Focused&&!e.Shift&&PathNow!=null))){Look();e.SuppressKeyPress=true;}
   };
   Btn("速览  Space",20,407,112,34,Look);
   Btn("打开位置",139,407,106,34,()=>{if(PathNow!=null)RevealFile(PathNow);});
   Btn("复制路径",252,407,99,34,()=>{if(PathNow!=null){Clipboard.SetText(PathNow);status.Text="已复制";}});
   Btn(title=="暂存"?"移出暂存":"暂存到岛",358,407,105,34,()=>{
    if(PathNow==null||answer!="")return;
    if(title=="暂存"){shelf.Remove(PathNow);pool=shelf.ToArray();Filter();}else{SaveShelf(new[]{PathNow});status.Text="已暂存，灵动岛中键取出";}
   });
   Btn(title=="暂存"?"复制全部文件":"打开    ↵",471,407,159,34,()=>{
    if(title!="暂存"){Launch();return;}
    var paths=new System.Collections.Specialized.StringCollection();
    foreach(var f in shelf.Where(f=>File.Exists(f)||Directory.Exists(f)))paths.Add(f);
    if(paths.Count>0){Clipboard.SetFileDropList(paths);status.Text="文件引用已复制，到目标位置按 Ctrl + V";}
   });
   list.MouseDown+=delegate(object s,MouseEventArgs e){start=e.Location;};
   list.MouseMove+=delegate(object s,MouseEventArgs e){
    if(e.Button!=MouseButtons.Left||Math.Abs(e.X-start.X)+Math.Abs(e.Y-start.Y)<11||!Local(PathNow))return;
    list.DoDragDrop(new DataObject(DataFormats.FileDrop,new[]{PathNow}),DragDropEffects.Copy|DragDropEffects.Link);
   };
   FormClosed+=delegate{closed=true;lastSearch=watch.ElapsedMilliseconds;if(finder==this)finder=null;};
   Shown+=delegate{input.Focus();Filter();if(source!=null)RefreshSource(source);if(global)Index();};
  }
  void Launch(){
   if(displayedTerm!=input.Text.Trim()){launchAfterFilter=true;return;}
   if(answer!=""){Clipboard.SetText(answer);Close();return;}var key=CurrentKey;Direct a;
   if(key!=null&&actions.TryGetValue(key,out a)){Close();a.execute();return;}
   var value=PathNow;if(value!=null){Close();PaintKit.Launch(value);}
  }
  void Look(){if(PathNow!=null&&answer=="")QuickLook.ShowItem(PathNow,MovePreview);}
  string displayedTerm="";
  bool filtering,launchAfterFilter,updatingList,userSelected;
  volatile int revision;
  int aliasVersion=-1;
  Record[] aliases,recentAliases;
  string[] aliasPaths;
  static bool Matches(string value,string[] words){
   foreach(var word in words)if(value.IndexOf(word,StringComparison.OrdinalIgnoreCase)<0)return false;
   return true;
  }
  string[] Search(int id,string term,string[] files,Item[] items,Record[] index,Dictionary<string,Direct> direct,string[] current,HashSet<string> removed){
   var words=term.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
   if(!global){
    var matched=new List<string>();
    foreach(string file in files){
     if(closed||id!=revision)return null;
     if(Matches(Path.GetFileName(file),words))matched.Add(file);
     if(matched.Count==1200)break;
    }
    return matched.ToArray();
   }
   if(aliases==null)aliases=items.Select(a=>new Record(a.path,a.extra){folder=a.folder}).ToArray();
   if(aliasPaths!=files){recentAliases=files.Select(x=>new Record(x)).ToArray();aliasPaths=files;}
   return Ranked(id,term,index,direct,current,removed);
  }
  async void Filter(){
   ++revision;
   if(filtering)return;
   filtering=true;
   try{
    while(!closed&&!IsDisposed){
     int id=revision;
     string term=input.Text.Trim(),calculation="";
     var direct=global&&term!=""?Commands():new Dictionary<string,Direct>();
     var current=global?arrived.ToArray():new string[0];
     var removed=global?new HashSet<string>(missing,StringComparer.OrdinalIgnoreCase):null;
     string[] next;
     if(term=="")next=global?current.Take(8).Concat(recent).Concat(quick.Select(x=>x.path)).Where(p=>!removed.Contains(p)).Distinct().Take(100).ToArray():pool.Take(1200).ToArray();
     else{
      var files=global?recent:pool;var index=cached;
      if(global&&aliasVersion!=catalogVersion){aliases=null;aliasVersion=catalogVersion;}
      var items=global&&aliases==null?catalog.ToArray():null;
      next=await Task.Run(delegate{
       calculation=Calc(term);
       return calculation.Length>0?new[]{"result"}:Search(id,term,files,items,index,direct,current,removed);
      });
     }
     if(closed||IsDisposed)return;
     if(id!=revision)continue;
     actions=direct;ApplyResults(term,calculation,next);
     if(launchAfterFilter){launchAfterFilter=false;if(ContainsFocus)Launch();}
     break;
    }
   }catch{if(!closed&&!IsDisposed)status.Text="搜索暂不可用";}
   finally{filtering=false;}
  }
  void ApplyResults(string term,string calculation,string[] next){
   bool sameTerm=displayedTerm==term;
   displayedTerm=term;
   if(answer==calculation&&results.Length>0&&results.SequenceEqual(next)){list.Invalidate();return;}
   string prior=!sameTerm||userSelected?CurrentKey:null;
   answer=calculation;results=next;
   updatingList=true;list.BeginUpdate();
   try{
    list.Items.Clear();list.Items.AddRange(results);
    if(results.Length>0)list.SelectedIndex=Math.Max(0,Array.IndexOf(results,prior));
    else status.Text=loading||global&&cached==null?"正在整理本地文件名…":"没有匹配项";
   }finally{list.EndUpdate();updatingList=false;}
  }
 }
}
