using System;
using System.Drawing;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Web.Script.Serialization;
using System.Threading;
using System.Text;
partial class Dock{
 static string todoFile=AppDomain.CurrentDomain.BaseDirectory+"tasks.txt",cityFile=AppDomain.CurrentDomain.BaseDirectory+"city.txt";
 static List<string> todo=new List<string>();
 static DateTime lastTodo,lastCity;static string city="",weatherInfo="";static int fetching;
 static string[] hours=null,temps=null;static string degrees,region,summary;
 static string Read(string file){return File.Exists(file)?File.ReadAllText(file,Encoding.UTF8).Trim():"";}
 static void LoadTasks(){
  lastTodo=File.GetLastWriteTimeUtc(todoFile);todo=File.Exists(todoFile)?File.ReadAllLines(todoFile,Encoding.UTF8).Where(i=>i.Length>1).ToList():new List<string>();
 }
 static void SaveTasks(){
  string next=todoFile+".new";File.WriteAllLines(next,todo,Encoding.UTF8);
  if(File.Exists(todoFile))File.Replace(next,todoFile,todoFile+".previous");else File.Move(next,todoFile);
  lastTodo=File.GetLastWriteTimeUtc(todoFile);
 }
 void Tasks(Graphics g){
  int count=todo.Count(t=>t[0]=='1');
  T(g,"今日待办",20,12,145,34,16,white,true);
  S(g,count+" / "+todo.Count,247,14,63,31,13,light,false,true);
  Dot(g,342,30,14,A(32));I(g,"\uE710",342,30,13,white);
  R(g,A(36),21,54,w-42,2,1);if(count>0)R(g,mint,21,54,(w-42)*count/(float)todo.Count,2,1);
  if(todo.Count==0){
   I(g,"\uE9D5",188,114,34,A(150));T(g,"今天还没有待办",0,137,w,33,14,white,false,true);
   T(g,"点这里记一件事",0,168,w,26,12,dim,false,true);return;
  }
  taskPage=Math.Min(taskPage,(todo.Count-1)/4);
  for(int i=0;i<4&&i+taskPage*4<todo.Count;i++){
   int k=taskPage*4+i;string item=todo[k];bool ok=item[0]=='1';int y=82+i*42;
   I(g,ok?"\uE73E":"\uE739",32,y,16,ok?mint:sky);
   T(g,item.Substring(1),53,y-15,300,30,13.6f,ok?dim:white);
   if(ok)Line(g,55,y,Math.Min(345,55+item.Length*11),y,A(131));
  }
  if(todo.Count>4)S(g,(taskPage+1)+" / "+((todo.Count+3)/4),153,231,72,19,11,dim,false,true);
 }
 void TaskClick(float x,float y,bool right){
  int i=(int)((y-61)/42)+taskPage*4;
  if(y<61||todo.Count==0||i<0||i>=todo.Count||y>229){if(!right)MainApp.Start("newtask");else MainApp.Start("menu");return;}
  if(right){MainApp.Start("edit "+i);return;}
  todo[i]=(todo[i][0]=='1'?"0":"1")+todo[i].Substring(1);SaveTasks();UpdateBar();
 }
 public static void Edit(string cmd,string[] args){
  bool cityMode=cmd=="city";int idx=cmd=="edit"?int.Parse(args[1]):-1;
  LoadTasks();if(idx>=todo.Count)return;
  string original=idx<0?"":todo[idx];
  using(var f=new Form()){
   float q;using(var gg=f.CreateGraphics())q=gg.DpiX/96f;
   f.AutoScaleMode=AutoScaleMode.None;f.StartPosition=FormStartPosition.CenterScreen;f.FormBorderStyle=FormBorderStyle.FixedDialog;f.MaximizeBox=f.MinimizeBox=false;
   f.Text=cityMode?"天气设置":idx<0?"新建待办":"编辑待办";f.Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
   f.BackColor=Color.FromArgb(19,32,51);f.ForeColor=white;f.ClientSize=new Size((int)(456*q),(int)(206*q));f.TopMost=true;
   f.Font=new Font("Microsoft YaHei UI",10);
   var title=new Label{Text=cityMode?"输入城市名。启用后仅按城市向 Open-Meteo 查询天气，\n每 30 分钟更新一次，不读取设备位置。":"任务会保存在本机，完成后点击勾选，右键可修改。",ForeColor=light,AutoSize=false};
   var box=new TextBox{Text=cityMode?Read(cityFile):idx<0?"":original.Substring(1),Font=new Font("Microsoft YaHei UI",12),MaxLength=cityMode?45:100};
   var ok=new Button{Text=cityMode?"启用天气":"保存",DialogResult=DialogResult.OK};
   var cancel=new Button{Text="取消",DialogResult=DialogResult.Cancel};
   var alt=new Button{Text=cityMode?"保持离线":"移除任务",Visible=cityMode||idx>=0,DialogResult=DialogResult.No};
   Control[] cs={title,box,alt,cancel,ok};int[,] r={{22,19,410,52},{23,78,410,34},{21,142,115,38},{228,142,96,38},{332,142,101,38}};
   for(int i=0;i<5;i++){
    var b=cs[i] as Button;if(b!=null){b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;b.BackColor=b==ok?Color.FromArgb(62,106,159):Color.FromArgb(38,57,81);}
    cs[i].SetBounds((int)(r[i,0]*q),(int)(r[i,1]*q),(int)(r[i,2]*q),(int)(r[i,3]*q));f.Controls.Add(cs[i]);
   }
   f.AcceptButton=ok;f.CancelButton=cancel;f.Shown+=delegate{box.Focus();box.SelectAll();};
   var answer=f.ShowDialog();if(answer!=DialogResult.OK&&answer!=DialogResult.No)return;
   var text=box.Text.Trim();if(answer==DialogResult.OK&&text.Length==0)return;
   if(cityMode){File.WriteAllText(cityFile,answer==DialogResult.No?"":text,Encoding.UTF8);return;}
   LoadTasks();
   if(idx<0)todo.Insert(0,"0"+text);
   else if(idx<todo.Count&&todo[idx]==original){if(answer==DialogResult.No)todo.RemoveAt(idx);else todo[idx]=original[0]+text;}
   else {MessageBox.Show("待办已经更新，请重新打开。");return;}
   SaveTasks();
  }
 }
 static dynamic Json(string url){
  var r=(HttpWebRequest)WebRequest.Create(url);r.Timeout=8500;r.ReadWriteTimeout=8500;r.UserAgent="Summit-Desktop/2.0";
  using(var res=r.GetResponse())using(var reader=new StreamReader(res.GetResponseStream()))return new JavaScriptSerializer().DeserializeObject(reader.ReadToEnd());
 }
 static string Wmo(int n){return n==0?"晴":n<3?"多云":n==3?"阴":n<50?"雾":n<60?"毛毛雨":n<70?"雨":n<80?"雪":n<85?"阵雨":n<90?"阵雪":"雷雨";}
 static void LoadWeather(){
  lastCity=File.GetLastWriteTimeUtc(cityFile);var name=Read(cityFile);if(name!=city){hours=null;weatherInfo="";city=name;}
  if(city==""||Interlocked.CompareExchange(ref fetching,1,0)!=0)return;
  weatherInfo="正在更新";
  ThreadPool.QueueUserWorkItem(delegate{
   try{
    var inv=CultureInfo.InvariantCulture;string url="https://geocoding-api.open-meteo.com/v1/search?name="+Uri.EscapeDataString(name)+"&count=1&language=zh&format=json";
    dynamic o=Json(url)["results"][0];string location=o["name"];
    string coords="latitude="+Convert.ToString(o["latitude"],inv)+"&longitude="+Convert.ToString(o["longitude"],inv);
    if(name!=Read(cityFile))return;
    dynamic obj=Json("https://api.open-meteo.com/v1/forecast?"+coords+"&current=temperature_2m,weather_code&hourly=temperature_2m&timezone=auto&forecast_days=2");
    DateTime now=DateTime.Parse((string)obj["current"]["time"],inv);var hh=new string[6];var tt=new string[6];
    for(int i=0;i<6;i++){hh[i]=i==0?"现在":now.AddHours(i).ToString("HH 时");tt[i]=Math.Round(Convert.ToDouble(obj["hourly"]["temperature_2m"][now.Hour+i],inv))+"°";}
    if(name!=city)return;
    region=location;summary=Wmo((int)obj["current"]["weather_code"]);degrees=Math.Round(Convert.ToDouble(obj["current"]["temperature_2m"],inv))+"°";temps=tt;hours=hh;weatherInfo="Open-Meteo";
   }catch{if(city==name){hours=null;weatherInfo="未获取到天气，点此检查城市或网络";}}
   finally{Interlocked.Exchange(ref fetching,0);}
  });
 }
 static void Moon(Graphics g,float x,float y){
  var s=g.Save();g.TranslateTransform(x,y);g.RotateTransform(-24);
  for(int i=8;i>0;i--)Dot(g,0,0,29+i*2,Color.FromArgb(4,255,222,159));
  using(var p=new System.Drawing.Drawing2D.GraphicsPath()){
   if(city!=""){p.AddArc(-27,-27,54,54,42,239);
   p.AddBezier(new PointF(5,-26.5f),new PointF(-17,-12),new PointF(-4,15),new PointF(20,18));}
   else{
    double frac=((DateTime.UtcNow-new DateTime(2000,1,6,18,14,0,DateTimeKind.Utc)).TotalDays%29.53059)/29.53059;
    var pp=new List<PointF>();float side=frac>.5?-1:1;
    Dot(g,0,0,27,Color.FromArgb(120,123,142,172));
    for(int k=0;k<=64;k++){double a=k*Math.PI/64;pp.Add(new PointF(side*27*(float)Math.Sin(a),27*(float)Math.Cos(a)));}
    for(int k=64;k>=0;k--){double a=k*Math.PI/64;pp.Add(new PointF(side*27*(float)(Math.Sin(a)*Math.Cos(frac*Math.PI*2)),27*(float)Math.Cos(a)));}
    p.AddPolygon(pp.ToArray());
   }p.CloseFigure();
   using(var b=new System.Drawing.Drawing2D.LinearGradientBrush(new Point(-12,-28),new Point(12,27),Color.FromArgb(255,248,204),Color.FromArgb(251,202,117)))g.FillPath(b,p);
  }
  g.Restore(s);
  foreach(var point in new[]{new PointF(33,-10),new PointF(25,-25),new PointF(34,5)}){
   float n=point.X<20?5:2.5f;Line(g,x+point.X-n,y+point.Y,x+point.X+n,y+point.Y,Color.LemonChiffon,1.4f);Line(g,x+point.X,y+point.Y-n,x+point.X,y+point.Y+n,Color.LemonChiffon,1.4f);
  }
 }
 void Weather(Graphics g){
  bool online=city!=""&&hours!=null;var d=DateTime.Now;
  Moon(g,54,67);
  if(!online){
   double age=(DateTime.UtcNow-new DateTime(2000,1,6,18,14,0,DateTimeKind.Utc)).TotalDays%29.53059;
   string phase=new[]{"新月","娥眉月","上弦月","盈凸月","满月","亏凸月","下弦月","残月"}[((int)Math.Round(age*8/29.53059))%8];
   T(g,phase,99,28,152,46,26,white,true);T(g,"月面照明  "+Math.Round(50-50*Math.Cos(age*2*Math.PI/29.53059))+"%",101,73,185,25,12.8f,light);
  }else{
   S(g,degrees,96,22,118,65,46,white);T(g,summary,102,84,159,23,13,light);
  }
  I(g,"\uE707",259,40,13,sky);T(g,online?region:city==""?"设置城市":city,270,26,93,28,13,white,false,true);
  T(g,city==""?"离线":online?"天气":weatherInfo=="正在更新"?"更新中":"未连接",267,55,97,24,11.5f,dim,false,true);
  Line(g,21,125,w-21,125,A(51));
  if(!online){
   T(g,d.ToString("M 月 d 日    dddd",zh),21,138,212,32,14,white,true);
   S(g,d.Year.ToString(),282,138,84,32,12,dim,false,true);
   for(int i=0;i<7;i++){
    var date=d.AddDays(i);int x=39+i*50;
    T(g,i==0?"今天":date.ToString("ddd",zh),x-24,176,48,24,11.8f,light,false,true);
    if(i==0)Dot(g,x,224,17,Color.FromArgb(216,234,255));
    S(g,date.Day.ToString(),x-22,209,44,28,15,i==0?Color.FromArgb(8,26,50):white,i==0,true);
   }
   T(g,city==""?"点击设置城市，开启天气预报":weatherInfo,12,251,w-24,28,11.5f,dim,false,true);
  }else{
   var hrs=hours;for(int i=0;i<6;i++){int x=41+i*59;
    T(g,hrs[i],x-25,149,50,26,12,light,false,true);
    S(g,temps[i],x-26,190,52,35,21,white,false,true);
   }
   S(g,"Open-Meteo",15,245,w-30,30,12,dim,false,true);
  }
 }
}
