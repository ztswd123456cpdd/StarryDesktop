using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

class Item {
 public string label, extra, path, category, note;
 public bool folder;
 public Item(string l,string p,string c,string e,string n) {
  label=l; path=p; category=c; extra=e+" "+l+" "+Path.GetFileName(p); note=n; folder=!String.IsNullOrEmpty(p)&&Directory.Exists(p);
 }
 public bool Matches(string term) {return term.Trim().Split(new char[]{' '},StringSplitOptions.RemoveEmptyEntries).All(v=>extra.IndexOf(v,StringComparison.OrdinalIgnoreCase)>=0);}
}
class Catalog {
 public List<Item> items=new List<Item>();
 public string desktop=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
 public string root=AppDomain.CurrentDomain.BaseDirectory;
 public string favs;
 public List<string> pins=new List<string>();
 public Catalog() {
  string user=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
  favs=Path.Combine(root,"favorites.txt");
  string shared=Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);
  string docs=Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
  string[] specs={
   "学习|学习|study","项目|项目|project","Code|工程|代码","Python|工程|编程",
   "Word|办公|文档 wd","Excel|办公|表格 xls","PowerPoint|办公|ppt 演示 幻灯片",
   "Google Chrome|应用|谷歌 浏览器 gg|Chrome","微信|应用|wx weixin","WPS Office|办公|wps",
   "AutoCAD|工程|绘图 cad","COMSOL|工程|仿真","SOLIDWORKS|工程|建模","MATLAB|工程|数学 计算"
  };
  foreach(string dir in new[]{desktop,shared,Path.Combine(desktop,"软件快捷方式")}){
   if(!Directory.Exists(dir))continue;
   foreach(string p in Directory.GetFileSystemEntries(dir)){
    FileAttributes a;try{a=File.GetAttributes(p);}catch{continue;}
    if((a & (FileAttributes.Hidden|FileAttributes.System))!=0)continue;
    bool isdir=(a&FileAttributes.Directory)!=0;
    string ext=Path.GetExtension(p).ToLowerInvariant();
    bool link=!isdir && (ext==".lnk"||ext==".url");
    if(!isdir&&!link&&!new[]{".pdf",".docx",".doc",".xlsx",".xls",".ppt",".pptx",".txt",".md",".html",".png",".jpg",".jpeg",".dwg",".zip",".7z"}.Contains(ext))continue;
    string name=isdir?Path.GetFileName(p):Path.GetFileNameWithoutExtension(p);
    string spec=specs.FirstOrDefault(s=>s.StartsWith(name+"|",StringComparison.OrdinalIgnoreCase));
    string[] data=(spec??(name+"|"+(link?"应用":"文件")+"|")).Split('|');
    items.Add(new Item(data.Length>3?data[3]:name,p,data[1],data[2],isdir?"文件夹":link?"应用":ext.TrimStart('.').ToUpperInvariant()));
   }
  }
  foreach(string s in new[]{"桌面|"+desktop+"|desktop zm","下载|"+Path.Combine(user,"Downloads")+"|download xz","文档|"+docs+"|docs wd","图片|"+Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)+"|tp"}){
    string[] v=s.Split('|');if(Directory.Exists(v[1]))items.Add(new Item(v[0],v[1],"文件",v[2],"文件夹"));
  }
  if(!items.Any(i=>i.label=="Chrome")){
   string chrome=new[]{Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"Google Chrome.lnk"),Path.Combine(user,@"AppData\Local\Google\Chrome\Application\chrome.exe"),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),"Google Chrome.lnk")}.FirstOrDefault(File.Exists);
   if(chrome!=null)items.Add(new Item("Chrome",chrome,"应用","谷歌 浏览器 gg","应用"));
  }
  items.Add(new Item("回收站","shell:RecycleBinFolder","文件","hsz recycle","系统"));
  items.Add(new Item("此电脑","shell:MyComputerFolder","文件","cdn drives","系统"));
  items.Add(new Item("记事本",Path.Combine(Environment.SystemDirectory,"notepad.exe"),"应用","notepad jsb","工具"));
  items.Add(new Item("计算器",Path.Combine(Environment.SystemDirectory,"calc.exe"),"应用","jsq calculator","工具"));
  items.Add(new Item("截图工具",@"shell:AppsFolder\Microsoft.ScreenSketch_8wekyb3d8bbwe!App","应用","jt snip 截屏","工具"));
  if(File.Exists(root+"unresolved.txt"))foreach(string line in File.ReadAllLines(root+"unresolved.txt")){
   var part=line.Split('|');if(part.Length==2&&!File.Exists(part[1]))foreach(Item item in items.Where(x=>x.path==part[0]))item.note="目标失效";
  }
  if(File.Exists(favs))pins.AddRange(File.ReadAllLines(favs).Where(k=>items.Any(x=>x.path==k)).Distinct());
  else foreach(string l in new[]{"桌面","下载","文档","图片","此电脑","计算器","截图工具","Chrome","Word","PowerPoint","微信"}){
    Item v=items.FirstOrDefault(x=>x.label==l);if(v!=null)pins.Add(v.path);
  }
 }
 public void Toggle(Item i){
  if(pins.Contains(i.path))pins.Remove(i.path);else pins.Add(i.path);
  File.WriteAllLines(favs,pins);
 }
 public List<Item> Find(string category,string query){
  if(query.Trim().Length>0)return items.Where(i=>i.Matches(query)).OrderByDescending(i=>i.label.StartsWith(query.Trim(),StringComparison.OrdinalIgnoreCase)).ThenByDescending(i=>pins.Contains(i.path)).ThenBy(i=>i.label.Length).ToList();
  if(category=="常用")return pins.Select(k=>items.First(x=>x.path==k)).ToList();
  return items.Where(i=>category=="全部" || i.category==category).OrderByDescending(i=>i.folder).ThenBy(i=>i.label).ToList();
 }
}


