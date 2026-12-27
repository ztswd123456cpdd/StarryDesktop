using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Diagnostics;

partial class Dock{
 static readonly Stopwatch watch=Stopwatch.StartNew();
 static Bitmap surface;
 static void Sample(Bitmap image,Rectangle area){
  if(surface!=null)surface.Dispose();
  surface=new Bitmap(area.Width/2,area.Height/2,PixelFormat.Format32bppPArgb);
  using(var g=Graphics.FromImage(surface)){
   g.InterpolationMode=InterpolationMode.HighQualityBicubic;
   float ratio=Math.Max((float)surface.Width/image.Width,(float)surface.Height/image.Height);
   g.DrawImage(image,(surface.Width-image.Width*ratio)/2,(surface.Height-image.Height*ratio)/2,image.Width*ratio,image.Height*ratio);
  }
 }
 // Refract the wallpaper at the rounded rim. Only the cached background is processed.
 unsafe void Lens(Bitmap bmp){
  if(!opt.glass || kind==7 || surface==null)return;
  int offset=kind==6?(int)(32*z):0;
  var read=surface.LockBits(new Rectangle(0,0,surface.Width,surface.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
  var write=bmp.LockBits(new Rectangle(0,0,Width,Height),ImageLockMode.ReadWrite,PixelFormat.Format32bppPArgb);
  try{
   int width=Width,height=Height-offset,sw=read.Width,sh=read.Height;
   double r=22*z,edge=14*z,ax=width*.5,ay=height*.5;
   for(int j=0;j<height;j++){
    double dy=j+.5-ay,v=Math.Abs(dy)-ay+r;
    byte* row=(byte*)write.Scan0+(j+offset)*write.Stride;
    for(int i=0;i<width;i++){
     if(v<r-edge&&i>edge&&i<width-edge)i=(int)(width-edge);
     double dx=i+.5-ax,u=Math.Abs(dx)-ax+r,nx=Math.Max(0,u),ny=Math.Max(0,v);
     double len=Math.Sqrt(nx*nx+ny*ny),dist=r-len-Math.Min(0,Math.Max(u,v));
     if(dist<2*z||dist>edge||len<.001)continue;
     nx=nx/len*Math.Sign(dx);ny=ny/len*Math.Sign(dy);
     double q=(edge-dist)/(edge-2*z),bend=Math.Sin(q*1.7)*12*z;
     int sx=Clamp((int)((Left+i-nx*bend)*.5),0,sw-1),sy=Clamp((int)((Top+j+offset-ny*bend)*.5),0,sh-1);
     byte* src=(byte*)read.Scan0+sy*read.Stride+sx*4;byte* dst=row+i*4;
     double lightAmt=Math.Abs(.35*nx+.82*ny+.2*Math.Sin(i*.02+j*.015));
     double highlight=lightAmt*q*q*(q>.78?60:22);double weight=.39*q;
     for(int k=0;k<3;k++)dst[k]=(byte)Math.Min(dst[3],dst[k]*(1-weight)+src[k]*weight+highlight);
    }
   }
  }finally{surface.UnlockBits(read);bmp.UnlockBits(write);}
 }
 void Shine(Graphics g){
  if(!opt.glow||quiet||(covered&&kind!=6)||kind==7||px<0||py<0)return;
  var state=g.Save();float shift=kind==6?32:0;
  using(var clip=PaintKit.Shape(1.5f,1.5f+shift,w-3,h-3,22))
  using(var circle=new GraphicsPath()){
   circle.AddEllipse(px-123,py-123,246,246);
   using(var b=new PathGradientBrush(circle)){
    g.SetClip(clip);b.CenterColor=Color.FromArgb(40,159,213,255);b.SurroundColors=new Color[]{Color.Transparent};g.FillPath(b,circle);
    b.CenterColor=A(219);using(var pen=new Pen(b,3))g.DrawPath(pen,clip);
   }
  }g.Restore(state);
 }
 long lastSpring;
 Timer bounce;
 float lift,velocity,target,cursorX=-1;
 void Bounce(int current){
  if(kind!=6)return;
  if(bounce==null){
   bounce=new Timer(){Interval=20};bounce.Tick+=delegate{
    float dt=Math.Max(.5f,Math.Min(2.4f,(watch.ElapsedMilliseconds-lastSpring)/20f));lastSpring=watch.ElapsedMilliseconds;
    int steps=(int)Math.Ceiling(dt);float step=dt/steps;
    for(int n=0;n<steps;n++){velocity=(velocity+(target-lift)*.26f*step)*(float)Math.Pow(.67,step);lift+=velocity*step;}
    if(Math.Abs(lift-target)<.008&&Math.Abs(velocity)<.006){lift=target;velocity=0;bounce.Stop();}
    if(!IsDisposed)UpdateBar();else bounce.Stop();
   };
  }
  target=current>=0?1:0;
  if(!opt.zoom||quiet){lift=velocity=0;bounce.Stop();return;}
  if(current>=0)cursorX=px;
  if(Math.Abs(target-lift)>.001&&!bounce.Enabled){lastSpring=watch.ElapsedMilliseconds;bounce.Start();}
 }
 float Amount(int i){
  if(!opt.zoom||quiet)return 0;
  float delta=(Pos(i)-cursorX)/49f;return (float)(Math.Exp(-delta*delta*.61f)*Math.Max(0,lift));
 }
 float Center(int i){
  float delta=(Pos(i)-cursorX);float d=Amount(i);
  return Pos(i)+(float)Math.Tanh(delta/26)*d*13.5f;
 }
 void Magnify(Graphics g){
  Ribbon(g);
  var current=GetForegroundWindow();
  for(int i=0;i<apps.Length;i++){
   float x=Center(i),amp=Amount(i);var name=apps[i];
   var it=catalog.FirstOrDefault(o=>o.label==name)??new Item(name,"","应用","","");
   if((i==1||i==apps.Length-3)&&amp<.12f&&Amount(i-1)<.25f)Line(g,Pos(i)-25,19,Pos(i)-25,56,A(60));
   if(zoom==i)R(g,A(32),x-20,9,40,54,12);
   float size=31+amp*17+(zoom==i?1:0);
   float hop=LaunchLift(name,x,g);if(hop>0)g.TranslateTransform(0,-hop);
   Bitmap ico;
   if(name=="设置"){I(g,"\uE713",x,28-amp*6,21+amp*3,white);T(g,"设置",x-19,42,38,17,10.5f,light,false,true);}
   else if(name=="更多窗口")I(g,"\uE712",x,37-amp*15,24,white);
   else if(liveIcons.TryGetValue(name,out ico)&&ico!=null)g.DrawImage(ico,x-size/2,37-amp*15-size/2,size,size);
   else {if(it.path==""&&custom.ContainsKey(name))it=new Item(name,custom[name],"应用","","");DrawIcon(g,it,x,37-amp*15,size);}
   if(hop>0)g.TranslateTransform(0,hop);
   var open=Group(name);
   if(open.Count>0){
    bool active=open.Any(t=>t.id==current);
    if(active)R(g,mint,x-6,60,12,3,1.5f);else Dot(g,x,61.5f,2.25f,sky);
    if(open.Count>1&&name!="更多窗口"){Dot(g,x+13,21-amp*15,7,Color.FromArgb(44,87,131));S(g,open.Count.ToString(),x+5,13-amp*15,16,15,9,white,true,true);}
   }else if(zoom==i&&name!="设置"&&name!="工作台"){Dot(g,x,60,1.8f,sky);}
  }
 }
 static bool GoSlow(){return opt.power==0||(opt.battery&&SystemInformation.PowerStatus.PowerLineStatus==PowerLineStatus.Offline);}
 [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 static bool Full(){
  IntPtr front=GetForegroundWindow();
  if(!opt.fullscreen||front==IntPtr.Zero||front==GetShellWindow()||windows.Any(p=>p.Handle==front))return false;
  RECT r;var a=Screen.PrimaryScreen.WorkingArea;
  return GetWindowRect(front,out r)&&r.L<=a.Left+2&&r.T<=a.Top+2&&r.R>=a.Right-2&&r.B>=a.Bottom-2;
 }
 static Skyfall night;
 void AdjustEnergy(){
  bool slow=GoSlow(),full=Full();
  bool changed=low!=slow||covered!=full;
  quiet=low=slow;covered=full;
  if(night!=null)night.Adjust();
  if(changed){
   if(covered||quiet){if(peaks!=null)peaks.Stop();ResetMeter();Array.Clear(levels,0,levels.Length);}
   else{QueueStats();PollMedia();foreach(var d in windows)if(d.Visible)d.UpdateBar();}
  }
 }
 // A transparent independent surface never receives mouse clicks. Only the sky region changes.
 class Skyfall:Form{
  Timer animate=new Timer();float unit;int[] xx,yy;double next=0;bool on;
  Bitmap frame;
  protected override bool ShowWithoutActivation{get{return true;}}
  protected override CreateParams CreateParams{get{var cp=base.CreateParams;cp.ExStyle|=0x80000|0x80|0x8000000|0x20;return cp;}}
  public Skyfall(){
   Text="星空";FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;AutoScaleMode=AutoScaleMode.None;StartPosition=FormStartPosition.Manual;
   Generate();animate.Tick+=delegate{if(!IsDisposed)Draw();};
  }
  public void Generate(){
   var a=Screen.PrimaryScreen.Bounds;unit=a.Width/1706.67f;
   Bounds=new Rectangle(a.Left+(int)(a.Width*.245),a.Top,(int)(a.Width*.51),(int)(a.Height*.336));
   if(frame!=null)frame.Dispose();
   frame=new Bitmap(Width,Height,PixelFormat.Format32bppPArgb);
   var rand=new Random(793);xx=new int[83];yy=new int[83];
   for(int i=0;i<xx.Length;i++){xx[i]=rand.Next(8,Width-8);yy[i]=rand.Next(8,Height-9);}
  }
  protected override void OnShown(EventArgs e){
   base.OnShown(e);Seat(this);
   next=watch.Elapsed.TotalSeconds+3.2;Adjust();Draw();
  }
  public void Adjust(){
   bool enable=opt.stars&&!quiet&&!covered;
   if(!enable){animate.Stop();if(on){on=false;Clear();}return;}
   if(!animate.Enabled){animate.Interval=120;animate.Start();}
  }
  void Clear(){using(var g=Graphics.FromImage(frame))g.Clear(Color.Transparent);SendBitmap(this,frame);}
  public void Draw(){
   if(!opt.stars||quiet||covered)return;
   on=true;
   var t=watch.Elapsed.TotalSeconds;
   using(var g=Graphics.FromImage(frame)){
    g.Clear(Color.Transparent);g.SmoothingMode=SmoothingMode.AntiAlias;
    for(int i=0;i<xx.Length;i++){
     double x=xx[i],y=yy[i];float s=(float)(.5+.5*Math.Sin(t*(.9+i%7*.22)+i*2.4));
     float f=s*s*s*s*s;
     if(f<.05)continue;
     float k=(i%6==1?1.44f:.82f)*unit;
     Dot(g,(float)x,(float)y,k*3.6f,A((int)(24*f)));Dot(g,(float)x,(float)y,k*(.55f+f*.53f),A((int)(242*f)));
     if(i%6==1&&f>.56f){Line(g,(float)x-3*k,(float)y,(float)x+3*k,(float)y,A((int)(111*f)),.62f*unit);Line(g,(float)x,(float)y-3*k,(float)x,(float)y+3*k,A((int)(111*f)),.62f*unit);}
    }
    double dt=t-next;
    if(dt>=0&&dt<1.18){
     double u=dt/1.18;float f=(float)Math.Sin(Math.PI*u);
     float x=(float)(Width*(.74+.115*Math.Sin(next*.52)-.46*u)),y=(float)(Height*(.055+.80*u));
     for(int j=0;j<38;j++){float alpha=(1-j/38f)*f;
      Line(g,x+j*4*unit,y-j*2.8f*unit,x+(j+1)*4*unit,y-(j+1)*2.8f*unit,A((int)(211*alpha*alpha)),unit*1.4f);
     }
     Dot(g,x,y,unit*2.1f,A((int)(245*f)));Dot(g,x,y,unit*6f,A((int)(38*f)));
    }else if(dt>=1.18)next=t+19+Math.Abs(10*Math.Sin(t));
    animate.Interval=dt>-.28? (opt.power==2?26:38):(opt.power==2?100:185);
   }
   SendBitmap(this,frame);
  }
  public void Overlay(Graphics g){if(on)g.DrawImageUnscaled(frame,Location);}
  protected override void Dispose(bool value){if(value){animate.Dispose();if(frame!=null)frame.Dispose();}base.Dispose(value);}
 }
}
