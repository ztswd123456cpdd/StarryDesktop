using System;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using System.Threading;

[ComImport, Guid("6d5140c1-7436-11ce-8034-00aa006009fa"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Services {
 [PreserveSig]int QueryService(ref Guid service,ref Guid iid,[MarshalAs(UnmanagedType.Interface)]out object obj);
}
[ComImport, Guid("000214e2-0000-0000-c000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Browser {
 void M1();void M2();void M3();void M4();void M5();void M6();void M7();void M8();void M9();void M10();void M11();void M12();
 void QueryActiveShellView([MarshalAs(UnmanagedType.Interface)]out object view);
}
[ComImport,Guid("1af3a467-214f-4298-908e-06b03e0b39f9"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface View2 {
 void M01();void M02();void M03();void M04();void M05();void M06();void M07();void M08();void M09();void M10();void M11();void M12();void M13();void M14();
 void SetGroupBy();void GetGroupBy();void SetViewProperty();void GetViewProperty();void SetTileViewProperties();void SetExtendedTileViewProperties();void SetText();
 void SetCurrentFolderFlags(uint mask,uint value);
 void GetCurrentFolderFlags(out uint value);
}
class Desktop {
 [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
 static extern bool SystemParametersInfo(int command,int size,string path,int flags);
 static View2 View(){
  dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
  dynamic windows=shell.Windows();object loc=0,root=null;int handle;
  object disp=windows.FindWindowSW(ref loc,ref root,8,out handle,1);
  if(disp==null)throw new Exception("Desktop unavailable");
  Guid svc=new Guid("4c96be40-915c-11cf-99d3-00aa004ae837"),iid=typeof(Browser).GUID;
  object raw,view;Marshal.ThrowExceptionForHR(((Services)disp).QueryService(ref svc,ref iid,out raw));
  ((Browser)raw).QueryActiveShellView(out view);return (View2)view;
 }
 public static void Icons(string action){
  var v=View();uint f;v.GetCurrentFolderFlags(out f);
  if(action!="get"){
   uint next=action=="hide"?4096u:action=="show"?0u:4096u&(~f);
   v.SetCurrentFolderFlags(4096,next);v.GetCurrentFolderFlags(out f);
   if((f&4096u)!=next)throw new Exception("Desktop setting was not applied");
   using(var k=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced",true)) k.SetValue("HideIcons",(int)(next/4096),RegistryValueKind.DWord);
  }
  Console.WriteLine("Flags 0x{0:X8}, hidden: {1}",f,(f&4096u)!=0);
 }
 public static void ApplyWall(string path){
  string full=Path.GetFullPath(path);
  if(!File.Exists(full))throw new FileNotFoundException(full);if(!SystemParametersInfo(20,0,full,3))throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
 }
}
