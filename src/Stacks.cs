using System;
using System.Drawing;
using System.Linq;
using System.IO;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Threading.Tasks;

partial class Dock{
 static FileStack stack;
 static void OpenStack(bool stored){
  if(host==null)return;
  host.DismissFlyout();host.CloseSliders();
  if(stack!=null&&!stack.IsDisposed){
   bool same=stack.stored==stored;stack.Close();if(same)return;
  }
  var win=stack=new FileStack(stored);
  var b=Screen.PrimaryScreen.Bounds;
  int slot=Array.IndexOf(apps,"下载");
  int anchor=stored?b.Left+b.Width/2:host.Left+(int)(host.Pos(Math.Max(slot,0))*host.z);
  int top=stored?windows.Where(k=>k.kind==7&&k.Visible).Select(k=>k.Bottom+6).DefaultIfEmpty(b.Top+12).First():host.PanelEdge-win.Height;
  win.Location=new Point(host.Clamp(anchor-win.Width/2,b.Left+8,b.Right-win.Width-8),host.Clamp(top,b.Top+5,b.Bottom-win.Height-5));
  win.Show();win.Activate();SetForegroundWindow(win.Handle);
 }
 // Keep an existing multi-selection on mouse-down until a drag or click is known.
 sealed class StackList:ListBox{
  Point origin;bool drag,held;
  public Action StartFiles;
  protected override void WndProc(ref Message msg){
   if(msg.Msg==0x201&&SelectedIndices.Count>1&&Control.ModifierKeys==Keys.None){
    Point p=new Point(unchecked((int)msg.LParam.ToInt64()));int at=IndexFromPoint(p);
    if(at>=0&&GetSelected(at)){origin=p;drag=held=true;Focus();Capture=true;return;}
   }
   base.WndProc(ref msg);
  }
  protected override void OnMouseDown(MouseEventArgs e){
   origin=e.Location;int index=IndexFromPoint(origin);drag=e.Button==MouseButtons.Left&&index>=0;
   held=drag&&Control.ModifierKeys==Keys.None&&SelectedIndices.Count>1&&GetSelected(index);
   if(held){Focus();Capture=true;}else base.OnMouseDown(e);
  }
  protected override void OnMouseMove(MouseEventArgs e){
   if(drag&&e.Button==MouseButtons.Left&&Math.Abs(e.X-origin.X)+Math.Abs(e.Y-origin.Y)>10){
    held=drag=false;Capture=false;if(StartFiles!=null)StartFiles();return;
   }
   if(!held)base.OnMouseMove(e);
  }
  protected override void OnMouseUp(MouseEventArgs e){
   if(held){int i=IndexFromPoint(origin);ClearSelected();if(i>=0)SetSelected(i,true);Capture=false;}
   held=drag=false;base.OnMouseUp(e);
  }
 }
 sealed class FileStack:DarkForm{
  internal readonly bool stored;
  StackList rows;Label state;Button action;
  int epoch;string[] contents=new string[0];bool updating;
  public FileStack(bool saved):base(saved?"灵动岛  ·  暂存":"最近下载",455,408){
   stored=saved;AllowDrop=stored;
   rows=new StackList{SelectionMode=SelectionMode.MultiExtended,DrawMode=DrawMode.OwnerDrawFixed,BorderStyle=BorderStyle.None,IntegralHeight=false,ItemHeight=D(37)};
   Add(rows,16,48,423,260);rows.DrawItem+=DrawFile;
   state=LabelAt("正在读取…",19,311,420,33);
   Btn("速览",17,354,73,36,Look);
   Btn("复制",96,354,73,36,CopySelected);
   action=Btn(saved?"移出暂存":"暂存到岛",175,354,112,36,MoveSelection);
   Btn(saved?"复制全部":"打开下载目录",293,354,145,36,delegate{
    if(stored)Copy(contents);else{Close();PaintKit.Launch(DownloadRoot);}
   });
   rows.SelectedIndexChanged+=delegate{if(!updating)Caption();};
   rows.DoubleClick+=delegate{OpenSelected();};
   rows.StartFiles=delegate{
    var data=Chosen();if(data.Length==0)return;
    rows.DoDragDrop(new DataObject(DataFormats.FileDrop,data),DragDropEffects.Copy|DragDropEffects.Link);
   };
   KeyDown+=delegate(object sender,KeyEventArgs e){
    if(e.KeyCode==Keys.Space)Look();
    else if(e.KeyCode==Keys.Return)OpenSelected();
    else if(e.KeyCode==Keys.F5)Reload();
    else if(e.Control&&e.KeyCode==Keys.C)CopySelected();
    else if(e.Control&&e.KeyCode==Keys.A){updating=true;rows.BeginUpdate();for(int i=0;i<contents.Length;i++)rows.SetSelected(i,true);rows.EndUpdate();updating=false;Caption();}
    else if(e.KeyCode==Keys.Delete&&stored)MoveSelection();
    else return;
    e.SuppressKeyPress=true;
   };
   DragEnter+=delegate(object o,DragEventArgs e){if(e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=(e.AllowedEffect&DragDropEffects.Link)!=0?DragDropEffects.Link:e.AllowedEffect&DragDropEffects.Copy;};
   DragDrop+=delegate(object o,DragEventArgs e){SaveShelf(e.Data.GetData(DataFormats.FileDrop) as string[]);};
   Shown+=delegate{Reload();rows.Focus();};
   FormClosed+=delegate{epoch++;if(stack==this)stack=null;};
  }
  void Caption(){
   state.Text=contents.Length==0?(stored?"把文件拖到这里或灵动岛，原件留在原处":"暂无下载项目"):
    (stored?contents.Length+" / 40 项":"最近 "+contents.Length+" 项")+"   ·   已选 "+rows.SelectedIndices.Count+" 项   ·   Ctrl 多选，拖出复制";
   action.Enabled=rows.SelectedIndices.Count>0;
  }
  public async void Reload(){
   int id=++epoch;
   try{
    var paths=stored?shelf.ToArray():await Task.Run(()=>Finder.Children(DownloadRoot,36));
    if(id!=epoch||IsDisposed)return;
    var selected=new HashSet<string>(rows.SelectedItems.Cast<string>(),StringComparer.OrdinalIgnoreCase);
    int scroll=rows.TopIndex;
    updating=true;rows.BeginUpdate();
    try{
     contents=paths;rows.Items.Clear();rows.Items.AddRange(paths);
     for(int i=0;i<paths.Length;i++)if(selected.Contains(paths[i]))rows.SetSelected(i,true);
     if(rows.SelectedIndices.Count==0&&paths.Length>0)rows.SetSelected(0,true);
     if(scroll>0&&scroll<paths.Length)rows.TopIndex=scroll;
    }finally{rows.EndUpdate();updating=false;}
    Caption();
   }catch{if(!IsDisposed)state.Text="暂时无法读取，按 F5 重试";}
  }
  void DrawFile(object o,DrawItemEventArgs e){
   if(e.Index<0||e.Index>=contents.Length)return;
   string file=contents[e.Index],ext=Path.GetExtension(file).TrimStart('.').ToUpperInvariant();
   string tag=stored?Path.GetFileName(Path.GetDirectoryName(file)):ext.Length>0?ext:"—";
   Row(e,Path.GetFileName(file),tag);
  }
  string[] Chosen(){return rows.SelectedItems.Cast<string>().Where(f=>File.Exists(f)||Directory.Exists(f)).ToArray();}
  void OpenSelected(){if(rows.SelectedItem!=null)PaintKit.Launch((string)rows.SelectedItem);}
  void Look(){if(rows.SelectedIndex>=0)QuickLook.ShowItem((string)rows.SelectedItem,Browse);}
  void Browse(int delta){
   if(IsDisposed)return;
   int at=rows.SelectedIndex+delta;
   if(at<0||at>=contents.Length)return;
   rows.ClearSelected();rows.SelectedIndex=at;Look();
  }
  void CopySelected(){Copy(Chosen());}
  void Copy(string[] files){
   var paths=new System.Collections.Specialized.StringCollection();
   paths.AddRange(files.Where(f=>File.Exists(f)||Directory.Exists(f)).ToArray());
   if(paths.Count==0){state.Text="没有可复制的本地项目";return;}
   try{Clipboard.SetFileDropList(paths);state.Text="已复制 "+paths.Count+" 项，按 Ctrl + V 粘贴";}catch{state.Text="剪贴板忙，请重试";}
  }
  void MoveSelection(){
   if(stored){
    var remove=new HashSet<string>(rows.SelectedItems.Cast<string>(),StringComparer.OrdinalIgnoreCase);
    shelf.RemoveAll(remove.Contains);Reload();
   }else{var data=Chosen();if(data.Length>0){SaveShelf(data);state.Text="已暂存，点灵动岛中键取出";}}
  }
 }
}
