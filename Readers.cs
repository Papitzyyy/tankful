// Usage readers built into the widget: no Node.js, no borrowed app parts.
// Each reader asks the AI app that is installed and signed in, so the numbers
// always belong to whichever account is signed in there right now.
// Only numbers are read. Tankful never opens sign-in or credential files.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using Microsoft.Win32.SafeHandles;

static class Readers{
 static readonly string home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
 static readonly string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
 static readonly string roaming=Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
 static long NowMs(){return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();}

 // One reading: percent left, reset (unix s, 0 = none), taken at (unix s).
 public class Row{public long Left,Reset,At;}
 public class Result{public Row[] Rows=new Row[2];public string Plan;}

 static Row Reading(double left,long resetMs,long atMs){
  long now=NowMs();
  if(double.IsNaN(left)||left<0||left>100||atMs>now+30000||atMs<now-900000)return null;
  if(resetMs!=0&&resetMs<=now)return null;
  return new Row{Left=(long)Math.Round(left),Reset=resetMs/1000,At=atMs/1000};
 }
 static Row Used(object value,object resetSec,long atMs){
  double v,r;
  if(!Num(value,out v)||!Num(resetSec,out r)||r<=0)return null;
  return Reading(100-v,(long)(r*1000),atMs);
 }
 static bool Num(object o,out double d){
  d=double.NaN;
  if(o==null||o is string||o is bool)return false;
  try{d=Convert.ToDouble(o,CultureInfo.InvariantCulture);return !double.IsNaN(d)&&!double.IsInfinity(d);}catch{return false;}
 }
 static object Get(object o,params string[] keys){
  foreach(var k in keys){var d=o as IDictionary<string,object>;if(d==null||!d.TryGetValue(k,out o))return null;}
  return o;
 }
 static readonly JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=int.MaxValue};
 static object Parse(string s){try{return json.DeserializeObject(s);}catch{return null;}}

 // ---------- Where each app lives ----------
 static string First(params string[] paths){foreach(var p in paths)if(File.Exists(p))return p;return null;}
 static string OnPath(string exe){
  foreach(var dir in (Environment.GetEnvironmentVariable("PATH")??"").Split(';')){
   try{var p=Path.Combine(dir.Trim().Trim('"'),exe);if(File.Exists(p))return p;}catch{}
  }
  return null;
 }
 public static string ClaudeExe(){
  return First(Path.Combine(home,@".local\bin\claude.exe"),Path.Combine(local,@"Programs\claude\claude.exe"),Path.Combine(roaming,@"npm\node_modules\@anthropic-ai\claude-code\bin\claude.exe"))??OnPath("claude.exe");
 }
 public static string CodexExe(){
  return First(Path.Combine(local,@"Programs\OpenAI\Codex\bin\codex.exe"))??OnPath("codex.exe");
 }
 public static string AgyExe(){
  return First(Path.Combine(local,@"agy\bin\agy.exe"))??OnPath("agy.exe");
 }
 static string CodexHome(){return Environment.GetEnvironmentVariable("CODEX_HOME")??Path.Combine(home,".codex");}
 // An app counts as present when its program is installed, or (Codex) its usage history exists.
 public static bool Installed(int n){
  if(n==0)return ClaudeExe()!=null;
  if(n==1)return CodexExe()!=null||Directory.Exists(Path.Combine(CodexHome(),"sessions"));
  return AgyExe()!=null;
 }

 public static Result Read(int n,bool live){
  try{
   if(n==0)return Claude();
   if(n==2)return Agy();
   if(!live)return new Result{Rows=Sessions()};
   var r=Codex();
   if(r.Rows[0]==null||r.Rows[1]==null){var f=Sessions();r.Rows[0]=r.Rows[0]??f[0];r.Rows[1]=r.Rows[1]??f[1];}
   return r;
  }catch{return new Result();}
 }

 // ---------- Codex: ask the Codex app server ----------
 static Result Codex(){
  var res=new Result();
  var exe=CodexExe();if(exe==null)return res;
  var psi=new ProcessStartInfo(exe,"app-server"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,WorkingDirectory=home,StandardOutputEncoding=Encoding.UTF8};
  using(var p=Process.Start(psi)){
   p.ErrorDataReceived+=delegate{};p.BeginErrorReadLine();
   Action<string> send=s=>{try{p.StandardInput.WriteLine(s);p.StandardInput.Flush();}catch{}};
   var end=DateTime.UtcNow.AddSeconds(14);
   bool limits=false,account=false;
   var reader=new Thread(()=>{
    try{
     string line;
     while((line=p.StandardOutput.ReadLine())!=null){
      var r=Parse(line);var id=Get(r,"id");if(id==null)continue;
      int i=Convert.ToInt32(id);
      if(i==1&&Get(r,"error")==null){
       send("{\"method\":\"initialized\"}");
       send("{\"method\":\"account/rateLimits/read\",\"id\":2,\"params\":{}}");
       send("{\"method\":\"account/read\",\"id\":3,\"params\":{}}");
      }
      if(i==2){CodexRows(Get(r,"result"),res);limits=true;}
      if(i==3){res.Plan=PlanName(Get(r,"result","account","planType") as string);account=true;}
      if(limits&&account)break;
     }
    }catch{}
   }){IsBackground=true};
   reader.Start();
   send("{\"method\":\"initialize\",\"id\":1,\"params\":{\"clientInfo\":{\"name\":\"tankful\",\"version\":\"2.8.0\"}}}");
   while(DateTime.UtcNow<end&&reader.IsAlive&&!(limits&&account))Thread.Sleep(40);
   if(limits&&!account)reader.Join(1500);
   try{p.StandardInput.Close();}catch{}
   try{if(!p.HasExited)p.Kill();}catch{}
  }
  return res;
 }
 static string PlanName(string t){
  if(string.IsNullOrEmpty(t)||t=="unknown")return null;
  return CultureInfo.InvariantCulture.TextInfo.ToTitleCase(t.ToLowerInvariant());
 }
 static void CodexRows(object r,Result res){
  var q=Get(r,"rateLimitsByLimitId","codex")??Get(r,"rateLimits");
  if(q==null)return;
  var id=Get(q,"limitId") as string;if(!string.IsNullOrEmpty(id)&&id!="codex")return;
  if(res.Plan==null)res.Plan=PlanName(Get(q,"planType") as string);
  long now=NowMs();
  foreach(var w in new[]{Get(q,"primary"),Get(q,"secondary")}){
   double mins;if(!Num(Get(w,"windowDurationMins"),out mins))continue;
   int i=mins==300?0:mins==10080?1:-1;if(i<0)continue;
   res.Rows[i]=Used(Get(w,"usedPercent"),Get(w,"resetsAt"),now);
  }
 }

 // ---------- Codex backup: its local usage history ----------
 // After an account switch the history still holds the old account's numbers,
 // so anything written before the latest sign-in is ignored.
 static Row[] Sessions(){
  var rows=new Row[2];
  string root=Path.Combine(CodexHome(),"sessions");
  long signedIn=0;
  try{var auth=Path.Combine(CodexHome(),"auth.json");if(File.Exists(auth))signedIn=new DateTimeOffset(File.GetLastWriteTimeUtc(auth)).ToUnixTimeMilliseconds();}catch{}
  var files=new List<string>();
  for(int day=0;day<8;day++){
   var d=DateTime.Now.AddDays(-day);
   var dir=Path.Combine(root,d.Year.ToString(),d.Month.ToString("00"),d.Day.ToString("00"));
   try{files.AddRange(Directory.GetFiles(dir,"*.jsonl").OrderByDescending(x=>x,StringComparer.Ordinal).Take(16));}catch{}
  }
  long budget=16L*1024*1024;
  foreach(var file in files){
   if(budget<=0)break;
   try{
    using(var fs=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
     long size=fs.Length;int len=(int)Math.Min(Math.Min(size,524288),budget);budget-=len;
     var b=new byte[len];fs.Seek(size-len,SeekOrigin.Begin);
     int got=0;while(got<len){int k=fs.Read(b,got,len-got);if(k<=0)break;got+=k;}
     var lines=Encoding.UTF8.GetString(b,0,got).Split('\n');
     for(int li=lines.Length-1;li>=0;li--){
      var l=lines[li];
      if(l.IndexOf("\"rate_limits\"",StringComparison.Ordinal)<0||l.IndexOf("\"token_count\"",StringComparison.Ordinal)<0)continue;
      var e=Parse(l);
      if(Get(e,"payload","type") as string!="token_count")continue;
      var q=Get(e,"payload","rate_limits");if(q==null)continue;
      var lid=Get(q,"limit_id") as string;if(!string.IsNullOrEmpty(lid)&&lid!="codex")continue;
      DateTimeOffset ts;if(!DateTimeOffset.TryParse(Get(e,"timestamp") as string,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out ts))continue;
      long at=ts.ToUnixTimeMilliseconds();if(at<signedIn)continue;
      foreach(var w in new[]{Get(q,"primary"),Get(q,"secondary")}){
       double mins;if(!Num(Get(w,"window_minutes"),out mins))continue;
       int i=mins==300?0:mins==10080?1:-1;if(i<0)continue;
       var v=Used(Get(w,"used_percent"),Get(w,"resets_at"),at);
       if(v!=null&&v.At>(rows[i]==null?0:rows[i].At))rows[i]=v;
      }
     }
    }
   }catch{}
  }
  return rows;
 }

 // ---------- Antigravity: agy usage --json ----------
 static Result Agy(){
  var res=new Result();
  var exe=AgyExe();if(exe==null)return res;
  var psi=new ProcessStartInfo(exe,"usage --json"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,WorkingDirectory=home,StandardOutputEncoding=Encoding.UTF8};
  psi.EnvironmentVariables["AGY_CLI_DISABLE_AUTO_UPDATE"]="true";
  string text;
  using(var p=Process.Start(psi)){
   p.ErrorDataReceived+=delegate{};p.BeginErrorReadLine();
   var task=p.StandardOutput.ReadToEndAsync();
   if(!p.WaitForExit(15000)){try{p.Kill();}catch{}return res;}
   text=task.Result;
  }
  var report=Parse(text);
  if(Get(report,"status") as string!="SUCCESS")return res;
  var groups=Get(report,"command","data","groups") as IEnumerable;if(groups==null)return res;
  long now=NowMs();
  foreach(var g in groups){
   var buckets=Get(g,"buckets") as IEnumerable;if(buckets==null)continue;
   foreach(var b in buckets){
    var win=Get(b,"window") as string;int i=win=="5h"?0:win=="weekly"?1:-1;
    double f;if(i<0||!Num(Get(b,"remaining_fraction"),out f))continue;
    long reset=0;DateTimeOffset rt;
    if(DateTimeOffset.TryParse(Get(b,"reset_time") as string,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out rt))reset=rt.ToUnixTimeMilliseconds();
    var v=Reading(f*100,reset,now);if(v==null)continue;
    var o=res.Rows[i];
    if(o==null||v.Left<o.Left||v.Left==o.Left&&o.Reset==0&&v.Reset!=0)res.Rows[i]=v;
   }
  }
  return res;
 }

 // ---------- Claude: Claude Code's own /usage screen, in a hidden Windows console ----------
 public static string ClaudeFolder(){
  var config=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"claude-workspace.txt");
  string cwd=Environment.GetEnvironmentVariable("PAPIMETER_CLAUDE_CWD");
  try{if(cwd==null&&File.Exists(config))cwd=File.ReadAllText(config).Trim();}catch{}
  return string.IsNullOrEmpty(cwd)?OwnFolder():cwd;
 }
 // An empty folder that only Tankful uses, so Claude Code never opens a real project.
 static string OwnFolder(){
  var d=Path.Combine(local,"Tankful","claude");
  try{Directory.CreateDirectory(d);}catch{}
  return d;
 }
 static Result Claude(){
  var res=new Result();
  var exe=ClaudeExe();if(exe==null)return res;
  string cwd=ClaudeFolder();if(!Path.IsPathRooted(cwd)||!Directory.Exists(cwd))return res;
  string cmd=Quote(exe)+" --strict-mcp-config --setting-sources user --settings "+Quote("{\"disableAllHooks\":true}")+" --tools \"\" -- /usage";
  var env=new Dictionary<string,string>{{"TERM","xterm-256color"},{"DISABLE_AUTOUPDATER","1"}};
  var text=new StringBuilder();
  Row[] found=null;
  bool own=string.Equals(Path.GetFullPath(cwd).TrimEnd('\\'),OwnFolder(),StringComparison.OrdinalIgnoreCase),answered=false;
  Pty.Run(cmd,cwd,env,126,48,18000,(chunk,write)=>{
   if(chunk.Contains("\x1b[6n"))write("\x1b[1;1R");
   text.Append(chunk);if(text.Length>90000)text.Remove(0,text.Length-90000);
   // First run only: Claude Code asks whether to trust the folder. Say yes for Tankful's own
   // empty folder; give up for any other folder so a real project is never trusted silently.
   if(!answered&&Regex.Replace(vt.Replace(text.ToString(),""),@"\s","").Contains("Itrustthisfolder")){
    if(!own)return true;
    answered=true;
    // "No, exit" is highlighted first: move down to "Yes, I trust this folder" and confirm.
    ThreadPool.QueueUserWorkItem(delegate{Thread.Sleep(400);write("\x1b[B");Thread.Sleep(300);write("\r");});
   }
   var rows=ClaudeRows(text.ToString());
   if(rows!=null&&rows[0]!=null&&rows[1]!=null){found=rows;return true;}
   return false;
  });
  if(found!=null)res.Rows=found;
  // TANKFUL_DEBUG=1 saves what the hidden console showed, for troubleshooting.
  if(Environment.GetEnvironmentVariable("TANKFUL_DEBUG")!=null)
   try{File.WriteAllText(Path.Combine(Path.GetTempPath(),"tankful-claude.txt"),"answered="+answered+" own="+own+"\n"+Regex.Replace(vt.Replace(text.ToString()," "),@"[ \t]+"," "));}catch{}
  return res;
 }
 static string Quote(string s){
  if(s.Length>0&&s.IndexOfAny(new[]{' ','\t','"'})<0)return s;
  var b=new StringBuilder("\"");int slashes=0;
  foreach(char c in s){
   if(c=='\\'){slashes++;continue;}
   if(c=='"'){b.Append('\\',slashes*2+1);}else b.Append('\\',slashes);
   slashes=0;b.Append(c);
  }
  b.Append('\\',slashes*2).Append('"');
  return b.ToString();
 }
 static readonly Regex vt=new Regex(@"\x1b\[[0-?]*[ -/]*[@-~]|\x1b\][^\x07\x1b]*(\x07|\x1b\\)|\x1b[@-Z\\-_]",RegexOptions.Compiled);
 static readonly Regex pair=new Regex(@"(\d{1,3})%used\W{0,3}resets([a-z\d,:]+)\([^)]*\)Currentweek\(allmodels\)[^\d%]{0,140}(\d{1,3})%used\W{0,3}resets([a-z\d,:]+)\(",RegexOptions.IgnoreCase|RegexOptions.Compiled);
 public static Row[] ClaudeRows(string data){
  var t=Regex.Replace(vt.Replace(data,""),@"[\s\u0000-\u001f]","");
  var m=pair.Match(t);if(!m.Success)return null;
  long now=NowMs();
  return new[]{Reading(100-int.Parse(m.Groups[1].Value),ResetTime(m.Groups[2].Value,false),now),Reading(100-int.Parse(m.Groups[3].Value),ResetTime(m.Groups[4].Value,true),now)};
 }
 static readonly Regex when=new Regex(@"^(?:([A-Za-z]{3})(\d{1,2}),?)?(\d{1,2})(?::(\d\d))?(am|pm)",RegexOptions.IgnoreCase);
 static long ResetTime(string s,bool weekly){
  // Older Claude Code: "7:50pm" for the session, "Dec 21, 2am" for the week. Newer: a date on both.
  var m=when.Match(s);if(!m.Success||weekly&&!m.Groups[1].Success)return 0;
  var now=DateTime.Now;var r=now.Date;bool dated=m.Groups[1].Success;
  if(dated){
   int month="janfebmaraprmayjunjulaugsepoctnovdec".IndexOf(m.Groups[1].Value.ToLowerInvariant(),StringComparison.Ordinal);
   if(month<0||month%3!=0)return 0;
   int day=int.Parse(m.Groups[2].Value);
   try{r=new DateTime(now.Year,month/3+1,day);}catch{return 0;}
  }
  int hour=int.Parse(m.Groups[3].Value)%12+(m.Groups[5].Value.ToLowerInvariant()=="pm"?12:0);
  r=r.AddHours(hour).AddMinutes(m.Groups[4].Success?int.Parse(m.Groups[4].Value):0);
  if(r<=now)r=dated?r.AddYears(1):r.AddDays(1);
  if((r-now).TotalHours>(weekly?169:5.1))return 0;
  return new DateTimeOffset(r).ToUnixTimeMilliseconds();
 }
}

