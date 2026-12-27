using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Globalization;
partial class Dock{
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]struct SHINFO{public IntPtr icon;public int idx;public uint attr;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] public string display;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=80)]public string type;}
 [DllImport("shell32.dll",CharSet=CharSet.Unicode)]static extern IntPtr SHGetFileInfo(string path,uint attr,ref SHINFO info,uint size,uint flags);
 [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr h);
 [DllImport("shell32.dll",CharSet=CharSet.Unicode)]static extern uint ExtractIconEx(string path,int index,out IntPtr large,IntPtr small,uint n);
 static Dictionary<string,Bitmap> cache=new Dictionary<string,Bitmap>();
 static readonly Dictionary<string,long> touched=new Dictionary<string,long>();
 static void DropIcon(string key){
  Bitmap icon;if(cache.TryGetValue(key,out icon)&&icon!=null)icon.Dispose();
  cache.Remove(key);touched.Remove(key);
 }
 static List<Item> quick;
 static string[] tabs={"桌面","常用","文件","应用"};
 static string[] apps={"工作台","桌面","此电脑","文档","图片","计算器","截图工具","资源管理器","记事本","下载","回收站","设置"};
 int page,tab,taskPage;
 List<Item> group=new List<Item>();
 static void DrawIcon(Graphics g,Item it,float x,float y,float size){
  var name=it.label;
  if(name=="工作台"){R(g,Color.FromArgb(235,245,255),x-size/2,y-size/2,size,size,10);PaintKit.Summit(g,x,y,size/37,Color.FromArgb(13,37,61));return;}
  if(name=="设置"||name=="回收站"||name=="下载"||name=="桌面"||name=="此电脑"){
   string code=name=="设置"?"\uE713":name=="下载"?"\uE896":name=="回收站"?"\uE74D":name=="此电脑"?"\uE7F4":"\uE8B7";
   if(name=="桌面"){R(g,Color.FromArgb(252,186,44),x-size*.48f,y-size*.34f,size*.42f,size*.26f,3);R(g,Color.FromArgb(255,210,80),x-size*.48f,y-size*.26f,size*.96f,size*.62f,4);R(g,Color.FromArgb(50,144,232),x-size*.28f,y+size*.06f,size*.56f,size*.22f,1);return;}
   if(name=="下载"){Dot(g,x,y,size*.45f,Color.FromArgb(54,153,230));}I(g,code,x,y,size*(name=="下载"?.61f:.79f),white);return;
  }
  if(name=="Codex"){R(g,Color.FromArgb(240,249,255),x-size/2,y-size/2,size,size,10);I(g,"\uE943",x,y,size*.67f,Color.FromArgb(19,49,85));return;}
  string key=it.folder?"folder":it.path;
  if(!cache.ContainsKey(key)){
   Bitmap bmp=null;var sh=new SHINFO();
   try{
    if(it.folder ||(Path.IsPathRooted(it.path)&&!it.path.StartsWith(@"\\")&&!it.path.EndsWith(".url",StringComparison.OrdinalIgnoreCase))){
     if(it.path.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase)){
      var source=new SHINFO();SHGetFileInfo(it.path,0,ref source,(uint)Marshal.SizeOf(typeof(SHINFO)),0x1000);
      if(!String.IsNullOrEmpty(source.display)&&Path.IsPathRooted(source.display)&&source.display.Length>2&&source.display[1]==':'&&File.Exists(source.display))ExtractIconEx(source.display,source.idx,out sh.icon,IntPtr.Zero,1);
     }
     if(sh.icon==IntPtr.Zero)SHGetFileInfo(it.folder?"folder":it.path,it.folder?16u:0u,ref sh,(uint)Marshal.SizeOf(typeof(SHINFO)),it.folder?0x110u:0x100u);
     if(sh.icon!=IntPtr.Zero)using(var icon=Icon.FromHandle(sh.icon)){bmp=icon.ToBitmap();}
    }
   }catch{}finally{if(sh.icon!=IntPtr.Zero)DestroyIcon(sh.icon);}
   if(cache.Count>=156)foreach(var keyToDrop in touched.OrderBy(i=>i.Value).Take(36).Select(i=>i.Key).ToArray())DropIcon(keyToDrop);
   cache[key]=bmp;
  }
  touched[key]=watch.ElapsedMilliseconds;var pic=cache[key];if(pic==null){I(g,PaintKit.IconFor(it.category),x,y,size*.78f,white);return;}
  g.DrawImage(pic,x-size/2,y-size/2,size,size);
 }
 void Files(Graphics g){
  string d=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),p=Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);
  group=(tab==0?catalog.Where(i=>Path.GetDirectoryName(i.path)==d||Path.GetDirectoryName(i.path)==p).OrderBy(i=>i.note=="目标失效"?4:i.folder?0:i.note=="应用"?2:1).ToList():
         tab==1?quick:tab==2?catalog.Where(i=>i.note!="应用"&&i.note!="目标失效"&&i.note!="工具").ToList():catalog.Where(i=>!i.folder&&(i.note=="应用"||i.note=="工具")).ToList());
  page=Math.Min(page,Math.Max(0,(group.Count-1)/49));
  I(g,"\uECA5",24,31,17,white);
  for(int i=0;i<4;i++){int x=43+i*61;if(i==tab||zoom==50+i)R(g,A(i==tab?43:23),x,15,54,31,10);
   T(g,tabs[i],x,14,54,31,13.2f,i==tab?white:light,i==tab,true);}
  I(g,"\uE721",344,30,17,white);Line(g,18,58,w-18,58,A(37));
  for(int j=0;j<49;j++){
   int n=page*49+j;if(n>=group.Count)break;var item=group[n];
   float x=36+(j%7)*51,y=85+(j/7)*67;
   if(zoom==j){R(g,A(37),x-25,y-20,50,65,11);}
   DrawIcon(g,item,x,y,zoom==j?34:29);
   if(item.note=="目标失效")Dot(g,x+12,y-10,4,Color.Orange);
   string label=item.label;
   switch(label){
    case "PowerPoint":label="PPT";break;
    case "AutoCAD":label="CAD";break;
    case "WPS Office":label="WPS";break;
   }
   if(label.Length>9)label=label.Substring(0,8)+"…";
   using(var ft=new Font("Microsoft YaHei UI",label=="COMSOL"?9.4f:10.5f,FontStyle.Regular,GraphicsUnit.Pixel))
   using(var f=new StringFormat(){Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Near,Trimming=StringTrimming.EllipsisCharacter})
   using(var b=new SolidBrush(white))g.DrawString(label,ft,b,new RectangleF(x-25,y+17,50,30),f);
  }
  Line(g,18,537,w-18,537,A(40));int count=(group.Count+48)/49;
  I(g,"\uE838",25,556,14,light);
  T(g,zoom>=0&&zoom<49&&page*49+zoom<group.Count?(group[page*49+zoom].note=="目标失效"?"目标失效  ·  ":"")+Path.GetFileNameWithoutExtension(group[page*49+zoom].path):"打开桌面   ·   "+group.Count+" 项",39,542,235,26,11.7f,light);
  if(count>1){I(g,"\uE76B",286,556,12,light);S(g,(page+1)+" / "+count,298,541,42,27,12,white,false,true);I(g,"\uE76C",353,556,12,light);}
 }
 void Bar(Graphics g){Magnify(g);}
 float Pos(int i){return lead+28+i*43+(i>0?9:0)+(i>=apps.Length-3?9:0);}
 int Hit(float x,float y){
  if(kind==6&&y<32)return -1;
  if(kind==6){int control=SystemHit(x);if(control>=0)return control;}
  if(kind==6)for(int i=0;i<apps.Length;i++)if(Math.Abs(x-Pos(i))<=21)return i;
  if(kind==0){
   if(y<55&&x>=43&&x<286)return 50+(int)((x-43)/61);
   if(y<56&&x>310)return 54;
   if(y>=66&&y<537&&x>=10.5f&&x<367.5f)return (int)((y-66)/67)*7+(int)((x-10.5f)/51);
   if(y>=537)return x>315?56:x>267?55:57;
  }
  if(kind==5&&y>126)return x<159?1:x>219?3:2;
  return -1;
 }
 protected override void OnMouseMove(MouseEventArgs e){
  if(Drag())return;
  px=e.X/z;py=e.Y/z;int i=Hit(px,py);bool change=zoom!=i;zoom=i;Bounce(i>=StartKey?-1:i);if(kind==6&&change)Hover(i);if(kind==0&&change){UnregisterHotKey(Handle,5);if(HoverItem()!=null&&DesktopExposed())RegisterHotKey(Handle,5,0x4000,32);}
  if(change||((opt.glow||kind==6)&&!quiet&&!covered&&watch.ElapsedMilliseconds-lastPaint>(kind==6?18:45))){
   UpdateBar();lastPaint=watch.ElapsedMilliseconds;
  }
  Cursor=Cursors.Hand;
 }
 protected override void OnMouseLeave(EventArgs e){
  if(kind==0)UnregisterHotKey(Handle,5);if(kind==6)Hover(-1);if(moving)return;px=py=-1;zoom=-1;Bounce(-1);UpdateBar();
 }
 void Page(int delta){int total=Math.Max(1,(group.Count+48)/49);page=(page+total+delta)%total;zoom=-1;UpdateBar();}
 protected override void OnMouseWheel(MouseEventArgs e){if((ModifierKeys&Keys.Control)!=0){ResizeCard(e.Delta<0?-5:5);return;}if(kind==6)Roll(Hit(e.X/z,e.Y/z),e.Delta);if(kind==0)Page(e.Delta<0?1:-1);if(kind==4){taskPage=Math.Max(0,Math.Min((todo.Count-1)/4,taskPage+(e.Delta<0?1:-1)));UpdateBar();}}
 protected override void OnMouseUp(MouseEventArgs e){
  try{
   if(Release())return;float x=e.X/z,y=e.Y/z;int i=Hit(x,y);bool right=e.Button==MouseButtons.Right;
   if(kind==6){BarClick(i,e.Button);return;}
   if(kind==0&&right&&HoverItem()!=null){FileMenu(HoverItem());return;}
   if(kind==7&&(e.Button==MouseButtons.Middle||((ModifierKeys&Keys.Shift)!=0&&right))){OpenShelf();return;}
   if(kind==1&&x>=196&&y>=103){if(right||x<245||y>=133)Nodes();else ToggleProxy();return;}
   if(right&&kind!=4&&kind!=7&&kind!=3){MainApp.Start("menu");return;}
   switch(kind){
    case 0:
     if(i>=50&&i<=53){tab=i-50;page=0;UpdateBar();RefreshCatalog();}
     else if(i==55||i==56)Page(i==55?-1:1);
     else if(i==57)PaintKit.Launch(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
     else if(i==54||y<56)FindFiles();
     else if(i>=0&&i<49&&page*49+i<group.Count){Item a=group[page*49+i];if(a.note!="目标失效")PaintKit.Launch(a.path);else System.Media.SystemSounds.Beep.Play();}
     break;
    case 1:PaintKit.Launch(Path.Combine(Environment.SystemDirectory,"Taskmgr.exe"));break;
    case 2:PaintKit.Launch("ms-clock:");break;
    case 3:MainApp.Start("city");break;
    case 4:TaskClick(x,y,right);break;
    case 5:if(i>0)Command(i);else if(y>82&&y<123)Seek((x-43)/292);else PaintKit.Launch(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic));break;
    case 7:FocusClick(right);break;
   }
  }catch(Exception ex){Log(ex);}
 }
}
