using System;
using System.Drawing;
using System.Windows.Forms;
using System.Linq;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Xml;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Windows.Storage;
using Windows.Storage.Streams;
using Windows.Data.Pdf;
partial class Dock{
 [ComImport,Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IShellPicture{[PreserveSig]int GetImage(Size size,int flags,out IntPtr bmp);}
 [DllImport("shell32.dll",CharSet=CharSet.Unicode)]static extern int SHCreateItemFromParsingName(string file,IntPtr bind,ref Guid id,[MarshalAs(UnmanagedType.Interface)]out IShellPicture item);
 [DllImport("winmm.dll",CharSet=CharSet.Unicode)]static extern int mciSendString(string command,StringBuilder result,int max,IntPtr cb);
 partial class QuickLook:DarkForm{
  PictureBox image;TextBox text;readonly string file;Label state;uint page,pages;
  PdfDocument pdf;bool movie,loading,closed;Button back,ahead;
  volatile int revision;
  // A slow shell provider can outlive its window. Bound work across reopened windows too.
  static readonly SemaphoreSlim slots=new SemaphoreSlim(2,2);
  sealed class PreviewData:IDisposable{
   public string status,body;public Bitmap picture;public bool video;
   public PdfDocument document;public uint count;
   public void Dispose(){if(picture!=null){picture.Dispose();picture=null;}}
  }
  static QuickLook view;
  Action<int> move;
  public static void ShowItem(string path,Action<int> browse=null){
   if(view!=null&&!view.IsDisposed){
    bool same=String.Equals(view.file,path,StringComparison.OrdinalIgnoreCase);view.Close();if(same)return;
   }
   if(!Finder.Local(path)){Notify("此入口没有本机预览");return;}
   view=new QuickLook(path){move=browse};
   if(testing)view.Location=new Point(-12000,-12000);
   view.Show();if(!testing){view.Activate();SetForegroundWindow(view.Handle);}
  }
  public QuickLook(string path):base("速览    ·    "+Path.GetFileName(path),754,602){
   file=path;image=new PictureBox{SizeMode=PictureBoxSizeMode.Zoom};Add(image,14,46,726,486);
   text=new TextBox{Multiline=true,ReadOnly=true,BorderStyle=BorderStyle.None,ScrollBars=ScrollBars.Vertical,Visible=false};
   Add(text,25,59,705,458);text.BringToFront();
   state=LabelAt("正在载入…",21,544,420,41);
   back=Btn("‹",459,545,45,35,()=>Flip(-1));ahead=Btn("›",512,545,45,35,()=>Flip(1));ahead.Visible=back.Visible=false;
   Btn("用默认应用打开",568,545,168,35,()=>{Close();PaintKit.Launch(file);});
   KeyDown+=delegate(object s,KeyEventArgs e){if(e.KeyCode==Keys.Space){e.SuppressKeyPress=true;Close();}else if((e.KeyCode==Keys.Up||e.KeyCode==Keys.Down)&&move!=null){
     e.SuppressKeyPress=true;var direction=e.KeyCode==Keys.Up?-1:1;
     BeginInvoke((Action)delegate{if(!closed)move(direction);});
    }else if(pages>0&&(e.KeyCode==Keys.Left||e.KeyCode==Keys.Right)){e.SuppressKeyPress=true;Flip(e.KeyCode==Keys.Left?-1:1);}};
   Load+=delegate{RequestPreview();};
   FormClosed+=delegate{ReleasePreview();};
  }
  protected override void Dispose(bool disposing){
   if(disposing)ReleasePreview();
   base.Dispose(disposing);
  }
  void ReleasePreview(){
   if(closed)return;
   closed=true;++revision;pdf=null;
   if(view==this)view=null;
   if(movie){mciSendString("close summitClip",null,0,IntPtr.Zero);movie=false;}
   if(image!=null&&image.Image!=null){var old=image.Image;image.Image=null;old.Dispose();}
  }
  void Flip(int delta){
   if(closed||pages==0)return;
   uint next=(uint)Math.Max(0,Math.Min((int)pages-1,(int)page+delta));
   if(next==page)return;
   page=next;RequestPreview();
  }
  // One reader per window. Key repeats replace the requested page, never queue bitmaps.
  async void RequestPreview(){
   if(closed)return;
   ++revision;state.Text="正在载入…";
   if(loading)return;
   loading=true;
   try{
    bool tryVideo=true;
    while(!closed){
     int id=revision;
     try{
      using(var data=await LoadPreview(id,page,pdf,tryVideo)){
       if(closed||IsDisposed||Disposing)return;
       if(id!=revision)continue;
       if(data.video&&!PlayVideo()){tryVideo=false;continue;}
       if(data.picture!=null){
        var old=image.Image;image.Image=data.picture;data.picture=null;
        if(old!=null)old.Dispose();
       }
       if(data.body!=null)Content(data.body);
       pdf=data.document;pages=data.count;
       back.Visible=ahead.Visible=pages>0;
       state.Text=data.status;
      }
     }catch(Exception){
      if(closed||IsDisposed||Disposing)return;
      if(id!=revision)continue;
      state.Text=pdf==null?"预览不可用，可用默认应用打开":"此页无法预览";
     }
     break;
    }
   }finally{loading=false;}
  }
  async Task<PreviewData> LoadPreview(int id,uint index,PdfDocument document,bool tryVideo){
   if(!await slots.WaitAsync(2500).ConfigureAwait(false))throw new TimeoutException();
   try{
    CheckRequest(id);
    return await Task.Run(delegate{
     var data=new PreviewData();
     try{
      CheckRequest(id);
      if(document==null)Read(data,id,tryVideo);else RenderPage(data,document,index,id);
      CheckRequest(id);
      return data;
     }catch(Exception ex){data.Dispose();if(id==revision)Log(ex);throw;}
    }).ConfigureAwait(false);
   }finally{slots.Release();}
  }
  void CheckRequest(int id){if(id!=revision)throw new OperationCanceledException();}
  // Signal completion immediately, instead of sleeping an extra timer tick on
  // every file-open, document-load, render and stream operation. Stay off the UI.
  void WaitForPreview(Task task,Windows.Foundation.IAsyncInfo job,int id){
   if(!task.IsCompleted){
    bool cancelled=false;
    var clock=System.Diagnostics.Stopwatch.StartNew();
    while(!task.Wait(35)){
     if(!cancelled&&(id!=revision||clock.ElapsedMilliseconds>=2400)){cancelled=true;job.Cancel();}
    }
   }
   CheckRequest(id);
   task.GetAwaiter().GetResult();
  }
  T ReadPreview<T>(Windows.Foundation.IAsyncOperation<T> job,int id){
   var completion=new TaskCompletionSource<bool>();
   job.Completed=delegate{completion.TrySetResult(true);};
   WaitForPreview(completion.Task,job,id);
   return job.GetResults();
  }
  void RenderPage(PreviewData data,PdfDocument document,uint index,int id){
   using(var p=document.GetPage(index))using(var stream=new InMemoryRandomAccessStream()){
    var opt=new PdfPageRenderOptions{DestinationWidth=1400};if(p.Size.Height>p.Size.Width)opt=new PdfPageRenderOptions{DestinationHeight=1550};
    var job=p.RenderToStreamAsync(stream,opt);
    var completion=new TaskCompletionSource<bool>();
    job.Completed=delegate{completion.TrySetResult(true);};
    WaitForPreview(completion.Task,job,id);job.GetResults();
    if(stream.Size>24000000)throw new IOException();
    stream.Seek(0);
    using(var reader=new DataReader(stream.GetInputStreamAt(0))){
     Windows.Foundation.IAsyncOperation<uint> read=reader.LoadAsync((uint)stream.Size);
     var buf=new byte[ReadPreview(read,id)];reader.ReadBytes(buf);
     using(var memory=new MemoryStream(buf))data.picture=Decode(memory);
    }
    data.document=document;data.count=document.PageCount;
    data.status="PDF     "+(index+1)+" / "+data.count+"    ·    ←  → 翻页";
   }
  }
  static Bitmap Decode(Stream s){
   using(var src=Image.FromStream(s,false,false)){
    if((long)src.Width*src.Height>42000000)throw new IOException();
    double q=Math.Min(1,1700d/Math.Max(src.Width,src.Height));
    return new Bitmap(src,Math.Max(1,(int)(src.Width*q)),Math.Max(1,(int)(src.Height*q)));
   }
  }
  void Content(string data){text.Text=data;text.Visible=true;text.BringToFront();text.SelectionLength=0;}
  string Office(int id){
   using(var zip=ZipFile.OpenRead(file)){
    var s=new StringBuilder();
    foreach(var part in zip.Entries.Where(x=>x.FullName=="word/document.xml"||x.FullName=="xl/sharedStrings.xml"||x.FullName.StartsWith("ppt/slides/slide")&&x.FullName.EndsWith(".xml")).Take(15)){
     CheckRequest(id);if(s.Length>=30000)break;
     if(part.Length>6000000)continue;
     using(var input=part.Open())using(var reader=XmlReader.Create(input,new XmlReaderSettings{XmlResolver=null,DtdProcessing=DtdProcessing.Prohibit,MaxCharactersInDocument=6000000})){
      while(s.Length<30000&&reader.Read()){
       CheckRequest(id);
       if(reader.NodeType==XmlNodeType.Text)s.Append(reader.Value,0,Math.Min(reader.Value.Length,30000-s.Length));
       if(reader.NodeType==XmlNodeType.EndElement&&(reader.LocalName=="p"||reader.LocalName=="si"))s.AppendLine();
      }
     }
    }
    return s.ToString();
   }
  }
  Bitmap Thumbnail(){
   IShellPicture item=null;IntPtr bmp=IntPtr.Zero;Guid id=typeof(IShellPicture).GUID;
   try{
    if(SHCreateItemFromParsingName(file,IntPtr.Zero,ref id,out item)!=0||item.GetImage(new Size(1024,800),8,out bmp)!=0)return null;
    return Image.FromHbitmap(bmp);
   }finally{if(bmp!=IntPtr.Zero)DeleteObject(bmp);if(item!=null)Marshal.ReleaseComObject(item);}
  }
  // Only the MCI child window needs access to the live PictureBox handle.
  bool PlayVideo(){
   movie=mciSendString("open \""+file+"\" type mpegvideo alias summitClip style child parent "+image.Handle.ToInt64(),null,0,IntPtr.Zero)==0;
   if(!movie)return false;
   mciSendString("put summitClip window at 0 0 "+image.Width+" "+image.Height,null,0,IntPtr.Zero);
   if(mciSendString("setaudio summitClip off",null,0,IntPtr.Zero)==0&&mciSendString("play summitClip",null,0,IntPtr.Zero)==0)return true;
   mciSendString("close summitClip",null,0,IntPtr.Zero);movie=false;return false;
  }
  void Read(PreviewData data,int id,bool tryVideo){
   if(Directory.Exists(file)){data.body=String.Join(Environment.NewLine,Finder.Children(file,200).Select(x=>Path.GetFileName(x)));data.status="文件夹 · 最近修改";return;}
   var f=new FileInfo(file);if(!f.Exists){data.status="未找到此文件";return;}
   if((f.Attributes&System.IO.FileAttributes.Offline)!=0){data.status="此文件未保存在本机";return;}
   var ext=f.Extension.ToLowerInvariant();data.status=ext.TrimStart('.').ToUpperInvariant()+"   ·   "+(f.Length/1024d).ToString("N0")+" KB";
   CheckRequest(id);
   if(ext==".pdf"){
    var source=ReadPreview(StorageFile.GetFileFromPathAsync(file),id);
    var document=ReadPreview(PdfDocument.LoadFromFileAsync(source),id);
    RenderPage(data,document,0,id);return;
   }
   if(new[]{".txt",".md",".csv",".log",".cs",".py",".cpp",".json",".xml",".html"}.Contains(ext)){
    using(var reader=new StreamReader(file,true)){char[] buf=new char[48000];data.body=new string(buf,0,reader.Read(buf,0,buf.Length));}return;
   }
   if(new[]{".docx",".pptx",".xlsx"}.Contains(ext)){var str=Office(id);if(!String.IsNullOrWhiteSpace(str)){data.body=str;data.status+="    ·   文本摘录";return;}}
   if(tryVideo&&new[]{".mp4",".avi",".wmv",".mov",".m4v"}.Contains(ext)&&!file.Contains("\"")){
    data.video=true;data.status+="    ·   静音预览";return;
   }
   CheckRequest(id);data.picture=Thumbnail();
   if(data.picture!=null){data.status+="    ·   系统缩略图";return;}
   CheckRequest(id);
   if(new[]{".jpg",".jpeg",".bmp",".png",".gif"}.Contains(ext)&&f.Length<30000000){using(var stream=File.OpenRead(file))data.picture=Decode(stream);return;}
   data.body=f.Name+Environment.NewLine+Environment.NewLine+"修改时间   "+f.LastWriteTime+Environment.NewLine+f.DirectoryName;data.status+="    ·   无可用预览，显示文件信息";
  }
 }
}