// Hidden pseudo console (Windows 10 1809+). Lets Tankful open Claude Code's screen without node-pty.
static class Pty{
 [StructLayout(LayoutKind.Sequential)]struct COORD{public short X,Y;}
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]struct STARTUPINFO{public int cb;public string lpReserved,lpDesktop,lpTitle;public int dwX,dwY,dwXSize,dwYSize,dwXCountChars,dwYCountChars,dwFillAttribute,dwFlags;public short wShowWindow,cbReserved2;public IntPtr lpReserved2,hStdInput,hStdOutput,hStdError;}
 [StructLayout(LayoutKind.Sequential)]struct STARTUPINFOEX{public STARTUPINFO StartupInfo;public IntPtr lpAttributeList;}
 [StructLayout(LayoutKind.Sequential)]struct PROCESS_INFORMATION{public IntPtr hProcess,hThread;public int dwProcessId,dwThreadId;}
 [DllImport("kernel32.dll",SetLastError=true)]static extern bool CreatePipe(out SafeFileHandle r,out SafeFileHandle w,IntPtr sa,int size);
 [DllImport("kernel32.dll",SetLastError=true)]static extern int CreatePseudoConsole(COORD size,SafeFileHandle input,SafeFileHandle output,uint flags,out IntPtr pc);
 [DllImport("kernel32.dll",SetLastError=true)]static extern void ClosePseudoConsole(IntPtr pc);
 [DllImport("kernel32.dll",SetLastError=true)]static extern bool InitializeProcThreadAttributeList(IntPtr list,int count,int flags,ref IntPtr size);
 [DllImport("kernel32.dll",SetLastError=true)]static extern bool UpdateProcThreadAttribute(IntPtr list,uint flags,IntPtr attr,IntPtr value,IntPtr size,IntPtr prev,IntPtr ret);
 [DllImport("kernel32.dll",SetLastError=true)]static extern void DeleteProcThreadAttributeList(IntPtr list);
 [DllImport("kernel32.dll",SetLastError=true,CharSet=CharSet.Unicode)]static extern bool CreateProcessW(string app,StringBuilder cmd,IntPtr pa,IntPtr ta,bool inherit,uint flags,IntPtr env,string dir,ref STARTUPINFOEX si,out PROCESS_INFORMATION pi);
 [DllImport("kernel32.dll",SetLastError=true)]static extern bool TerminateProcess(IntPtr p,uint code);
 [DllImport("kernel32.dll",SetLastError=true)]static extern bool CloseHandle(IntPtr h);
 const uint EXTENDED_STARTUPINFO_PRESENT=0x80000,CREATE_UNICODE_ENVIRONMENT=0x400;
 static readonly IntPtr PSEUDOCONSOLE=(IntPtr)0x20016;

 // onData gets each output chunk and a writer; return true to stop early.
 public static void Run(string command,string dir,Dictionary<string,string> extraEnv,short cols,short rows,int timeoutMs,Func<string,Action<string>,bool> onData){
  SafeFileHandle inRead,inWrite,outRead,outWrite;
  if(!CreatePipe(out inRead,out inWrite,IntPtr.Zero,0))return;
  if(!CreatePipe(out outRead,out outWrite,IntPtr.Zero,0)){inRead.Dispose();inWrite.Dispose();return;}
  IntPtr pc=IntPtr.Zero,list=IntPtr.Zero,envBlock=IntPtr.Zero;
  var pi=new PROCESS_INFORMATION();
  try{
   if(CreatePseudoConsole(new COORD{X=cols,Y=rows},inRead,outWrite,0,out pc)!=0)return;
   inRead.Dispose();outWrite.Dispose();
   IntPtr size=IntPtr.Zero;
   InitializeProcThreadAttributeList(IntPtr.Zero,1,0,ref size);
   list=Marshal.AllocHGlobal(size);
   if(!InitializeProcThreadAttributeList(list,1,0,ref size))return;
   if(!UpdateProcThreadAttribute(list,0,PSEUDOCONSOLE,pc,(IntPtr)IntPtr.Size,IntPtr.Zero,IntPtr.Zero))return;
   var si=new STARTUPINFOEX();si.StartupInfo.cb=Marshal.SizeOf(typeof(STARTUPINFOEX));si.lpAttributeList=list;si.StartupInfo.dwFlags=0x100; // STARTF_USESTDHANDLES with empty handles keeps output inside the hidden console
   var vars=new SortedDictionary<string,string>(StringComparer.OrdinalIgnoreCase);
   foreach(DictionaryEntry e in Environment.GetEnvironmentVariables())vars[(string)e.Key]=(string)e.Value;
   foreach(var kv in extraEnv)vars[kv.Key]=kv.Value;
   var block=new StringBuilder();foreach(var kv in vars)block.Append(kv.Key).Append('=').Append(kv.Value).Append('\0');block.Append('\0');
   envBlock=Marshal.StringToHGlobalUni(block.ToString());
   if(!CreateProcessW(null,new StringBuilder(command),IntPtr.Zero,IntPtr.Zero,false,EXTENDED_STARTUPINFO_PRESENT|CREATE_UNICODE_ENVIRONMENT,envBlock,dir,ref si,out pi))return;
   using(var input=new FileStream(inWrite,FileAccess.Write))
   using(var output=new FileStream(outRead,FileAccess.Read)){
    var decoder=Encoding.UTF8.GetDecoder();
    var done=new ManualResetEvent(false);
    Action<string> write=s=>{try{var b=Encoding.UTF8.GetBytes(s);input.Write(b,0,b.Length);input.Flush();}catch{}};
    var reader=new Thread(()=>{
     var buf=new byte[8192];var chars=new char[8192];
     try{
      int n;
      while((n=output.Read(buf,0,buf.Length))>0){
       int c=decoder.GetChars(buf,0,n,chars,0);
       if(onData(new string(chars,0,c),write))break;
      }
     }catch{}
     done.Set();
    }){IsBackground=true};
    reader.Start();
    done.WaitOne(timeoutMs);
    try{TerminateProcess(pi.hProcess,0);}catch{}
    if(pc!=IntPtr.Zero){ClosePseudoConsole(pc);pc=IntPtr.Zero;}
    reader.Join(1000);
   }
  }finally{
   if(pc!=IntPtr.Zero)ClosePseudoConsole(pc);
   if(pi.hProcess!=IntPtr.Zero){try{TerminateProcess(pi.hProcess,0);}catch{}CloseHandle(pi.hProcess);}
   if(pi.hThread!=IntPtr.Zero)CloseHandle(pi.hThread);
   if(list!=IntPtr.Zero){DeleteProcThreadAttributeList(list);Marshal.FreeHGlobal(list);}
   if(envBlock!=IntPtr.Zero)Marshal.FreeHGlobal(envBlock);
   inRead.Dispose();outWrite.Dispose();inWrite.Dispose();outRead.Dispose();
  }
 }
}
