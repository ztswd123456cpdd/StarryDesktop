using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Drawing.Drawing2D;
partial class Dock{
 static Color dark=Color.FromArgb(16,30,49),deep=Color.FromArgb(22,41,64),sel=Color.FromArgb(47,81,115);
 static void Corners(Control f){
  try{int r=2;DwmSetWindowAttribute(f.Handle,33,ref r,4);}catch{}
 }
 [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr h,int key,ref int n,int cb);
 class DarkForm:Form{
  protected override bool ShowWithoutActivation{get{return testing;}}
  public readonly float scale;
  public int D(int size){return (int)Math.Round(size*scale);}
  public DarkForm(string title,int w,int h){
   var area=Screen.PrimaryScreen.Bounds;scale=Math.Min(Math.Min(area.Width/1620f,area.Height/1067f),1.75f);
   AutoScaleMode=AutoScaleMode.None;FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;
   Text=title;ShowInTaskbar=false;KeyPreview=true;TopMost=true;BackColor=dark;ForeColor=white;DoubleBuffered=true;
   Font=new Font("Microsoft YaHei UI",Math.Max(11,14*scale),GraphicsUnit.Pixel);
   Bounds=new Rectangle(area.Left+(area.Width-D(w))/2,area.Top+(area.Height-D(h))/2,D(w),D(h));
   if(title!=""){LabelAt(title,20,6,w-80,33);Btn("×",w-48,6,32,30,Close);}
   Shown+=delegate{Corners(this);};KeyDown+=delegate(object sender,KeyEventArgs e){if(e.KeyCode==Keys.Escape){e.SuppressKeyPress=true;Close();}};
  }
  public void Add(Control c,int x,int y,int w,int h){
   c.Bounds=new Rectangle(D(x),D(y),D(w),D(h));c.ForeColor=white;c.BackColor=deep;c.Font=Font;Controls.Add(c);
  }
  public Button Btn(string label,int x,int y,int w,int h,Action act){
   var b=new Button{Text=label,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,UseMnemonic=false};b.FlatAppearance.BorderSize=0;b.FlatAppearance.MouseOverBackColor=sel;
   b.Click+=delegate{act();};Add(b,x,y,w,h);return b;
  }
  public Label LabelAt(string label,int x,int y,int w,int h){
   var l=new Label{Text=label,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,UseMnemonic=false};Add(l,x,y,w,h);l.BackColor=dark;l.ForeColor=light;return l;
  }
  public TextBox Input(int x,int y,int w){
   var input=new TextBox{BorderStyle=BorderStyle.FixedSingle};Add(input,x,y,w,32);
   input.Font=new Font("Microsoft YaHei UI",Math.Max(13,17*scale),GraphicsUnit.Pixel);return input;
  }
  public ListBox List(int x,int y,int w,int h,int item=34){
   var li=new ListBox{BorderStyle=BorderStyle.None,IntegralHeight=false,DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=Math.Max(15,D(item))};
   Add(li,x,y,w,h);return li;
  }
  public void Row(DrawItemEventArgs e,string name,string value,bool live=false){
   var b=e.Bounds;e.Graphics.FillRectangle((e.State&DrawItemState.Selected)!=0?SystemBrushes.Highlight:Brushes.Transparent,b);
   using(var brush=new SolidBrush((e.State&DrawItemState.Selected)!=0?sel:deep))e.Graphics.FillRectangle(brush,b);
   int right=Math.Min(b.Width/2,TextRenderer.MeasureText(value,Font).Width+D(15));
   var flags=TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix;
   TextRenderer.DrawText(e.Graphics,name,Font,new Rectangle(b.X+D(8),b.Y,b.Width-right-D(12),b.Height),live?mint:white,flags);
   TextRenderer.DrawText(e.Graphics,value,Font,new Rectangle(b.Right-right,b.Y,right-D(8),b.Height),light,flags|TextFormatFlags.Right);
  }
 }
 [StructLayout(LayoutKind.Sequential)]struct DwmProps{public int flags;public RECT dst,src;public byte opacity;public int visible,client;}
 [DllImport("dwmapi.dll")]static extern int DwmRegisterThumbnail(IntPtr dst,IntPtr src,out IntPtr thumb);
 [DllImport("dwmapi.dll")]static extern int DwmUnregisterThumbnail(IntPtr thumb);
 [DllImport("dwmapi.dll")]static extern int DwmUpdateThumbnailProperties(IntPtr thumb,ref DwmProps props);
 [DllImport("dwmapi.dll")]static extern int DwmQueryThumbnailSourceSize(IntPtr thumb,out Size sz);
 class Views:DarkForm{
  List<TaskWin> tasks;int page,cols;bool hovering;List<IntPtr> thumbs=new List<IntPtr>();
  int count;int hi=-1;public int cellWidth,cellHeight;
  protected override bool ShowWithoutActivation{get{return hovering;}}
  protected override CreateParams CreateParams{get{var cp=base.CreateParams;if(hovering)cp.ExStyle|=0x08000000;return cp;}}
  public Views(List<TaskWin> all,bool hover,bool overview):base("",320,200){
   tasks=all;hovering=hover;cols=Math.Min(overview?4:3,tasks.Count);count=Math.Min(all.Count,cols*(overview?3:2));
   cellWidth=D(overview?306:233);cellHeight=D(overview?196:155);
   Size=new Size(cellWidth*cols+D(18),cellHeight*((count+cols-1)/cols)+D(50));
   Text=overview?"窗口总览":"运行窗口";
   var area=Screen.PrimaryScreen.Bounds;Location=new Point((area.Width-Width)/2,(area.Height-Height)/2);
   if(!hover)Deactivate+=delegate{if(!IsDisposed)Close();};
   MouseWheel+=delegate(object s,MouseEventArgs e){Turn(e.Delta>0?-1:1);};
   KeyDown+=delegate(object s,KeyEventArgs e){if(e.KeyCode==Keys.Right)Turn(1);if(e.KeyCode==Keys.Left)Turn(-1);};
  }
  int Pages{get{return (tasks.Count+count-1)/count;}}
  void Turn(int d){page=(page+Pages+d)%Pages;Build();}
  void ClearThumbs(){foreach(var t in thumbs)DwmUnregisterThumbnail(t);thumbs.Clear();}
  Rectangle Cell(int j){return new Rectangle(D(9)+j%cols*cellWidth,D(40)+j/cols*cellHeight,cellWidth,cellHeight);}
  protected override void OnShown(EventArgs e){base.OnShown(e);Build();}
  void Build(){
   ClearThumbs();Invalidate();
   for(int j=0;j<count&&page*count+j<tasks.Count;j++){
    TaskWin task=tasks[page*count+j];IntPtr thumb;Size sz;if(!task.Alive()||DwmRegisterThumbnail(Handle,task.id,out thumb)!=0)continue;
    thumbs.Add(thumb);if(DwmQueryThumbnailSourceSize(thumb,out sz)!=0||sz.Width<=0||sz.Height<=0)continue;
    var box=Cell(j);box.Inflate(-D(9),-D(8));box.Height-=D(28);
    double f=Math.Min(box.Width/(double)sz.Width,box.Height/(double)sz.Height);
    int ww=(int)(sz.Width*f),hh=(int)(sz.Height*f),x=box.X+(box.Width-ww)/2,y=box.Y+(box.Height-hh)/2;
    var cfg=new DwmProps{flags=1|4|8,dst=new RECT{L=x,T=y,R=x+ww,B=y+hh},opacity=255,visible=1};
    DwmUpdateThumbnailProperties(thumb,ref cfg);
   }
  }
  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
   T(g,Text+"   ·   "+tasks.Count,D(17),D(6),Width-D(120),D(31),D(13),light,true);
   if(Pages>1)T(g,"‹    "+(page+1)+" / "+Pages+"    ›",Width-D(151),D(6),D(100),D(31),D(14),light,false,true);
   T(g,"×",Width-D(43),D(5),D(35),D(30),D(19),white,false,true);
   for(int j=0;j<count&&page*count+j<tasks.Count;j++){
    var task=tasks[page*count+j];var a=Cell(j);a.Inflate(-D(3),-D(3));
    R(g,j==hi?sel:deep,a.X,a.Y,a.Width,a.Height,D(9));
    T(g,(IsIconic(task.id)?"已最小化 · ":"")+task.title,a.Left+D(8),a.Bottom-D(30),a.Width-D(46),D(28),D(12),white,false,true);
    T(g,"×",a.Right-D(32),a.Bottom-D(30),D(30),D(28),D(17),light,false,true);
   }
  }
  int At(Point p){for(int i=0;i<count&&i+page*count<tasks.Count;i++)if(Cell(i).Contains(p))return i;return -1;}
  protected override void OnMouseMove(MouseEventArgs e){var index=At(e.Location);if(index!=hi){hi=index;Invalidate();}}
  TaskWin pressed;bool pressedClose;
  bool OnCross(int i,Point p){var r=Cell(i);return r.Contains(p)&&p.X>=r.Right-D(35)&&p.Y>=r.Bottom-D(33);}
  protected override void OnMouseDown(MouseEventArgs e){
   base.OnMouseDown(e);int i=At(e.Location);
   pressed=e.Button==MouseButtons.Left&&i>=0?tasks[page*count+i]:null;
   pressedClose=pressed!=null&&OnCross(i,e.Location);
  }
  public static bool CanClose(MouseButtons button,bool same,bool start,bool end){return button==MouseButtons.Left&&same&&start&&end;}
  protected override void OnMouseUp(MouseEventArgs e){
   var prior=pressed;pressed=null;
   if(e.Button!=MouseButtons.Left)return;
   int i=At(e.Location);if(i>=0){
    var task=tasks[page*count+i];bool end=OnCross(i,e.Location);
    if(CanClose(e.Button,task==prior,pressedClose,end)){Close();if(host!=null)host.CloseWindow(task);}
    else if(prior==task&&!end&&!pressedClose){Close();ActivateTask(task);}
   }
   else if(e.Y<D(40)&&e.X>Width-D(49))Close();
   else if(e.Y<D(40)&&Pages>1)Turn(e.X<Width-D(100)?-1:1);
  }
  protected override void OnFormClosed(FormClosedEventArgs e){ClearThumbs();base.OnFormClosed(e);}
 }
 Form awakePopup;ContextMenuStrip popupMenu;bool autoClose;long autoLeave;
 bool Held(){return (awakePopup!=null&&!awakePopup.IsDisposed&&awakePopup.Visible)||(popupMenu!=null&&!popupMenu.IsDisposed&&popupMenu.Visible);}
 void DismissFlyout(){
  requestOverview=false;
  if(awakePopup!=null&&!awakePopup.IsDisposed)awakePopup.Close();awakePopup=null;
  if(popupMenu!=null&&!popupMenu.IsDisposed)popupMenu.Close();popupMenu=null;
 }
 void TickPopup(Point p){
  if(!autoClose||!Held())return;
  var area=awakePopup!=null&&!awakePopup.IsDisposed?awakePopup.Bounds:popupMenu!=null?popupMenu.Bounds:Rectangle.Empty;
  area.Inflate(12,22);if(area.Contains(p)||Bounds.Contains(p))autoLeave=watch.ElapsedMilliseconds+400;
  if(watch.ElapsedMilliseconds>autoLeave)DismissFlyout();
 }
 void ShowWindows(List<TaskWin> list,int index,bool hover){
  if(list.Count==0)return;
  DismissFlyout();var f=new Views(list,hover,index<0);
  if(index>=0)f.Location=new Point(Clamp((int)(Left+Pos(index)*z-f.Width/2),8,Screen.PrimaryScreen.Bounds.Width-f.Width-8),Math.Max(8,Top+(int)(z*17)-f.Height));
  autoClose=hover;autoLeave=watch.ElapsedMilliseconds+650;awakePopup=f;
  f.Show();if(!hover){f.Activate();SetForegroundWindow(f.Handle);}
 }
 void Overview(){
  requestOverview=true;QueueWindows();
 }
 class Bubble:Form{
  protected override bool ShowWithoutActivation{get{return true;}}
  protected override CreateParams CreateParams{get{var cp=base.CreateParams;cp.ExStyle|=0x8000000|0x80;return cp;}}
  public Bubble(string msg,float size){
   Text=msg;BackColor=dark;ForeColor=white;ShowInTaskbar=false;FormBorderStyle=FormBorderStyle.None;TopMost=true;
   Font=new Font("Microsoft YaHei UI",Math.Max(12,size*13),GraphicsUnit.Pixel);
   StartPosition=FormStartPosition.Manual;var screen=Screen.PrimaryScreen.Bounds;
   Size=new Size((int)Math.Min(screen.Width*.75,TextRenderer.MeasureText(msg,Font).Width+46),(int)(41*size));
   Location=new Point((screen.Width-Width)/2,(int)(77*size));Controls.Add(new Label{Text=msg,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleCenter,UseMnemonic=false});
   var delay=new Timer{Interval=2600};delay.Tick+=delegate{delay.Dispose();Close();};Shown+=delegate{Corners(this);delay.Start();};
  }
 }
 void Flash(string s){Notify(s);if(!DesktopExposed()||!opt.island)new Bubble(s,z).Show();}
}