class PaintKit {
 public static Color C(string hex){return ColorTranslator.FromHtml("#"+hex);}
 public static GraphicsPath Shape(float x,float y,float w,float h,float r){
  float d=r*2;var a=new GraphicsPath();a.AddArc(x,y,d,d,180,90);a.AddArc(x+w-d,y,d,d,270,90);a.AddArc(x+w-d,y+h-d,d,d,0,90);a.AddArc(x,y+h-d,d,d,90,90);a.CloseFigure();return a;
 }
 public static void Round(Graphics g,Color c,float x,float y,float w,float h,float r){
  using(var p=Shape(x,y,w,h,r))using(var b=new SolidBrush(c))g.FillPath(b,p);
 }
 public static void Txt(Graphics g,string v,float x,float y,float w,float h,float size,Color c,bool bold=false,bool center=false,string face="Microsoft YaHei UI"){
  using(var ft=new Font(face,size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
  using(var b=new SolidBrush(c))
  using(var fmt=new StringFormat(){LineAlignment=StringAlignment.Center,Alignment=center?StringAlignment.Center:StringAlignment.Near,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap})
   g.DrawString(v,ft,b,new RectangleF(x,y,w,h),fmt);
 }
 public static void Glyph(Graphics g,string v,float cx,float cy,float size,Color c){Txt(g,v,cx-size,cy-size,size*2,size*2,size,c,false,true,"Segoe MDL2 Assets");}
 public static void Summit(Graphics g,float x,float y,float s,Color ink){
  var state=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(s,s);
  using(var p=new Pen(ink,1.75f){LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round}){
   g.DrawLines(p,new PointF[]{new PointF(-14,8),new PointF(-5,-5),new PointF(-1,1),new PointF(5,-10),new PointF(15,8),new PointF(-7,8)});
   g.DrawLines(p,new PointF[]{new PointF(1,-3),new PointF(5,0),new PointF(9,-3)});
  }g.Restore(state);
 }
 // Shell handlers for a shortcut or a settings URI can block for hundreds of
 // milliseconds. Keep COM in an STA, without tying up the desktop message loop.
 public static void Launch(string path,string arguments=null){
  var worker=new System.Threading.Thread(delegate(){
   try{
    var info=path.StartsWith("shell:")?new ProcessStartInfo("explorer.exe",path):new ProcessStartInfo(path,arguments??"");
    info.UseShellExecute=true;
    using(var launched=Process.Start(info)){}
   }catch(Exception ex){MessageBox.Show("无法打开 "+path+"\n"+ex.Message,"雪峰工作台");}
  });
  worker.SetApartmentState(System.Threading.ApartmentState.STA);
  worker.Start();
 }
 public static void TileIcon(Graphics g,Item it,int x,int y,bool hi){
  var ink=hi?Color.White:C("476989");string label=it.label;
  if(it.note=="目标失效"){Glyph(g,"\uE7BA",x,y,17,hi?Color.White:C("AD5834"));return;}
  if(label=="下载"||label=="桌面"||label=="微信"||label=="Codex"||label=="Chrome"){Glyph(g,IconFor(label=="Chrome"?"浏览器":label),x,y,17,ink);return;}
  if(it.folder){
   using(var pen=new Pen(ink,1.4f){LineJoin=LineJoin.Round}){
    g.DrawPolygon(pen,new Point[]{new Point(x-9,y-7),new Point(x-2,y-7),new Point(x+1,y-4),new Point(x+9,y-4),new Point(x+9,y+7),new Point(x-9,y+7)});
    g.DrawLine(pen,x-8,y-2,x+8,y-2);
   }return;
  }
  string[] tags={"AutoCAD|A|B53449","SOLIDWORKS|SW|BB4337","COMSOL|C|136D9C","MATLAB|M|B15326","Word|W|2158A6","PowerPoint|P|B74121","Excel|X|217156","Photoshop|Ps|1A5C8C","After Effects|Ae|6253A6","Premiere Pro|Pr|6F51A8","QQ|Q|2E445D","Steam|S|20364D"};
  foreach(var rule in tags){var a=rule.Split('|');if(a[0]==label){
   Round(g,C(a[2]),x-14,y-14,28,28,8);Txt(g,a[1],x-16,y-14,32,27,a[1].Length==1?17:13,Color.White,true,true,"Segoe UI");return;
  }}
  string icon=label=="回收站"?"\uE74D":it.note=="应用"?IconFor(it.category):"\uE8A5";Glyph(g,icon,x,y,17,ink);
 }
 public static string IconFor(string k){
  switch(k){case "学习":return "\uE736";case "项目":return "\uE8F1";case "工程":return "\uE943";case "办公":return "\uE821";case "应用":return "\uECAA";case "桌面":return "\uE7F4";case "下载":return "\uE896";case "浏览器":return "\uE774";case "微信":return "\uE8BD";case "Codex":return "\uE943";default:return "\uE8B7";}
 }
}
class Board:Form {
 Catalog cat=new Catalog(); TextBox search=new TextBox(); string[] tabs={"常用","学习","项目","工程","办公","应用","文件","全部"};
 int tab=0,selected=0,page=0,hover=-1,hotTab=-1;
 float scale; List<Item> rows; const int pagesize=16;
 Color ink=PaintKit.C("18283A"),muted=PaintKit.C("607387"),fog=PaintKit.C("EFF3F7"),ice=PaintKit.C("DBE7F0");
 bool ready=false;
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr handle,int msg,IntPtr w,string s);
 public Board(string open){
  tab=Math.Max(0,Array.IndexOf(tabs,open));
  Text="雪峰工作台"; ShowInTaskbar=true; Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath); FormBorderStyle=FormBorderStyle.None; BackColor=fog; DoubleBuffered=true;
  StartPosition=FormStartPosition.Manual;AutoScaleMode=AutoScaleMode.None;KeyPreview=true;
  var area=Screen.FromPoint(Cursor.Position).WorkingArea;
  using(Graphics g=CreateGraphics())scale=Math.Min(g.DpiX/96f,Math.Min((area.Width-40)/800f,(area.Height-40)/526f));
  ClientSize=new Size(S(800),S(526)); Location=new Point(area.Left+(area.Width-Width)/2,area.Top+(area.Height-Height)/2);
  using(var path=PaintKit.Shape(0,0,Width,Height,S(22)))Region=new Region(path);
  search.Font=new Font("Microsoft YaHei UI",S(15),FontStyle.Regular,GraphicsUnit.Pixel);search.BackColor=Color.White;search.ForeColor=ink;search.BorderStyle=BorderStyle.None;search.Bounds=new Rectangle(S(74),S(87),S(637),S(28));
  Controls.Add(search);SendMessage(search.Handle,0x1501,new IntPtr(1),"搜索全部入口，试试 cad、pdf、ppt 或 微信");
  search.TextChanged+=delegate{RefreshRows();};
  Shown+=delegate{BringToFront();Activate();search.Focus();ready=true;};
  Deactivate+=delegate{if(ready)Close();};RefreshRows();
 }
 int S(int i){return (int)Math.Round(i*scale);}
 void RefreshRows(){rows=cat.Find(tabs[tab],search.Text);page=0;selected=0;hover=-1;Invalidate();}
 int Pages(){return Math.Max(1,(rows.Count+pagesize-1)/pagesize);}
 void Change(int t){tab=(t+tabs.Length)%tabs.Length;search.Clear();RefreshRows();search.Focus();}
 void Page(int p){page=(p+Pages())%Pages();selected=page*pagesize;hover=-1;Invalidate();}
 void MoveSelection(int d){if(rows.Count==0)return;selected=(selected+d+rows.Count)%rows.Count;page=selected/pagesize;hover=-1;Invalidate();}
 void Open(int i){if(i>=0&&i<rows.Count){if(rows[i].note=="目标失效"){System.Media.SystemSounds.Beep.Play();return;}string p=rows[i].path;ready=false;Hide();PaintKit.Launch(p);Close();}}
 protected override bool ProcessCmdKey(ref Message msg,Keys key){
  switch(key){
   case Keys.Escape:Close();return true;
   case Keys.Enter:Open(selected);return true;
   case Keys.Tab:Change(tab+1);return true;
   case Keys.Shift|Keys.Tab:Change(tab-1);return true;
   case Keys.PageDown:Page(page+1);return true;case Keys.PageUp:Page(page-1);return true;
   case Keys.Down:MoveSelection(4);return true;case Keys.Up:MoveSelection(-4);return true;
   case Keys.Left:if(search.TextLength==0 || search.SelectionStart==0){MoveSelection(-1);return true;}break;
   case Keys.Right:if(search.TextLength==0 || search.SelectionStart==search.TextLength){MoveSelection(1);return true;}break;
  }
  return base.ProcessCmdKey(ref msg,key);
 }
 protected override void OnMouseWheel(MouseEventArgs e){Page(page+(e.Delta<0?1:-1));}
 int Tile(int x,int y){
  x-=26;y-=184;if(x<0||y<0||x>=752||y>=288||x%188>=180||y%72>=64)return -1;
  int i=page*pagesize+x/188+(y/72)*4;return i<rows.Count?i:-1;
 }
 int TabAt(int x,int y){return x>=26&&x<26+8*71&&y>=132&&y<166?(x-26)/71:-1;}
 protected override void OnMouseMove(MouseEventArgs e){
  int x=(int)(e.X/scale),y=(int)(e.Y/scale);
  int t=Tile(x,y),a=TabAt(x,y);
  if(hover!=t||hotTab!=a){hover=t;hotTab=a;Invalidate();}
  Cursor=(t>=0||a>=0||(y<60&&x>726)||(x>680&&y>=474)||(x>710&&y>74&&y<120))?Cursors.Hand:Cursors.Default;
 }
 protected override void OnMouseLeave(EventArgs e){hover=hotTab=-1;Invalidate();}
 protected override void OnMouseDown(MouseEventArgs e){
  int x=(int)(e.X/scale),y=(int)(e.Y/scale),t=Tile(x,y),a=TabAt(x,y);
  if(t>=0){
   if(e.Button==MouseButtons.Right){try{cat.Toggle(rows[t]);if(tab==0 && search.TextLength==0)RefreshRows();Invalidate();}catch(Exception){System.Media.SystemSounds.Beep.Play();}return;}
   if(e.Button==MouseButtons.Left)Open(t);return;
  }
  if(a>=0)Change(a);else if(y<60&&x>726)Close();else if(x>680&&y>=474)Page(page+(x<730?-1:1));else if(y>=74&&y<120){if(x>710)search.Clear();search.Focus();}
 }
 public void Render(Graphics g,float z){
  g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;g.ScaleTransform(z,z);
  PaintKit.Round(g,fog,0,0,800,526,22);
  PaintKit.Round(g,ink,26,20,38,38,12);PaintKit.Summit(g,45,39,.88f,Color.White);
  PaintKit.Txt(g,"雪峰工作台",75,16,144,42,20,ink,true);
  PaintKit.Txt(g,"S T A R R Y    /    V 7",201,20,192,38,11,muted,false,false,"Segoe UI");
  PaintKit.Txt(g,DateTime.Now.ToString("M 月 d 日    dddd",System.Globalization.CultureInfo.GetCultureInfo("zh-CN")),553,21,172,36,13,muted,false,true);
  PaintKit.Glyph(g,"\uE8BB",754,39,15,muted);
  PaintKit.Round(g,Color.White,26,73,746,49,14);PaintKit.Glyph(g,"\uE721",50,98,18,muted);
  if(search.TextLength>0)PaintKit.Glyph(g,"\uE894",746,98,14,muted);
  for(int i=0;i<tabs.Length;i++){
   bool chosen=i==tab&&search.TextLength==0;float left=26+71*i;
   if(chosen||hotTab==i)PaintKit.Round(g,chosen?ink:ice,left,134,63,31,11);
   PaintKit.Txt(g,tabs[i],left,133,63,32,14,chosen?Color.White:ink,chosen,true);
  }
  PaintKit.Txt(g,(search.TextLength==0?"共 ":"匹配 ")+rows.Count+" 项",681,133,91,32,13,muted,false,true);
  for(int i=page*pagesize;i<Math.Min(rows.Count,(page+1)*pagesize);i++){
   Item it=rows[i];int j=i%pagesize,x=26+j%4*188,y=184+j/4*72;
   bool hi=(hover==-1?selected:hover)==i;
   PaintKit.Round(g,hi?PaintKit.C("24394F"):Color.White,x,y,180,64,14);
   PaintKit.Round(g,hi?PaintKit.C("3C556D"):PaintKit.C("EAF0F6"),x+11,y+15,34,34,10);
   PaintKit.TileIcon(g,it,x+28,y+32,hi);
   PaintKit.Txt(g,it.label,x+53,y+9,120,25,13.5f,hi?Color.White:ink,true);
   PaintKit.Txt(g,it.note==it.category?it.note:it.category+"  /  "+it.note,x+53,y+33,103,21,11.5f,hi?ice:muted);
   if(cat.pins.Contains(it.path))PaintKit.Glyph(g,"\uE718",162+x,45+y,10,hi?ice:muted);
  }
  if(rows.Count==0)PaintKit.Txt(g,search.TextLength>0?"没找到匹配项，试试更短的关键词":"右键点击其他分类里的入口，就能固定到常用",20,254,760,114,16,muted,false,true);
  PaintKit.Txt(g,"右键固定或取消   ·   Tab 切换分类   ·   回车打开   ·   Esc 关闭",26,478,545,34,12,muted);
  PaintKit.Txt(g,(page+1)+"   /   "+Pages(),590,478,85,34,13,ink,false,true);
  for(int i=0;i<2;i++){PaintKit.Round(g,Color.White,687+i*45,478,39,33,10);PaintKit.Glyph(g,i==0?"\uE76B":"\uE76C",706+i*45,495,13,Pages()>1?ink:muted);}
 }
 protected override void OnPaint(PaintEventArgs e){Render(e.Graphics,scale);}
 public void Preview(){using(var bmp=new Bitmap(Width,Height)){DrawToBitmap(bmp,ClientRectangle);bmp.Save("Board.png");}}
}
