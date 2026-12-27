using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Diagnostics;
using System.Windows.Forms;
using System.IO;
using System.Linq;

partial class ControlDesk:Form{
 Prefs p=Prefs.Read();
 int tab=0,roll=-1;
 float z;
 Point drag;bool moving,sliding;
 List<Rectangle> buttons=new List<Rectangle>();
 List<Action> clicks=new List<Action>();
 Bitmap photo;
 string[] pages={"外观与动效","组件布局","灵动岛","性能与节能"};
 string[] icons={"\uE790","\uECA5","\uE91C","\uE9D9"};
 string[] captions={"调整玻璃质感、背景和悬浮栏","拖动卡片改变位置，按住 Ctrl 滚动鼠标缩放","控制桌面顶部的实时状态和提醒","调节动画频率，减少后台资源占用"};
 Color bg=C("0C1420"),panel=C("172436"),dim=C("9CAFC7"),fg=C("F1F6FC"),accent=C("A6DDFD"),line=C("293A50");
 static Color C(string c){return ColorTranslator.FromHtml("#"+c);}
 public ControlDesk(){
  health.Tick+=delegate{SampleUsage();};
  Shown+=delegate{health.Start();};
  Text="星夜控制中心";Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);FormBorderStyle=FormBorderStyle.None;BackColor=bg;
  DoubleBuffered=true;AutoScaleMode=AutoScaleMode.None;StartPosition=FormStartPosition.CenterScreen;KeyPreview=true;
  using(var g=CreateGraphics()){var a=Screen.PrimaryScreen.WorkingArea;z=Math.Min(g.DpiX/96f,Math.Min((a.Width-24)/836f,(a.Height-24)/576f));}
  ClientSize=new Size((int)(836*z),(int)(576*z));using(var r=PaintKit.Shape(0,0,Width,Height,23*z))Region=new Region(r);
  using(var source=new Bitmap(Prefs.Root+"Alpine.png"))photo=new Bitmap(source,840,526);
 }
 void Txt(Graphics g,string s,int x,int y,int w,int h,float n,Color c,bool bold=false,bool mid=false){PaintKit.Txt(g,s,x,y,w,h,n,c,bold,mid);}
 void Glyph(Graphics g,string v,int x,int y,int size,Color c){PaintKit.Glyph(g,v,x,y,size,c);}
 void Box(Graphics g,Color c,int x,int y,int w,int h,int r){PaintKit.Round(g,c,x,y,w,h,r);}
 void Line(Graphics g,int x,int y,int a){using(var pen=new Pen(line,1))g.DrawLine(pen,x,y,a,y);}
 void ActionAt(int x,int y,int w,int h,Action act){buttons.Add(new Rectangle(x,y,w,h));clicks.Add(act);}
 void Button(Graphics g,int x,int y,int w,string title,Action act,bool strong=false){
  bool a=roll==buttons.Count;Box(g,strong?accent:a?C("3A516B"):C("293A50"),x,y,w,34,11);
  Txt(g,title,x,y-1,w,35,12.5f,strong?bg:fg,true,true);ActionAt(x,y,w,34,act);
 }
 void Toggle(Graphics g,int x,int y,int w,string text,string hint,bool on,Action act){
  if(roll==buttons.Count)Box(g,C("203048"),x+4,y+3,w-8,53,11);
  Txt(g,text,x+18,y+5,w-90,26,14,fg,true);
  Txt(g,hint,x+18,y+30,w-80,21,11.7f,dim);
  int left=x+w-58;Box(g,on?accent:C("37465A"),left,y+19,39,22,11);Box(g,on?bg:fg,left+(on?20:3),y+22,16,16,8);
  ActionAt(x+3,y+1,w-6,56,delegate{act();p.Save();});
 }
 void SetPaper(string path){p.paper=path;p.Save();}
 void Pick(){
  using(var f=new OpenFileDialog(){Filter="本地图片|*.jpg;*.jpeg;*.png;*.bmp",Title="选择静态壁纸"}){
   if(f.ShowDialog(this)!=DialogResult.OK)return;
   try{
    if(f.FileName.StartsWith(@"\\")||new FileInfo(f.FileName).Length>32000000)throw new Exception("请选择 32 MB 以内的本机图片。");
    using(var image=Image.FromFile(f.FileName)){if((long)image.Width*image.Height>25000000)throw new Exception("请选择不超过 2500 万像素的图片。");}
    SetPaper(f.FileName);
   }catch(Exception ex){MessageBox.Show(this,ex.Message,"无法使用图片");}
  }
 }
 void Render(Graphics g){
  buttons.Clear();clicks.Clear();
  g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;g.ScaleTransform(z,z);g.Clear(bg);
  using(var brush=new SolidBrush(C("111D2D")))g.FillRectangle(brush,0,0,201,576);
  g.DrawImage(photo,new Rectangle(0,340,201,236),new Rectangle(295,120,250,315),GraphicsUnit.Pixel);
  using(var shade=new LinearGradientBrush(new Point(0,340),new Point(0,576),C("111D2D"),Color.FromArgb(105,6,17,35)))g.FillRectangle(shade,0,340,201,236);
  Box(g,accent,21,26,39,39,13);PaintKit.Summit(g,40,46,.91f,bg);
  Txt(g,"星夜桌面",70,21,114,29,18,fg,true);
  PaintKit.Txt(g,"S U M M I T     /    07",71,47,107,20,10,dim,false,false,"Segoe UI");
  for(int i=0;i<4;i++){
   int t=i,y=111+55*i;
   if(i==tab||roll==buttons.Count)Box(g,i==tab?C("263D56"):panel,14,y,173,45,13);
   Glyph(g,icons[i],38,y+22,16,i==tab?accent:dim);Txt(g,pages[i],60,y,124,44,14,i==tab?fg:dim,i==tab);
   ActionAt(14,y,173,45,delegate{tab=t;SampleUsage();});
  }
  Glyph(g,"\uE721",33,534,14,fg);Txt(g,"Ctrl + Alt + J   搜索",50,517,146,33,12,fg);
  Txt(g,pages[tab],232,21,420,41,23,fg,true);Txt(g,captions[tab],233,60,538,27,12.5f,dim);
  Glyph(g,"\uE8BB",800,34,15,roll==buttons.Count?accent:dim);ActionAt(778,12,44,44,Close);
  if(tab==0){
   Box(g,panel,231,105,572,94,16);Txt(g,"桌面壁纸",249,116,144,30,14,fg,true);
   string title=p.paper==""?"星夜雪山":p.paper==Prefs.Root+"Summit.png"?"冷灰雪山":Path.GetFileName(p.paper);
   Txt(g,title,249,154,180,25,12.5f,dim);
   Button(g,454,136,99,"星夜雪山",()=>SetPaper(""),p.paper=="");Button(g,562,136,99,"冷灰雪山",()=>SetPaper(Prefs.Root+"Summit.png"),p.paper==Prefs.Root+"Summit.png");Button(g,670,136,112,"选择图片…",Pick);
   Box(g,panel,231,211,572,244,16);
   Toggle(g,231,214,572,"液态玻璃","按壁纸位置折射边缘，保留文字对比度",p.glass,()=>p.glass=!p.glass);
   Line(g,249,273,782);Toggle(g,231,274,572,"指针光晕","浅蓝高光随鼠标在卡片上移动",p.glow,()=>p.glow=!p.glow);
   Line(g,249,333,782);Toggle(g,231,334,572,"悬浮栏放大","指针靠近时图标连续放大并回弹",p.zoom,()=>p.zoom=!p.zoom);
   Line(g,249,393,782);Toggle(g,231,394,572,"星光与流星","星星缓慢闪烁，流星约每半分钟划过一次",p.stars,()=>p.stars=!p.stars);
   Box(g,panel,231,468,572,67,16);Txt(g,"玻璃深浅",249,481,124,38,14,fg,true);
   int a=(int)((p.opacity-18)*344f/70);Box(g,line,363,499,344,5,2);if(a>4)Box(g,accent,363,499,a,5,2);Box(g,accent,355+a,493,17,17,8);
   Txt(g,Math.Round(a/3.44)+"%",716,482,67,38,13,accent,true,true);
  }else if(tab==1){
   Box(g,panel,231,104,572,122,16);Toggle(g,231,105,572,"自动吸附","靠近其他组件时对齐，按住 Shift 可暂时取消",p.snap,()=>p.snap=!p.snap);Line(g,249,165,782);
   Toggle(g,231,166,572,"锁定布局","锁定位置和缩放，保留所有点击操作",p.locked,()=>p.locked=!p.locked);
   Txt(g,"显示的组件",233,234,250,34,13.5f,fg,true);Txt(g,"悬浮栏始终保留",580,234,210,33,12,dim,false,true);
   for(int i=0;i<8;i++){
    int j=i,x=231+(i%2)*291,y=275+51*(i/2);bool visible=(p.hidden&(1<<i))==0;
    Box(g,roll==buttons.Count&&i!=6?C("253B54"):panel,x,y,281,43,11);
    Glyph(g,visible?"\uE73E":"\uE739",x+23,y+21,15,visible?accent:dim);
    Txt(g,Prefs.Widgets[i],x+45,y,135,42,13,fg);
    Txt(g,Place.Read(i).scale+"%",x+200,y,68,42,12,dim,false,true);
    ActionAt(x,y,281,43,delegate{if(j!=6){p.hidden^=1<<j;p.Save();}});
   }
   Button(g,649,499,154,"恢复默认布局",delegate{if(MessageBox.Show(this,"恢复默认大小、位置和可见性？","重置布局",MessageBoxButtons.OKCancel)==DialogResult.OK){Place.Reset();p.hidden=0;p.locked=false;p.Save();}});
   Txt(g,"按住卡片直接拖动。",233,495,360,41,12,dim);
  }else if(tab==2){
   Box(g,panel,231,103,572,111,16);Box(g,C("050A12"),362,130,310,55,27);Glyph(g,"\uE767",398,157,18,accent);Txt(g,"音量提示",424,136,102,40,14,fg,true);Box(g,line,514,155,126,5,2);Box(g,accent,514,155,74,5,2);
   Box(g,panel,231,228,572,123,16);Toggle(g,231,230,572,"动态展开","显示曲名、音量变化及电源接入提醒",p.island,()=>p.island=!p.island);Line(g,249,289,782);
   Toggle(g,231,290,572,"下载完成提醒","识别下载目录中浏览器临时文件的改名事件",p.downloads,()=>p.downloads=!p.downloads);
   Box(g,panel,231,365,572,169,16);Txt(g,"专注计时",250,379,195,29,15,fg,true);Txt(g,"左键点顶部胶囊，开始 25 分钟专注。再次点击可暂停或继续。",250,414,540,35,13,lightColor());
   Txt(g,"右键点胶囊重置。关闭动态展开后仍可使用计时器。",250,447,534,35,13,dim);
   Txt(g,"提醒只显示在桌面，不会置顶遮挡其他窗口。",250,485,531,32,12,dim);
  }else{
   string[] labels={"节能","均衡","流畅"};string[] info={"暂停星空和动效","保留动画，降低帧率","提高星空刷新率"};
   for(int i=0;i<3;i++){int x=231+194*i,j=i;Box(g,p.power==i?C("254660"):panel,x,105,184,108,15);Txt(g,labels[i],x+16,117,110,39,17,fg,true);Glyph(g,p.power==i?"\uE73E":"\uE739",x+154,138,16,accent);Txt(g,info[i],x+16,160,163,32,12,dim);ActionAt(x,105,184,108,delegate{p.power=j;p.Save();});}
   Box(g,panel,231,226,572,123,16);Toggle(g,231,228,572,"电池供电时节能","停止背景动画，降低性能监控刷新频率",p.battery,()=>p.battery=!p.battery);Line(g,249,288,782);Toggle(g,231,289,572,"全屏时暂停动效","前台窗口覆盖工作区时减少后台重绘",p.fullscreen,()=>p.fullscreen=!p.fullscreen);
   Box(g,panel,231,364,572,170,16);Txt(g,"快捷设置",250,376,259,32,15,fg,true);
   Button(g,250,421,112,"天气与城市",()=>MainApp.Start("city"));Button(g,375,421,112,"使用说明",()=>PaintKit.Launch(Prefs.Root+"使用说明.txt"));Button(g,500,421,125,"打开程序目录",()=>PaintKit.Launch(Prefs.Root));Button(g,638,421,143,"保存桌面预览",()=>MainApp.Start("snapshot"));
   Txt(g,usage,249,470,540,32,12.1f,accent,true);
   Txt(g,"含控制中心在内的进程合计，响应为一次窗口消息往返。",249,501,535,22,11,dim);
  }
  Txt(g,"自动保存   ·   更改将在桌面上生效",232,542,510,27,11.5f,dim);
 }
 Color lightColor(){return C("CCDBEF");}
 int Hit(int x,int y){return buttons.FindIndex(a=>a.Contains(x,y));}
 void Slide(int x){p.opacity=18+Math.Max(0,Math.Min(70,(int)Math.Round((x-363)*70/344.0)));Invalidate();}
 protected override void OnMouseMove(MouseEventArgs e){
  int x=(int)(e.X/z),y=(int)(e.Y/z);if(moving){var q=Cursor.Position;Location=new Point(q.X-drag.X,q.Y-drag.Y);return;}
  if(sliding){Slide(x);return;}int v=Hit(x,y);if(roll!=v){roll=v;Invalidate();}Cursor=v>=0||Slider(x,y)?Cursors.Hand:Cursors.Default;
 }
 bool Slider(int x,int y){return tab==0&&x>342&&x<728&&y>478&&y<529;}
 protected override void OnMouseDown(MouseEventArgs e){
  if(e.Button!=MouseButtons.Left)return;
  int x=(int)(e.X/z),y=(int)(e.Y/z);
  if(Slider(x,y)){sliding=true;Capture=true;Slide(x);return;}
  int i=Hit(x,y);if(i>=0){clicks[i]();roll=-1;Invalidate();return;}
  if(y<83){moving=true;drag=e.Location;Capture=true;}
 }
 protected override void OnMouseUp(MouseEventArgs e){if(sliding)p.Save();moving=sliding=false;Capture=false;}
 protected override void OnPaint(PaintEventArgs e){Render(e.Graphics);}
 protected override void OnKeyDown(KeyEventArgs e){if(e.KeyCode==Keys.Escape)Close();if(e.KeyCode==Keys.Tab){tab=(tab+(e.Shift?3:1))%4;Invalidate();}}
 protected override void OnFormClosed(FormClosedEventArgs e){if(sliding)p.Save();health.Dispose();photo.Dispose();base.OnFormClosed(e);}
 public void Sample(){for(int i=0;i<4;i++){tab=i;using(var b=new Bitmap(Width,Height))using(var g=Graphics.FromImage(b)){Render(g);b.Save("控制中心"+i+".png",System.Drawing.Imaging.ImageFormat.Png);}}}
}
