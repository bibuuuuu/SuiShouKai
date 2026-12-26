using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Globalization;
using System.Web.Script.Serialization;
using System.Collections.Generic;

namespace Quick {
 public sealed class Quota {
  public sealed class Window {
   public double? usedPercent {get;set;}
   public int? windowDurationMins {get;set;}
   public long? resetsAt {get;set;}
   public bool Valid(long now){
    return usedPercent.HasValue&&!double.IsNaN(usedPercent.Value)&&!double.IsInfinity(usedPercent.Value)
     &&(!resetsAt.HasValue||resetsAt.Value>now);
   }
   string Period(string fallback){
    int minutes=windowDurationMins.GetValueOrDefault();
    if(minutes<=0)return fallback;
    return minutes==10080?"周":minutes%1440==0?minutes/1440+"天":minutes%60==0?minutes/60+"h":minutes+"分";
   }
   // resetsAt is an absolute Unix timestamp. Never count down from the plan duration.
   string Countdown(long now){
    long left=resetsAt.Value-now;
    string day=left>=86400?(left/86400)+"天 ":"";
    return day+String.Format(CultureInfo.InvariantCulture,"{0:00}:{1:00}:{2:00}",left/3600%24,left/60%60,left%60);
   }
   internal string Display(long now,bool multiple,string fallback){
    string remaining=Math.Max(0,Math.Min(100,100-usedPercent.Value)).ToString("0.#",CultureInfo.InvariantCulture)+"%";
    if(!multiple)return remaining+" · "+(resetsAt.HasValue?Countdown(now)+" 后重置":"重置时间未知");
    return Period(fallback)+" "+remaining+" ("+(resetsAt.HasValue?Countdown(now):"重置时间未知")+")";
   }
  }
  public Window primary {get;set;}
  public Window secondary {get;set;}
  public string limitId {get;set;}
  public string Display(long now){
   bool first=primary!=null&&primary.Valid(now),second=secondary!=null&&secondary.Valid(now);
   if(!first&&!second)return null;
   if(first&&second)return "Codex 剩余  "+primary.Display(now,true,"主")+" · "+secondary.Display(now,true,"次");
   return "Codex 剩余 "+(first?primary:secondary).Display(now,false,null);
  }
  public sealed class Reply {
   public int? id {get;set;}
   public Result result {get;set;}
  }
  public sealed class Result {
   public Dictionary<string,Quota> rateLimitsByLimitId {get;set;}
   public Quota rateLimits {get;set;}
   public Quota Choose(){
    Quota q;
    if(rateLimitsByLimitId!=null && rateLimitsByLimitId.TryGetValue("codex",out q))return q;
    return rateLimits!=null&&(rateLimits.limitId==null||rateLimits.limitId=="codex")?rateLimits:null;
   }
  }
  static string FindClient(){
   // Use the installed desktop client or the official npm package. Never search the launcher's cwd.
   var root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OpenAI","Codex","bin");
   if(Directory.Exists(root)){
    var client=Directory.GetDirectories(root).Select(d=>Path.Combine(d,"codex.exe")).Where(File.Exists)
      .OrderByDescending(f=>File.GetLastWriteTimeUtc(f)).FirstOrDefault();
    if(client!=null)return client;
   }
   string npm=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),@"npm\node_modules\@openai\codex\node_modules\@openai\codex-win32-x64\vendor\x86_64-pc-windows-msvc");
   foreach(var sub in new[]{"bin","codex"}){
    string exe=Path.Combine(npm,sub,"codex.exe");
    if(File.Exists(exe))return exe;
   }
   return null;
  }
  // Official app-server stdio RPC. The Codex client manages the login itself.
  public static Quota Read(){
   string client=FindClient();
   if(client==null)return null;
   var start=new ProcessStartInfo(client,"app-server"){
    WorkingDirectory=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
    UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,
    RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8
   };
   using(var proc=Process.Start(start)){
    try{
     proc.BeginErrorReadLine();
     var json=new JavaScriptSerializer();
     var clock=Stopwatch.StartNew();
     proc.StandardInput.WriteLine(@"{""id"":1,""method"":""initialize"",""params"":{""clientInfo"":{""name"":""suishoukai"",""title"":""SuiShouKai"",""version"":""1.7.1""}}}");
     while(clock.ElapsedMilliseconds<20000){
      var read=proc.StandardOutput.ReadLineAsync();
      if(!read.Wait(Math.Max(1,20000-(int)clock.ElapsedMilliseconds))||read.Result==null)break;
      var reply=json.Deserialize<Reply>(read.Result);
      if(reply==null||!reply.id.HasValue)continue;
      if(reply.result==null)return null;
      if(reply.id==1){
       proc.StandardInput.WriteLine(@"{""method"":""initialized"",""params"":{}}");
       proc.StandardInput.WriteLine(@"{""id"":2,""method"":""account/rateLimits/read"",""params"":null}");
      }
      if(reply.id==2)return reply.result.Choose();
     }
     return null;
    }finally{
     try{proc.StandardInput.Close();}catch(IOException){}
     if(!proc.WaitForExit(1200))proc.Kill();
    }
   }
  }
 }
}




