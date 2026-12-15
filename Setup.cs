using System;
using System.IO;
using System.Diagnostics;
using System.Reflection;
using System.Windows.Forms;
using System.Runtime.InteropServices;
[assembly:AssemblyTitle("Tankful Setup")]
[assembly:AssemblyProduct("Tankful")]
[assembly:AssemblyVersion("2.5.0.0")]
class Setup{
static string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs");
static string dir=Path.Combine(root,"PapimeterAI");
static string[] files={"PapimeterAI.exe","Usage.cjs","PapimeterAI.ico","PapimeterAI.png","PapimeterAI.cs"};
static void Extract(string target){
Directory.CreateDirectory(target);
foreach(string name in files){
using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
using(var output=File.Create(Path.Combine(target,name)))stream.CopyTo(output);
}}
delegate bool Callback(IntPtr h,IntPtr l);
[DllImport("user32.dll")]static extern bool EnumWindows(Callback cb,IntPtr l);
[DllImport("user32.dll")]static extern int GetWindowThreadProcessId(IntPtr h,out int id);
[DllImport("user32.dll")]static extern bool PostMessage(IntPtr h,int msg,IntPtr a,IntPtr b);
[DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr h);
static void CloseWidget(string path){
foreach(var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(path))){
if(!String.Equals(p.MainModule.FileName,path,StringComparison.OrdinalIgnoreCase))continue;
EnumWindows(delegate(IntPtr h,IntPtr l){int id;GetWindowThreadProcessId(h,out id);if(id==p.Id&&IsWindowVisible(h))PostMessage(h,16,IntPtr.Zero,IntPtr.Zero);return true;},IntPtr.Zero);
if(!p.WaitForExit(4000))throw new Exception("Please quit "+p.ProcessName+" and run setup again.");
}}
[STAThread]static int Main(string[] args){
bool test=args.Length==1&&args[0]=="/test";bool quiet=Array.IndexOf(args,"/quiet")>=0;
try{
if(test){Extract(Path.Combine(Path.GetTempPath(),"PapiVerify25"));return 0;}
if(!quiet&&MessageBox.Show("Install Tankful for this Windows account?\n\nSetup will add a Start menu shortcut and launch the widget. Live readings require the signed-in provider clients.\n\n"+dir,"Tankful Setup",MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return 0;
if(!File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"nodejs","node.exe")))throw new Exception("This personal build requires Node.js 24 in Program Files.");
string exe=Path.Combine(dir,"PapimeterAI.exe");
CloseWidget(exe);
Extract(dir);
dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
dynamic shortcut=shell.CreateShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"Tankful.lnk"));try{File.Delete(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"PapimeterAI.lnk"));}catch{}
shortcut.TargetPath=exe;shortcut.WorkingDirectory=dir;shortcut.IconLocation=exe+",0";shortcut.Save();

Process.Start(new ProcessStartInfo(exe){WorkingDirectory=dir});return 0;
}catch(Exception ex){if(!test&&!quiet)MessageBox.Show(ex.Message,"Tankful Setup",MessageBoxButtons.OK,MessageBoxIcon.Error);return 1;}
}
}
