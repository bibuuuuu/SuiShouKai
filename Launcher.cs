using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using System.IO;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Windows.Markup;
using System.Windows.Automation;
using Forms=System.Windows.Forms;
using Drawing=System.Drawing;
using Pt=System.Drawing.Point;
using Box=System.Drawing.Rectangle;
using Microsoft.Win32;
[assembly:AssemblyTitle("随手开")]
[assembly:AssemblyDescription("鼠标跟随式快捷启动器")]
[assembly:AssemblyVersion("1.7.1.0")]
namespace Quick {
public class Entry {
 public string Name, Target, Picture;
 public bool Folder;
 public Entry(string name,string path,bool folder){
  Target=path; Folder=folder; Name=name;
  if(String.IsNullOrWhiteSpace(Name)){
   string clean=path.TrimEnd('\\','/');
   Name=folder?Path.GetFileName(clean):Path.GetFileNameWithoutExtension(clean);
   if(String.IsNullOrEmpty(Name)) Name=path;
  }
 }
 public static string Normalize(string input){
  string s=Environment.ExpandEnvironmentVariables(input.Trim().Trim('"')).Replace('/','\\');
  if(!(s.StartsWith(@"\\") || (s.Length>=3 && Char.IsLetter(s[0]) && s[1]==':' && s[2]=='\\')))
   throw new ArgumentException("请填写完整路径，例如 D:\\工作 或 C:\\Windows\\notepad.exe。");
  string full=Path.GetFullPath(s);
  return full.Length>Path.GetPathRoot(full).Length?full.TrimEnd('\\'):full;
 }
 public static Entry From(string name,string input){
  string path=Normalize(input);
  bool folder=Directory.Exists(path);
  if(!folder && !File.Exists(path)) throw new IOException("找不到该位置，请检查路径或驱动器。\n"+path);
  return new Entry(name.Trim(),path,folder);
 }
 public void Launch(){
  if(Folder?!Directory.Exists(Target):!File.Exists(Target)) throw new IOException("路径已失效。点右侧的「⋯」可重新编辑。\n"+Target);
  var p=new ProcessStartInfo(Target){UseShellExecute=true};
  if(!Folder) p.WorkingDirectory=Path.GetDirectoryName(Target);
  using(Process child=Process.Start(p)){}
 }
}
public class Config {
 public List<Entry> Items=new List<Entry>();
 // Preserve the user's manual order. The recent entry is projected into a fixed row.
 public Entry Recent;
 public List<Entry> Regular(){return Items.Where(item=>item!=Recent).ToList();}
 public bool Launch(Entry item){
  item.Launch();
  if(Recent==item)return false;
  Recent=item;return true;
 }
 public void Remove(Entry item){
  if(Recent==item)Recent=null;
  Items.Remove(item);
 }
 public void Replace(Entry old,Entry updated){
  Items[Items.IndexOf(old)]=updated;
  if(Recent==old)Recent=String.Equals(old.Target,updated.Target,StringComparison.OrdinalIgnoreCase)?updated:null;
 }
 public const int DefaultDelay=80,MinDelay=20,MaxDelay=2000;
 public int Delay=DefaultDelay;
 public bool Always, Pinned, ShowQuota=true, ShowReadyRing=true, CodexHotKey=true;
 public string Picture;
 public int X,Y;
 public static readonly string FileName=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"随手开.xml");
 public static Config Load(){
  Config c=new Config();
  if(!File.Exists(FileName)){
   string download=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads");
   IntPtr mem;
   if(Native.SHGetKnownFolderPath(new Guid("374DE290-123F-4565-9164-39C4925E467B"),0,IntPtr.Zero,out mem)==0){
    download=Marshal.PtrToStringUni(mem); Marshal.FreeCoTaskMem(mem);
   }
   c.Default("桌面",Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
   c.Default("下载",download);
   c.Default("文档",Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
   c.Default("记事本",Path.Combine(Environment.SystemDirectory,"notepad.exe"));
   return c;
  }
  XElement root=XElement.Load(FileName);
  if(root.Name!="Launcher")throw new InvalidDataException("配置格式不正确");
  int delay;
  if(int.TryParse((string)root.Attribute("stillMs"),out delay) && delay>=MinDelay && delay<=MaxDelay)c.Delay=delay;
  c.Always=(bool?)root.Attribute("always")??false; c.Pinned=(bool?)root.Attribute("pinned")??false;
  c.ShowQuota=(bool?)root.Attribute("showQuota")??true;
  c.ShowReadyRing=(bool?)root.Attribute("showReadyRing")??true;
  c.CodexHotKey=(bool?)root.Attribute("codexAltQ")??true;
  c.X=(int?)root.Attribute("x")??0; c.Y=(int?)root.Attribute("y")??0;
  c.Picture=(string)root.Element("Picture");
  foreach(var n in root.Elements("Item")){
   var item=new Entry((string)n.Attribute("name"),Entry.Normalize((string)n.Attribute("path")),(bool)n.Attribute("folder")){Picture=(string)n.Element("Picture")};
   c.Items.Add(item);
   if(c.Recent==null && (string)n.Attribute("recent")=="true")c.Recent=item;
  }
  return c;
 }
 void Default(string name,string path){
  if(Directory.Exists(path)||File.Exists(path)) Items.Add(Entry.From(name,path));
 }
 public void Save(){
  var root=new XElement("Launcher",new XAttribute("showQuota",ShowQuota),new XAttribute("stillMs",Delay),new XAttribute("always",Always),new XAttribute("pinned",Pinned),new XAttribute("x",X),new XAttribute("y",Y),
   new XAttribute("showReadyRing",ShowReadyRing),new XAttribute("codexAltQ",CodexHotKey),
   Picture==null?null:new XElement("Picture",Picture),
   Items.Select(i=>new XElement("Item",new XAttribute("name",i.Name),new XAttribute("path",i.Target),new XAttribute("folder",i.Folder),i==Recent?new XAttribute("recent",true):null,i.Picture==null?null:new XElement("Picture",i.Picture))));
  string temp=FileName+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{ root.Save(temp);
   if(File.Exists(FileName)){if(!Native.MoveFileEx(temp,FileName,9))throw new System.ComponentModel.Win32Exception();}
   else File.Move(temp,FileName);
  }finally{if(File.Exists(temp)) File.Delete(temp);}
 }
}
static class Native {
 const int GWL_EXSTYLE=-20, WS_EX_TOOLWINDOW=0x80, WS_EX_APPWINDOW=0x40000;
 const uint WDA_EXCLUDEFROMCAPTURE=0x11;
 [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int GetWindowLong(IntPtr h,int index);
 [DllImport("user32.dll",EntryPoint="SetWindowLongW")] static extern int SetWindowLong(IntPtr h,int index,int value);
 [DllImport("user32.dll",SetLastError=true)] static extern bool SetWindowDisplayAffinity(IntPtr h,uint mode);
 [DllImport("user32.dll")] static extern int SetWindowRgn(IntPtr h,IntPtr region,bool redraw);
 [DllImport("gdi32.dll")] static extern IntPtr CreateRoundRectRgn(int x,int y,int right,int bottom,int width,int height);
 [DllImport("gdi32.dll")] static extern IntPtr CreateEllipticRgn(int x,int y,int right,int bottom);
 [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
 public static void ToolWindow(IntPtr h){
  int style=GetWindowLong(h,GWL_EXSTYLE);
  int next=(style|WS_EX_TOOLWINDOW)&~WS_EX_APPWINDOW;
  if(next!=style)SetWindowLong(h,GWL_EXSTYLE,next);
 }
 public static void ClearExclusion(IntPtr h){SetWindowDisplayAffinity(h,0);}
 public static bool ExcludeOverlay(IntPtr h){
  // Older Windows builds interpret 0x11 as a black rectangle.
  if(Environment.OSVersion.Version < new Version(10,0,19041))return false;
  return SetWindowDisplayAffinity(h,WDA_EXCLUDEFROMCAPTURE);
 }
 [StructLayout(LayoutKind.Sequential)] struct BlurBehind {
  public int Flags,Enabled;
  public IntPtr Region;
  public int Transition;
 }
 [DllImport("dwmapi.dll")] static extern int DwmEnableBlurBehindWindow(IntPtr hwnd,ref BlurBehind data);
 [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int l,int t,int r,int b);
 public static bool EnableAlpha(IntPtr hwnd){
  // Let DWM blend the alpha pixels of a non-layered WPF surface. An offscreen
  // blur region preserves the original desktop under partially covered pixels.
  IntPtr r=CreateRectRgn(-2,-2,-1,-1);
  if(r==IntPtr.Zero)return false;
  try{
   var data=new BlurBehind{Flags=3,Enabled=1,Region=r};
   return DwmEnableBlurBehindWindow(hwnd,ref data)==0;
  }finally{DeleteObject(r);}
 }
 [DllImport("gdi32.dll")] static extern int CombineRgn(IntPtr dest,IntPtr first,IntPtr second,int mode);
 public static void Shape(IntPtr h,int width,int height,double scale,bool card,bool alpha,int orbX,bool showQuota,bool custom){
  int orb=(int)Math.Round(42*scale);
  int margin=(int)Math.Round((card?7:3)*scale),diameter=(int)Math.Round(30*scale);
  // Keep input clipping outside the antialiased edge, never across it.
  if(alpha){margin=Math.Max(0,margin-2);diameter+=4;}
  // GDI round-rect excludes its final row and column, unlike the ellipse.
  IntPtr r=card ? CreateRoundRectRgn(margin,margin,width-margin+1,height-margin+1,diameter,diameter)
                : custom ? CreateRectRgn(orbX+margin,margin,orbX+orb-margin,orb-margin)
                : CreateEllipticRgn(orbX+margin,margin,orbX+orb-margin,orb-margin);
  if(!card && showQuota && r!=IntPtr.Zero){
   int pad=alpha?2:0,side=Math.Max(0,(int)Math.Round(scale)-pad);
   int d=(int)Math.Round(16*scale)+2*pad;
   IntPtr bar=CreateRoundRectRgn(side,(int)Math.Round(43*scale)-pad,width-side+1,
    (int)Math.Round(67*scale)+pad+1,d,d);
   if(bar!=IntPtr.Zero){CombineRgn(r,r,bar,2);DeleteObject(bar);}
  }
  // A successful SetWindowRgn transfers region ownership to Windows.
  if(r!=IntPtr.Zero && SetWindowRgn(h,r,true)==0)DeleteObject(r);
 }

 [StructLayout(LayoutKind.Sequential)] struct RawDevice {
  public ushort Page,Usage;
  public uint Flags;
  public IntPtr Window;
 }
 [DllImport("user32.dll",SetLastError=true)] static extern bool RegisterRawInputDevices(ref RawDevice d,uint count,uint size);
 public static bool WatchMouse(IntPtr window){
  // Generic desktop mouse, background notifications only. Do not suppress legacy input.
  var d=new RawDevice{Page=1,Usage=2,Flags=window==IntPtr.Zero?1u:0x100u,Window=window};
  return RegisterRawInputDevices(ref d,1,(uint)Marshal.SizeOf(typeof(RawDevice)));
 }

 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] public static extern bool MoveFileEx(string src,string dst,int flags);
 [DllImport("shell32.dll")] public static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id,uint flags,IntPtr token,out IntPtr result);
 [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h,IntPtr z,int x,int y,int w,int height,uint flags);
 [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint key);
 [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h,int id);
 [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int key);
 [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h,out Rect r);
 [StructLayout(LayoutKind.Sequential)] public struct Rect {public int L,T,R,B;}
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct Info {
  public IntPtr icon; public int index; public uint attr;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] public string file;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=80)] public string type;
 }
 [DllImport("shell32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SHGetFileInfo(string path,uint attr,out Info info,uint size,uint flags);
 [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr h);
 public static BitmapSource IconFor(Entry e){
  Info i; bool generic=e.Folder || e.Target.StartsWith(@"\\");
  if(SHGetFileInfo(generic?(e.Folder?"Folder":"file"+Path.GetExtension(e.Target)):e.Target,e.Folder?16u:128u,out i,(uint)Marshal.SizeOf(typeof(Info)),0x100u|(generic?0x10u:0u))==IntPtr.Zero || i.icon==IntPtr.Zero)return null;
  try{var b=Imaging.CreateBitmapSourceFromHIcon(i.icon,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions()); b.Freeze();return b;}finally{DestroyIcon(i.icon);}
 }
}
public static class Pictures {
 // Store a small normalized PNG in the existing portable settings file.
 public static string Import(string path){
  using(var input=File.OpenRead(path)){
   if(input.Length>32*1024*1024)throw new InvalidDataException("请选择 32 MB 以内的图片。");
   var decoder=BitmapDecoder.Create(input,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.None);
   BitmapFrame frame=decoder.Frames.OrderByDescending(f=>(long)f.PixelWidth*f.PixelHeight).First();
   if((long)frame.PixelWidth*frame.PixelHeight>64000000)throw new InvalidDataException("图片尺寸过大，请先缩小图片。");
   double factor=Math.Min(1,128.0/Math.Max(frame.PixelWidth,frame.PixelHeight));
   var resized=new TransformedBitmap(frame,new ScaleTransform(factor,factor));
   var encoded=new PngBitmapEncoder();
   encoded.Frames.Add(BitmapFrame.Create(new FormatConvertedBitmap(resized,PixelFormats.Bgra32,null,0)));
   using(var output=new MemoryStream()){encoded.Save(output);return Convert.ToBase64String(output.ToArray());}
  }
 }
 public static BitmapSource Read(string data){
  if(String.IsNullOrWhiteSpace(data)||data.Length>300000)return null;
  try{
   using(var stream=new MemoryStream(Convert.FromBase64String(data))){
    var png=new PngBitmapDecoder(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
    var b=png.Frames[0]; b.Freeze();return b;
   }
  }catch{return null;}
 }
}
// Keep the per-user startup setting separate from portable launcher data.
static class LoginShortcut {
 const string Description="随手开 · 登录时启动 (SuiShouKai)";
 public enum State { Off, On, Moved, Conflict }
 static readonly string ProgramPath=Assembly.GetExecutingAssembly().Location;
 static string LinkPath(string folder){
  if(String.IsNullOrWhiteSpace(folder)||!Path.IsPathRooted(folder))
   throw new IOException("无法找到当前用户的启动文件夹。");
  return Path.Combine(folder,"随手开.lnk");
 }
 static State Access(string path,bool write){
  object shell=null,link=null;
  try{
   shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
   link=((dynamic)shell).CreateShortcut(path);
   dynamic shortcut=link;
   if(write){
    shortcut.TargetPath=ProgramPath;
    shortcut.WorkingDirectory=Path.GetDirectoryName(ProgramPath);
    shortcut.Arguments="";
    shortcut.Description=Description;
    shortcut.Save();
   }
   if((string)shortcut.Description!=Description||!String.IsNullOrEmpty((string)shortcut.Arguments))return State.Conflict;
   return String.Equals((string)shortcut.TargetPath,ProgramPath,StringComparison.OrdinalIgnoreCase)?State.On:State.Moved;
  }finally{
   if(link!=null)Marshal.ReleaseComObject(link);
   if(shell!=null)Marshal.ReleaseComObject(shell);
  }
 }
 public static State Read(string folder){
  string path=LinkPath(folder);
  if(!File.Exists(path))return State.Off;
  if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return State.Conflict;
  return Access(path,false);
 }
 public static void Change(string folder,State previous){
  if(previous==State.Conflict)throw new IOException("启动文件夹中已有其他同名快捷方式，请先检查「随手开.lnk」。");
  if(Read(folder)!=previous)throw new IOException("启动项已更改，请重新打开菜单。");
  bool enable=previous!=State.On;
  string path=LinkPath(folder);
  if(enable){
   Directory.CreateDirectory(folder);
   Access(path,true);
  }else File.Delete(path);
  if(Read(folder)!=(enable?State.On:State.Off))throw new IOException("未能保存启动设置。");
 }
}
public class PanelWindow:Window {
 readonly Grid root;
 readonly Config cfg;
 readonly Forms.NotifyIcon tray;
 readonly Drawing.Icon appIcon;
 BitmapSource defaultBadge;
 Drawing.Icon trayCustom;
 readonly DispatcherTimer tick=new DispatcherTimer();
 readonly Stopwatch clock=Stopwatch.StartNew();
 IntPtr hwnd;
 bool raw,overTarget,captureExcluded,alpha;
 bool localPress,wasPressed,dragMoved;
 Pt pressPoint;
 void ConfigureSurface(){
  var target=HwndSource.FromHwnd(hwnd).CompositionTarget;
  alpha=Native.EnableAlpha(hwnd);
  target.BackgroundColor=alpha?Colors.Transparent:Colors.White;
 }
 void PrepareOverlay(){
  if(hwnd==IntPtr.Zero||exiting)return;
  Native.ToolWindow(hwnd);
  captureExcluded=Native.ExcludeOverlay(hwnd);
 }
 static void MarkDialog(Window dialog){
  dialog.SourceInitialized+=(s,e)=>Native.ToolWindow(new WindowInteropHelper(dialog).Handle);
 }

 Box workingArea;
 bool expanded,locked,busy,hidden,hot,ready,exiting;
 readonly CodexWindow codex=new CodexWindow();
 readonly DispatcherTimer trayClick=new DispatcherTimer();
 const int CodexKeyId=2;
 bool codexHot;
 void SyncCodexKey(){
  if(cfg.CodexHotKey&&!codexHot)codexHot=Native.RegisterHotKey(hwnd,CodexKeyId,0x4001,0x51);
  if(!cfg.CodexHotKey&&codexHot){
   Native.UnregisterHotKey(hwnd,CodexKeyId);
   codexHot=false;
  }
  tray.Text=(hot?"随手开 · Ctrl + Alt + Q":"随手开 · 点击打开")+
   (codexHot?"  |  Codex · Alt + Q":cfg.CodexHotKey?"  |  Alt + Q 未注册":"");
 }
 void ToggleCodexKey(){
  cfg.CodexHotKey=!cfg.CodexHotKey;
  SyncCodexKey();
  Save();
  if(cfg.CodexHotKey&&!codexHot)KeyWarning();
 }
 void KeyWarning(){
  tray.ShowBalloonTip(3000,"随手开","Alt + Q 注册失败。请退出独立的 CodexAltQ 或其他占用程序，再右键选择「重试注册 Alt + Q」。",Forms.ToolTipIcon.Warning);
 }
 void ShowCodex(bool minimize){
  if(exiting)return;
  trayClick.Stop();
  if(menu!=null)menu.IsOpen=false;
  try{codex.Toggle(minimize);}
  catch(Exception ex){tray.ShowBalloonTip(3000,"无法打开 Codex",ex.GetBaseException().Message,Forms.ToolTipIcon.Warning);}
 }
 ContextMenu menu;
 Pt last,anchor,location,restOrigin;
 Brush restingBorder;
 readonly Brush readyBorder=Ink("#50E6AB");
 bool customBadge;
 void UpdateReadyRing(){
  Btn("Orb").BorderBrush=cfg.ShowReadyRing&&locked&&!expanded?readyBorder:restingBorder;
 }
 void LockForClick(bool state){
  if(locked==state)return;
  locked=state;
  UpdateReadyRing();
 }
 void ResetRest(Pt point,long now){
  restOrigin=last=anchor=point; lastMove=now;away=-1;
  overTarget=false;LockForClick(false);
 }
 long lastMove,away=-1;
 double scale=1;
 int w,h,orbX;
 readonly DispatcherTimer quotaTimer=new DispatcherTimer();
 Quota quota;
 bool readingQuota,quotaFailed;
 long nextRead;
 static long UnixNow(){return DateTimeOffset.UtcNow.ToUnixTimeSeconds();}
 double MeasureQuotaWidth(){
  var bar=Find<Border>("QuotaBar");
  // Measure the natural text and the XAML margins without the old window constraint.
  bar.Measure(new Size(workingArea.Width/scale,Double.PositiveInfinity));
  return Math.Max(42,bar.DesiredSize.Width);
 }
 void SetQuotaText(string label){
  var text=Find<TextBlock>("QuotaText");
  if(text.Text==label)return;
  text.Text=label;
  if(!ready||expanded||!cfg.ShowQuota)return;
  double width=MeasureQuotaWidth();
  int pixels=(int)Math.Ceiling(width*scale);
  if(w==pixels)return;
  // Keep the icon anchored even during a click or while the caption grows leftwards.
  int iconLeft=location.X+orbX;
  bool right=orbX>0||iconLeft+pixels>workingArea.Right;
  w=pixels;Width=width;
  AlignOrb(right);
  UpdateLayout();
  MoveTo(Fit(new Pt(iconLeft-orbX,location.Y),workingArea,w,h));
  ApplyShape();
 }
 void UpdateQuota(){
  if(exiting||hidden||expanded||!cfg.ShowQuota)return;
  long now=UnixNow();
  string value=quota==null?null:quota.Display(now);
  string label=value??(quotaFailed?"Codex 剩余  暂不可用":"Codex 剩余  读取中…");
  SetQuotaText(label);
  if(readingQuota||now<nextRead)return;
  readingQuota=true;
  ThreadPool.QueueUserWorkItem(_=>{
   Quota result=null;
   try{result=Quota.Read();}catch(Exception){/* Codex may be offline, missing or signed out. */}
   Dispatcher.BeginInvoke(new Action(()=>{
    if(exiting)return;
    readingQuota=false;
    quota=result;
    long received=UnixNow();
    quotaFailed=quota==null||quota.Display(received)==null;
    nextRead=received+120;
    if(quota!=null){
     foreach(var window in new[]{quota.primary,quota.secondary}){
      if(window==null||!window.resetsAt.HasValue)continue;
      long reset=window.resetsAt.Value;
      if(reset>received)nextRead=Math.Min(nextRead,reset);
      // The service can briefly return the previous window at the reset boundary.
      else if(reset>received-60)nextRead=Math.Min(nextRead,received+10);
     }
    }
    UpdateQuota();
   }));
  });
 }
 void RefreshQuota(){
  if(readingQuota)return;
  nextRead=0;quotaFailed=false;UpdateQuota();
 }
 void ToggleQuota(){
  cfg.ShowQuota=!cfg.ShowQuota;Save();
  if(!expanded)Layout(true);
 }
 Box TargetBounds(){
  if(expanded)return new Box(location.X,location.Y,w,h);
  int size=(int)Math.Round(42*scale);
  return new Box(location.X+orbX,location.Y,size,size);
 }
 void ApplyShape(){Native.Shape(hwnd,w,h,scale,expanded,alpha,orbX,cfg.ShowQuota,customBadge);}
 bool AlignOrb(bool right){
  int x=right?w-(int)Math.Round(42*scale):0;
  if(orbX==x)return false;
  orbX=x;
  Btn("Orb").HorizontalAlignment=right?HorizontalAlignment.Right:HorizontalAlignment.Left;
  return true;
 }
 Pt Placement(Pt p,Box area,bool layout){
  int offset=(int)(27*scale);
  // Mirror the icon only when the caption would extend off the right edge.
  bool right=!expanded&&cfg.ShowQuota&&p.X+offset+w>area.Right;
  if(AlignOrb(right)&&!layout)ApplyShape();
  return Beside(p,area,w,h,offset);
 }
 T Find<T>(string name) where T:FrameworkElement{return (T)root.FindName(name);}
 Button Btn(string n){return Find<Button>(n);}
 static SolidColorBrush Ink(string hex){return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));}
 
 public PanelWindow(Config c){
  cfg=c; ShowActivated=false; Title="随手开"; WindowStyle=WindowStyle.None;
  // WPF per-pixel layered HWNDs reject capture exclusion on Windows 10.
  // Keep capture exclusion and ask DWM to composite WPF alpha on this HWND.
  AllowsTransparency=false;Background=Brushes.Transparent;
  ResizeMode=ResizeMode.NoResize; ShowInTaskbar=false; Topmost=true; Width=42; Height=42;
  FontFamily=new FontFamily("Microsoft YaHei UI");FontSize=13;UseLayoutRounding=true;
  using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("panel"))root=(Grid)XamlReader.Load(stream);
  Content=root;
  appIcon=Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
  var badge=Imaging.CreateBitmapSourceFromHIcon(appIcon.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
  defaultBadge=badge;
  tray=new Forms.NotifyIcon{Icon=appIcon,Text="随手开",Visible=true};
  ApplyBadge();
  trayClick.Interval=TimeSpan.FromMilliseconds(Forms.SystemInformation.DoubleClickTime);
  trayClick.Tick+=(s,e)=>{trayClick.Stop();Summon();};
  tray.MouseClick+=(s,e)=>{
   trayClick.Stop();
   if(e.Button==Forms.MouseButtons.Left)trayClick.Start();
   else if(e.Button==Forms.MouseButtons.Right)Options(true);
  };
  tray.MouseDoubleClick+=(s,e)=>{if(e.Button==Forms.MouseButtons.Left)ShowCodex(false);};
  Btn("Orb").Click+=(s,e)=>Expand(true);
  Btn("Add").Click+=(s,e)=>Edit(null);
  Btn("Pin").Click+=(s,e)=>SetPin(!cfg.Pinned);
  Btn("More").Click+=(s,e)=>Options(false);
  Btn("Fold").Click+=(s,e)=>Fold();
  Find<StackPanel>("Heading").MouseLeftButtonDown+=(s,e)=>{
   if(e.LeftButton!=MouseButtonState.Pressed)return;
   busy=true; Pt start=Forms.Cursor.Position;
   try{DragMove();}finally{busy=false;}
   Native.Rect r; Native.GetWindowRect(hwnd,out r); location=new Pt(r.L,r.T);
   if(Distance(start,Forms.Cursor.Position)>4)SetPin(true);
  };
  PreviewMouseDown+=(s,e)=>{if(e.ChangedButton==MouseButton.Left||e.ChangedButton==MouseButton.Right)localPress=true;};
  PreviewMouseUp+=(s,e)=>{if(e.LeftButton==MouseButtonState.Released&&e.RightButton==MouseButtonState.Released)localPress=false;};
  MouseRightButtonUp+=(s,e)=>{if(!e.Handled) Options(false);};
  PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape&&!busy&&menu==null){Fold();e.Handled=true;}};
  AllowDrop=true;
  DragOver+=(s,e)=>{e.Effects=e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None; e.Handled=true;};
  Drop+=(s,e)=>{var paths=e.Data.GetData(DataFormats.FileDrop) as string[]; if(paths!=null)AddMany(paths);e.Handled=true;};
  SourceInitialized+=(s,e)=>{
   hwnd=new WindowInteropHelper(this).Handle;
   ConfigureSurface();
   PrepareOverlay();
   var source=HwndSource.FromHwnd(hwnd);scale=source.CompositionTarget.TransformToDevice.M11;
   source.AddHook(Messages);
   hot=Native.RegisterHotKey(hwnd,1,0x4003,0x51);
   SyncCodexKey();
   last=anchor=Forms.Cursor.Position;
   quotaTimer.Interval=TimeSpan.FromSeconds(1);quotaTimer.Tick+=(sender,args)=>UpdateQuota();
   BuildRows(); ready=true;
   if(cfg.Pinned){location=new Pt(cfg.X,cfg.Y);Expand(false);}else if(cfg.Always||!File.Exists(Config.FileName))Expand(true);else Collapse();
   raw=Native.WatchMouse(hwnd);
   tick.Interval=TimeSpan.FromMilliseconds(raw?16:8);tick.Tick+=OnTick;tick.Start();
  };
  ContentRendered+=(s,e)=>PrepareOverlay();
  // DWM can discard the capture flag when rebuilding a hidden surface
  // even when GetWindowDisplayAffinity still reports 0x11. Re-arm on show.
  IsVisibleChanged+=(s,e)=>{
   if(!ready||exiting)return;
   if(IsVisible)PrepareOverlay();else Native.ClearExclusion(hwnd);
  };
  Closed+=(s,e)=>{
   exiting=true;quotaTimer.Stop();tick.Stop();trayClick.Stop();codex.Cancel();
   if(raw)Native.WatchMouse(IntPtr.Zero);
   if(hot)Native.UnregisterHotKey(hwnd,1);
   if(codexHot)Native.UnregisterHotKey(hwnd,CodexKeyId);
   tray.Visible=false;tray.Dispose();if(trayCustom!=null)trayCustom.Dispose();appIcon.Dispose();
  };
 }
 IntPtr Messages(IntPtr handle,int msg,IntPtr wp,IntPtr lp,ref bool handled){
  if(msg==0x18 && wp!=IntPtr.Zero && ready){
   Dispatcher.BeginInvoke(DispatcherPriority.Loaded,(Action)(()=>{
    if(!exiting && IsVisible)PrepareOverlay();
   }));
  }
  // WM_INPUT wakes us on motion. Always leave it unhandled for DefWindowProc.
  if(msg==0xFF && ready)OnTick(this,EventArgs.Empty);
  if(msg==0x312 && wp.ToInt32()==1){handled=true;Dispatcher.BeginInvoke((Action)Summon);}
  if(msg==0x312 && wp.ToInt32()==CodexKeyId && codexHot){
   handled=true;
   Dispatcher.BeginInvoke((Action)(()=>{if(codexHot)ShowCodex(true);}));
  }
  if(msg==0x7E || msg==0x1A || msg==0x31E)Dispatcher.BeginInvoke((Action)(()=>{if(ready&&!exiting){ConfigureSurface();PrepareOverlay();Layout(false);}}));
  return IntPtr.Zero;
 }


 static double Distance(Pt a,Pt b){double dx=a.X-(double)b.X,dy=a.Y-(double)b.Y;return Math.Sqrt(dx*dx+dy*dy);}
 static int Clamp(int n,int lo,int hi){return Math.Max(lo,Math.Min(n,hi));}
 public static Pt Fit(Pt pos,Box area,int width,int height){
  return new Pt(Clamp(pos.X,area.Left,area.Right-width),Clamp(pos.Y,area.Top,area.Bottom-height));
 }
 public static Pt Beside(Pt pt,Box area,int width,int height,int offset){
  int x=pt.X+offset,y=pt.Y+offset/2;
  if(x+width>area.Right)x=pt.X-offset-width;
  if(y+height>area.Bottom)y=pt.Y-offset/2-height;
  return Fit(new Pt(x,y),area,width,height);
 }
 void MoveTo(Pt dest){
  location=dest; Native.SetWindowPos(hwnd,new IntPtr(-1),dest.X,dest.Y,w,h,0x0010);
 }
 void Layout(bool atMouse){
  if(!ready)return;
  Pt p=Forms.Cursor.Position;
  var area=workingArea=Forms.Screen.FromPoint(atMouse?p:location).WorkingArea;
  double available=Math.Max(90,Math.Min(360,area.Height/scale-142));
  Find<ScrollViewer>("Scroll").MaxHeight=available-(cfg.Recent==null?0:43);
  double rows=cfg.Items.Count==0?57:43*cfg.Items.Count;
  bool show=!expanded&&cfg.ShowQuota;
  Find<Border>("QuotaBar").Visibility=show?Visibility.Visible:Visibility.Collapsed;
  Size desired=expanded?new Size(304,125+Math.Min(rows,available)):show?new Size(MeasureQuotaWidth(),69):new Size(42,42); Width=desired.Width;Height=desired.Height;
  w=(int)Math.Ceiling(desired.Width*scale);h=(int)Math.Ceiling(desired.Height*scale);
  Background=alpha?Brushes.Transparent:(expanded?Brushes.White:Ink("#143E48"));
  Pt dest=atMouse||!expanded?Placement(p,area,true):Fit(location,area,w,h);
  UpdateLayout();
  MoveTo(dest);
  ApplyShape();
  if(show){UpdateQuota();quotaTimer.Start();}else quotaTimer.Stop();
  ResetRest(p,clock.ElapsedMilliseconds);
 }
 void Expand(bool atMouse){
  expanded=true; Find<Border>("Card").Visibility=Visibility.Visible;Btn("Orb").Visibility=Visibility.Collapsed;
  PinStyle();Layout(atMouse);
 }
 void Collapse(){
  expanded=false; Find<Border>("Card").Visibility=Visibility.Collapsed;Btn("Orb").Visibility=Visibility.Visible;Layout(true);
 }
 void Fold(){
  if(!expanded)return;
  if(cfg.Pinned||cfg.Always){cfg.Pinned=cfg.Always=false;Save();}
  Collapse();
 }
 public void Summon(){
  if(busy||exiting)return;
  trayClick.Stop();codex.Cancel();
  if(menu!=null)menu.IsOpen=false;
  if(hidden){hidden=false;Show();}
  Expand(!cfg.Pinned); Activate();
 }
 void HideWindow(){hidden=true;Hide();}
 void SetPin(bool pin){
  cfg.Pinned=pin;
  if(pin){if(!expanded)Expand(true);Layout(false);cfg.X=location.X;cfg.Y=location.Y;}
  else Layout(true);
  PinStyle();Save();
 }
 void PinStyle(){
  Button b=Btn("Pin"); b.Content=cfg.Pinned?"\uE77A":"\uE718";
  b.Background=cfg.Pinned?Ink("#D8F4EC"):Brushes.Transparent;
  b.ToolTip=cfg.Pinned?"取消固定，恢复跟随":"固定在这里";
  Find<StackPanel>("Heading").Cursor=Cursors.SizeAll;
  Find<TextBlock>("Hint").Text=cfg.Pinned?"已固定":cfg.Always?"列表跟随":"也可拖入";
 }
 void OnTick(object sender,EventArgs e){
  if(hidden||busy||exiting||menu!=null||cfg.Pinned)return;
  Pt pt=Forms.Cursor.Position;
  bool left=Native.GetAsyncKeyState(1)<0,right=Native.GetAsyncKeyState(2)<0;
  PointerStep(pt,left,right,clock.ElapsedMilliseconds);
 }
 void PointerStep(Pt p,bool left,bool right,long now){
  bool pressed=left||right;
  if(!pressed)localPress=false;
  if(pressed && !wasPressed){
   pressPoint=p;dragMoved=false;
   // Raw input may arrive before PreviewMouseDown.
   if(locked && TargetBounds().Contains(p))localPress=true;
   if(!localPress){LockForClick(false);lastMove=now;}
  }
  wasPressed=pressed;
  if(localPress)return;
  if(pressed && !dragMoved && Distance(p,pressPoint)>6*scale)dragMoved=true;
  // A deliberate pause during an existing left drag still permits a file drop.
  bool dropApproach=left&&!right&&dragMoved&&(locked||(p==last && now-lastMove>=Math.Max(450,cfg.Delay)));
  if(pressed&&!dropApproach){
   if(expanded&&!cfg.Always){Track(p,now);return;}
   if(p!=last||locked){ResetRest(p,now);Follow(p);}
   return;
  }
  Track(p,now);
 }
 void Track(Pt p,long now){
  bool changed=p!=last;
  Box bounds=TargetBounds();
  bounds.Inflate((int)(7*scale),(int)(7*scale));
  if(expanded&&!cfg.Always){
   last=p;
   if(bounds.Contains(p)){anchor=p;away=-1;return;}
   if(Distance(p,anchor)<74*scale){away=-1;return;}
   if(away<0)away=now;
   if(now-away>360)Collapse();
   return;
  }
  // Count time inside a small radius around a fixed point. Do not accumulate
  // successive tiny movements into an indefinite lock while actually travelling.
  if(!locked && now-lastMove>=cfg.Delay){
   anchor=last;overTarget=false;LockForClick(true);
  }
  if(!changed)return;
  last=p;
  if(locked){
   if(bounds.Contains(p)){overTarget=true;return;}
   if(!overTarget){
    // Permit a curved or L-shaped approach, including at screen edges.
    int slack=(int)Math.Ceiling(6*scale);
    int left=Math.Min(anchor.X,bounds.Left)-slack;
    int right=Math.Max(anchor.X,bounds.Right)+slack;
    int top=Math.Min(anchor.Y,bounds.Top)-slack;
    int bottom=Math.Max(anchor.Y,bounds.Bottom)+slack;
    if(p.X>=left && p.X<=right && p.Y>=top && p.Y<=bottom){
     double gap=Distance(p,new Pt(Clamp(p.X,bounds.Left,bounds.Right),Clamp(p.Y,bounds.Top,bounds.Bottom)));
     double startGap=Distance(anchor,new Pt(Clamp(anchor.X,bounds.Left,bounds.Right),Clamp(anchor.Y,bounds.Top,bounds.Bottom)));
     if(gap<=startGap+slack && Distance(p,anchor)<=Math.Max(42*scale,startGap+14*scale))return;
    }
   }
   ResetRest(p,now);
  }else if(Distance(p,restOrigin)>4*scale){
   restOrigin=p;lastMove=now;
  }
  Follow(p);
 }
 void Follow(Pt p){
  if(!workingArea.Contains(p))workingArea=Forms.Screen.FromPoint(p).WorkingArea;
  Pt dest=Placement(p,workingArea,false);
  if(dest!=location){
   // Only translate the existing surface, preserving size, activation and z order.
   if(Native.SetWindowPos(hwnd,IntPtr.Zero,dest.X,dest.Y,0,0,0x0215))location=dest;
  }
 }
 void Save(){
  try{cfg.Save();}catch(Exception e){Warn("本次改动仅在当前运行期间有效。请将程序放在可写的文件夹。\n"+e.Message);}
 }
 void Warn(string text){
  bool prev=busy;busy=true;
  try{MessageBox.Show(this,text,"随手开",MessageBoxButton.OK,MessageBoxImage.Information);}finally{busy=prev;}
 }
 void ApplyBadge(){
  var image=Pictures.Read(cfg.Picture);
  var badge=Find<Image>("Badge");
  var logo=Find<Image>("Logo");
  Icon=badge.Source=logo.Source=image??defaultBadge;
  Btn("Orb").Background=image==null?Ink("#143E48"):Brushes.Transparent;
  restingBorder=image==null?Ink("#9BFFFFFF"):Brushes.Transparent;
  customBadge=image!=null;
  UpdateReadyRing();
  if(ready&&!expanded)ApplyShape();
  var previous=trayCustom;trayCustom=null;
  if(image!=null){
   try{
    using(var ms=new MemoryStream(Convert.FromBase64String(cfg.Picture)))
    using(var bmp=new Drawing.Bitmap(ms))
    using(var small=new Drawing.Bitmap(32,32)){
     double fit=32.0/Math.Max(bmp.Width,bmp.Height);
     int width=Math.Max(1,(int)Math.Round(bmp.Width*fit)),height=Math.Max(1,(int)Math.Round(bmp.Height*fit));
     using(var g=Drawing.Graphics.FromImage(small)){
      g.InterpolationMode=Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
      g.DrawImage(bmp,(32-width)/2,(32-height)/2,width,height);
     }
     IntPtr handle=small.GetHicon();
     try{trayCustom=(Drawing.Icon)Drawing.Icon.FromHandle(handle).Clone();}
     finally{Native.DestroyIcon(handle);}
    }
   }catch{trayCustom=null;}
  }
  tray.Icon=trayCustom??appIcon;
  if(previous!=null)previous.Dispose();
 }
 void ChangePicture(Entry item,string data){
  if(item==null){cfg.Picture=data; ApplyBadge();}
  else{item.Picture=data; BuildRows();}
  Save();
 }
 void PickPicture(Entry item){
  if(busy)return;
  if(hidden)Summon();
  busy=true;
  try{
   var file=new OpenFileDialog{Title="选择图标（等比缩放，保留完整图片）",Filter="图片和图标|*.png;*.jpg;*.jpeg;*.ico;*.bmp;*.gif|所有文件|*.*"};
   if(file.ShowDialog(this)==true)ChangePicture(item,Pictures.Import(file.FileName));
  }catch(Exception ex){Warn("无法读取图片，请试试 PNG、JPG 或 ICO 文件。\n"+ex.Message);}
  finally{busy=false;away=-1;if(!cfg.Pinned)Layout(true);}
 }
 void BuildRows(){
  var rows=Find<StackPanel>("Rows"); rows.Children.Clear();
  var recent=Find<StackPanel>("Recent");recent.Children.Clear();
  if(cfg.Items.Count==0)rows.Children.Add(new TextBlock{Text="拖入文件夹或程序，添加第一个入口",Foreground=Ink("#53717C"),Margin=new Thickness(10,18,10,18),HorizontalAlignment=HorizontalAlignment.Center});
  var icons=new List<Action>();
  foreach(var item in cfg.Items){
   Entry ent=item;
   var row=new Grid{Height=43};
   var title=new DockPanel();
   var icon=new Image{Width=24,Height=24,Stretch=Stretch.Uniform,Margin=new Thickness(0,0,11,0)};
   RenderOptions.SetBitmapScalingMode(icon,BitmapScalingMode.HighQuality);
   title.Children.Add(icon);
   if(ent==cfg.Recent){
    var label=new Border{Background=Ink("#E2F5EF"),CornerRadius=new CornerRadius(5),Margin=new Thickness(6,0,0,0),
     VerticalAlignment=VerticalAlignment.Center,Padding=new Thickness(6,3,6,3),
     Child=new TextBlock{Text="最近打开",FontSize=11,Foreground=Ink("#117264")}};
    DockPanel.SetDock(label,Dock.Right);title.Children.Add(label);
   }
   title.Children.Add(new TextBlock{Text=ent.Name,TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center,FontSize=14});
   var open=new Button{Content=title,HorizontalContentAlignment=HorizontalAlignment.Stretch,Padding=new Thickness(10,0,6,0),Margin=new Thickness(0,1,33,1),ToolTip=ent.Target};
   AutomationProperties.SetName(open,ent.Name);
   open.Click+=(s,e)=>Run(ent);
   open.MouseRightButtonUp+=(s,e)=>{e.Handled=true;ItemMenu(ent);};
   row.Children.Add(open);
   var more=new Button{FontFamily=new FontFamily("Segoe MDL2 Assets"),Content="\uE712",FontSize=14,Width=31,Height=30,HorizontalAlignment=HorizontalAlignment.Right,Foreground=Ink("#667F8C"),ToolTip="编辑、排序或移除"};
   AutomationProperties.SetName(more,"管理"+ent.Name);
   more.Click+=(s,e)=>ItemMenu(ent);row.Children.Add(more);
   (ent==cfg.Recent?recent:rows).Children.Add(row);
   icon.Source=Pictures.Read(ent.Picture);
   if(icon.Source==null)icons.Add(delegate{
    try{var result=Native.IconFor(ent);if(result!=null) Dispatcher.BeginInvoke((Action)(()=>icon.Source=result));}catch{}
   });
  }
  var worker=new Thread(()=>{foreach(Action act in icons)act();}){IsBackground=true};worker.SetApartmentState(ApartmentState.STA);worker.Start();
 }
 void Run(Entry ent){
  if(busy)return;
  busy=true;
  try{
   bool changed;
   try{changed=cfg.Launch(ent);}
   catch(Exception ex){Warn("无法打开「"+ent.Name+"」。\n"+ex.Message);return;}
   if(changed){BuildRows();Save();}
   if(!cfg.Always&&!cfg.Pinned)Collapse();
   else if(changed)Layout(false);
  }
  finally{busy=false;}
 }
 void Refresh(){
  BuildRows();Expand(false);Save();
 }
 void AddMany(string[] paths){
  var errors=new List<string>();int count=0;
  foreach(var path in paths){
   try{
    var entry=Entry.From("",path);
    if(cfg.Items.Any(i=>String.Equals(i.Target,entry.Target,StringComparison.OrdinalIgnoreCase)))continue;
    cfg.Items.Add(entry);count++;
   }catch{errors.Add(path);}
  }
  if(count>0){Refresh(); Find<ScrollViewer>("Scroll").ScrollToBottom();}
  if(errors.Count>0)Warn("无法添加以下路径：\n"+String.Join("\n",errors.Take(5)));
  else if(count==0)Warn("这些路径已经在列表里了。");
 }


 static MenuItem Option(string text,Action handler,bool enabled=true){
  var i=new MenuItem{Header=text,IsEnabled=enabled,Padding=new Thickness(8,6,14,6)};
  i.Click+=(s,e)=>handler();return i;
 }
 void Popup(params Control[] entries){
  if(busy)return;
  if(menu!=null)menu.IsOpen=false;
  var m=new ContextMenu{FontFamily=FontFamily,FontSize=13,Placement=System.Windows.Controls.Primitives.PlacementMode.MousePoint};
  foreach(Control c in entries)m.Items.Add(c);
  menu=m; m.Closed+=(s,e)=>{if(menu==m)menu=null;away=-1;};
  m.IsOpen=true;
 }
 void ItemMenu(Entry ent){
  var regular=cfg.Regular();int n=regular.IndexOf(ent);
  Popup(Option("编辑名称和路径",()=>Edit(ent)),
   Option("复制路径",()=>{try{Clipboard.SetText(ent.Target);}catch{Warn("剪贴板正忙，请重试。");}}),
   new Separator(),Option("上移",()=>MoveItem(ent,n-1),n>0),
   Option("下移",()=>MoveItem(ent,n+1),n>=0&&n<regular.Count-1),
   new Separator(),Option("从列表移除",()=>{cfg.Remove(ent);Refresh();}),
   new Separator(),Option("更换入口图标…",()=>PickPicture(ent)),Option("恢复入口图标",()=>ChangePicture(ent,null),ent.Picture!=null));
 }
 void MoveItem(Entry ent,int to){
  var regular=cfg.Regular();
  if(ent==cfg.Recent||to<0||to>=regular.Count||!regular.Contains(ent))return;
  int from=regular.IndexOf(ent);
  regular.RemoveAt(from);regular.Insert(to,ent);
  for(int i=0,j=0;i<cfg.Items.Count;i++)if(cfg.Items[i]!=cfg.Recent)cfg.Items[i]=regular[j++];
  Refresh();
  var row=(FrameworkElement)Find<StackPanel>("Rows").Children[to];row.UpdateLayout();row.BringIntoView();
 }
 string startupFolder=Environment.GetFolderPath(Environment.SpecialFolder.Startup,Environment.SpecialFolderOption.DoNotVerify);
 MenuItem StartupOption(){
  try{
   var state=LoginShortcut.Read(startupFolder);
   string title=state==LoginShortcut.State.Moved?"开机启动（改用当前位置）":"开机启动";
   var item=Option(title,()=>{
    try{LoginShortcut.Change(startupFolder,state);}
    catch(Exception ex){Warn("无法更改开机启动设置。\n"+ex.GetBaseException().Message);}
   });
   item.IsCheckable=true;
   item.IsChecked=state==LoginShortcut.State.On;
   item.ToolTip="登录当前 Windows 账户时自动运行随手开";
   return item;
  }catch(Exception ex){
   string detail=ex.GetBaseException().Message;
   return Option("开机启动（读取失败）",()=>Warn(detail));
  }
 }
 void Options(bool fromTray){
  var list=new List<Control>();
  if(fromTray)list.Add(Option("显示列表"+(hot?"    Ctrl + Alt + Q":""),Summon));
  list.Add(Option("添加路径…",()=>{if(hidden||!expanded)Summon();Edit(null);}));
  list.Add(new Separator());
  list.Add(Option((!cfg.Pinned&&!cfg.Always?"✓  ":"　 ")+"悬浮球跟随",()=>{cfg.Pinned=cfg.Always=false;Save();hidden=false;Show();Collapse();}));
  list.Add(Option((!cfg.Pinned&&cfg.Always?"✓  ":"　 ")+"列表跟随",()=>{cfg.Pinned=false;cfg.Always=true;Save();Summon();}));
  list.Add(Option((cfg.Pinned?"✓  ":"　 ")+"固定列表",()=>{if(hidden||!expanded)Summon();SetPin(true);}));
  list.Add(new Separator());
  list.Add(Option("静止时间与提示圈    "+cfg.Delay+" 毫秒…",EditDelay));
  list.Add(Option("更换悬浮球图标…",()=>PickPicture(null)));
  if(cfg.Picture!=null)list.Add(Option("恢复默认图标",()=>ChangePicture(null,null)));
  list.Add(new Separator());
  list.Add(Option("显示 Codex 主窗口",()=>Dispatcher.BeginInvoke((Action)(()=>ShowCodex(false)))));
  var altQ=Option("Alt + Q 切换 Codex 主窗口",ToggleCodexKey);
  altQ.IsCheckable=true;altQ.IsChecked=cfg.CodexHotKey;
  altQ.ToolTip="在前台时最小化，在后台时唤起，未运行时启动";
  list.Add(altQ);
  if(cfg.CodexHotKey&&!codexHot)
   list.Add(Option("重试注册 Alt + Q（当前不可用）",()=>{SyncCodexKey();if(!codexHot)KeyWarning();}));
  list.Add(Option((cfg.ShowQuota?"✓  ":"　 ")+"显示 Codex 剩余额度",ToggleQuota));
  if(cfg.ShowQuota&&!expanded&&!hidden)list.Add(Option(readingQuota?"正在读取 Codex 额度…":"刷新 Codex 额度",RefreshQuota,!readingQuota));
  list.Add(new Separator());
  list.Add(StartupOption());
  if(!hidden)list.Add(Option("隐藏到托盘",HideWindow));
  if(!captureExcluded)list.Add(Option("截图排除不可用 · 可先隐藏到托盘",()=>{},false));
  list.Add(Option("使用帮助",()=>{if(hidden)Summon();Warn(
   "鼠标停一下，移向悬浮球，点击展开。\n直接拖入文件夹、程序或快捷方式也可以添加。\n\n最近成功打开的入口会固定在列表首行。\n点名称打开，点右侧的 ⋯ 编辑、排序或移除。\n右键选择「静止时间与提示圈」可调整等待时间或关闭绿色提示圈。\n拖动标题固定列表，点图钉恢复跟随。\n点 − 切换回悬浮球。\n\n"+
   (hot?"按 Ctrl + Alt + Q 在鼠标旁展开列表。":"Ctrl + Alt + Q 当前不可用，可点击托盘图标。")+"\n"+
   (codexHot?"按 Alt + Q 唤起或最小化 Codex。":cfg.CodexHotKey?"Alt + Q 注册失败，请释放快捷键后在菜单中重试。":"Alt + Q 已关闭。")+
   "\n双击托盘图标也能显示 Codex 主窗口。\n右键悬浮球或托盘图标可以退出。\n若截图工具仍拍到悬浮窗，可先隐藏到托盘。");}));
  list.Add(Option("退出随手开",Close)); Popup(list.ToArray());
 }
 static TextBox Field(string text){
  return new TextBox{Text=text,FontSize=14,Foreground=Ink("#203441"),Padding=new Thickness(9,7,9,7),BorderBrush=Ink("#C0D0D5"),VerticalContentAlignment=VerticalAlignment.Center};
 }
 static Button Tool(string title,bool main=false){
  return new Button{Content=title,Height=34,MinWidth=78,Padding=new Thickness(12,4,12,4),HorizontalContentAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,0,8,0),Background=Ink(main?"#0C7167":"#ECF3F5"),Foreground=main?Brushes.White:Ink("#263D49")};
 }
 void EditDelay(){
  if(busy)return;
  busy=true;
  try{
   var dialog=new Window{Title="静止时间与提示圈",ShowInTaskbar=false,Topmost=true,
    WindowStartupLocation=hidden?WindowStartupLocation.CenterScreen:WindowStartupLocation.CenterOwner,
    ResizeMode=ResizeMode.NoResize,Width=414,SizeToContent=SizeToContent.Height,
    FontFamily=FontFamily,FontSize=13,Background=Brushes.White,Foreground=Ink("#193240")};
   if(!hidden)dialog.Owner=this;
   var content=new StackPanel{Margin=new Thickness(22,18,22,20)};
   content.Resources[typeof(Button)]=root.Resources[typeof(Button)];
   MarkDialog(dialog);
   dialog.Content=content;
   var line=new DockPanel();
   var field=Field(cfg.Delay.ToString());field.Width=70;field.MaxLength=4;
   field.HorizontalContentAlignment=HorizontalAlignment.Center;
   AutomationProperties.SetName(field,"静止时间（毫秒）");
   var unit=new TextBlock{Text="毫秒",VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8,0,0,0)};
   DockPanel.SetDock(unit,Dock.Right);line.Children.Add(unit);
   DockPanel.SetDock(field,Dock.Right);line.Children.Add(field);
   line.Children.Add(new TextBlock{Text="鼠标停多久后可移入",FontSize=15,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center});
   content.Children.Add(line);
   var slider=new Slider{Minimum=Config.MinDelay,Maximum=Config.MaxDelay,Value=cfg.Delay,SmallChange=10,LargeChange=100,
    TickFrequency=10,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true,Margin=new Thickness(0,16,0,3)};
   AutomationProperties.SetName(slider,"静止时间");
   content.Children.Add(slider);
   var ends=new DockPanel{LastChildFill=false};
   var max=new TextBlock{Text="2,000 毫秒",Foreground=Ink("#59727D"),FontSize=12};
   DockPanel.SetDock(max,Dock.Right);ends.Children.Add(max);
   ends.Children.Add(new TextBlock{Text="20 毫秒",Foreground=Ink("#59727D"),FontSize=12});
   content.Children.Add(ends);
   var quick=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,14,0,0)};
   foreach(int preset in new[]{40,Config.DefaultDelay,150,300}){
    int ms=preset;
    var option=Tool(ms==Config.DefaultDelay?"80（默认）":ms.ToString());
    option.Click+=(s,e)=>field.Text=ms.ToString();
    quick.Children.Add(option);
   }
   content.Children.Add(quick);
   var ring=new CheckBox{Content="可点击时显示绿色提示圈",IsChecked=cfg.ShowReadyRing,
     VerticalContentAlignment=VerticalAlignment.Center,Margin=new Thickness(0,17,0,0)};
   content.Children.Add(ring);
   var help=new TextBlock{TextWrapping=TextWrapping.Wrap,LineHeight=21,Margin=new Thickness(0,8,0,16)};
   content.Children.Add(help);
   var bottom=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,0,-8,0)};
   var cancel=Tool("取消");var ok=Tool("保存",true);
   cancel.IsCancel=true;ok.IsDefault=true;bottom.Children.Add(cancel);bottom.Children.Add(ok);content.Children.Add(bottom);
   bool syncing=false;
   int selected=cfg.Delay;
   Action validate=()=>{
    int n;
    bool valid=int.TryParse(field.Text,out n)&&n>=Config.MinDelay&&n<=Config.MaxDelay;
    ok.IsEnabled=valid;
    help.Foreground=Ink(valid?"#486470":"#B33E2F");
    help.Text=valid?"静止时间也适用于列表跟随。关闭提示圈后，鼠标停稳再移向悬浮球，照常可以点击。":"请输入 20 到 2000 之间的整数。";
    if(valid){selected=n;syncing=true;slider.Value=n;syncing=false;}
   };
   field.TextChanged+=(s,e)=>validate();
   slider.ValueChanged+=(s,e)=>{if(!syncing)field.Text=((int)Math.Round(slider.Value)).ToString();};
   validate();
   ok.Click+=(s,e)=>{if(ok.IsEnabled)dialog.DialogResult=true;};
   dialog.ContentRendered+=(s,e)=>{field.Focus();field.SelectAll();};
   if(dialog.ShowDialog()==true){cfg.Delay=selected;cfg.ShowReadyRing=ring.IsChecked==true;UpdateReadyRing();Save();}
  }finally{busy=false;away=-1;if(!cfg.Pinned&&!hidden)Layout(true);}
 }
 void Edit(Entry old){
  if(busy)return;
  busy=true;
  try{
   var dialog=new Window{Title=old==null?"添加路径":"编辑入口",Owner=this,ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.CenterOwner,
    ResizeMode=ResizeMode.NoResize,Width=454,SizeToContent=SizeToContent.Height,FontFamily=FontFamily,FontSize=13,Background=Brushes.White,Foreground=Ink("#193240"),Topmost=true};
   var content=new StackPanel{Margin=new Thickness(21,18,21,20)};
   content.Resources[typeof(Button)]=root.Resources[typeof(Button)];
   MarkDialog(dialog);
   dialog.Content=content;
   var path=Field(old==null?"":old.Target);var name=Field(old==null?"":old.Name);
   content.Children.Add(new TextBlock{Text="文件夹、程序或快捷方式的完整路径",Margin=new Thickness(0,0,0,8),FontWeight=FontWeights.SemiBold});
   content.Children.Add(path);
   var tools=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,9,0,19)};
   var folder=Tool("选择文件夹");var file=Tool("选择程序或文件");var paste=Tool("粘贴路径");
   tools.Children.Add(folder);tools.Children.Add(file);tools.Children.Add(paste);content.Children.Add(tools);
   content.Children.Add(new TextBlock{Text="显示名称（留空自动填写）",Margin=new Thickness(0,0,0,8),FontWeight=FontWeights.SemiBold});
   content.Children.Add(name);
   var warning=new TextBlock{TextWrapping=TextWrapping.Wrap,Foreground=Ink("#B33E2F"),Margin=new Thickness(0,8,0,10),MaxHeight=85};
   content.Children.Add(warning);
   var bottom=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,0,-8,0)};
   var cancel=Tool("取消");var ok=Tool(old==null?"添加":"保存",true);
   cancel.IsCancel=true;ok.IsDefault=true;
   bottom.Children.Add(cancel); bottom.Children.Add(ok);content.Children.Add(bottom);
   paste.Click+=(s,e)=>{try{path.Text=Clipboard.GetText().Trim();}catch{warning.Text="剪贴板正忙，请重试。";}};
   folder.Click+=(s,e)=>{using(var d=new Forms.FolderBrowserDialog{Description="选择要打开的文件夹",ShowNewFolderButton=false}){
    if(Directory.Exists(path.Text))d.SelectedPath=path.Text;
    if(d.ShowDialog(new OwnerHandle(new WindowInteropHelper(dialog).Handle))==Forms.DialogResult.OK)path.Text=d.SelectedPath;
   }};
   file.Click+=(s,e)=>{var d=new OpenFileDialog{Title="选择程序、快捷方式或文件",Filter="程序和快捷方式|*.exe;*.lnk;*.appref-ms|所有文件|*.*",DereferenceLinks=false};
    if(d.ShowDialog(dialog)==true)path.Text=d.FileName;};
   dialog.ContentRendered+=(s,e)=>{path.Focus();path.SelectAll();};
   Entry result=null;
   ok.Click+=(s,e)=>{
    try{
     var candidate=Entry.From(name.Text,path.Text);
     if(cfg.Items.Any(i=>i!=old && String.Equals(i.Target,candidate.Target,StringComparison.OrdinalIgnoreCase))){warning.Text="该路径已在列表中。";return;}
     if(old!=null)candidate.Picture=old.Picture;
     result=candidate;dialog.DialogResult=true;
    }catch(Exception ex){warning.Text=ex.Message;}
   };
   if(dialog.ShowDialog()==true){
    if(old==null)cfg.Items.Add(result);else cfg.Replace(old,result);
    Refresh(); if(old==null)Find<ScrollViewer>("Scroll").ScrollToBottom();
   }
  }finally{busy=false;away=-1;}
 }
 class OwnerHandle:Forms.IWin32Window{public IntPtr Handle{get;private set;} public OwnerHandle(IntPtr handle){Handle=handle;}}
}
static class Program {
 [STAThread] static void Main(){
  using(var mutex=new Mutex(false,@"Local\SuiShouKai_227CFC4"))
  using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\SuiShouKai_Raise_227CFC4")){
   try{if(!mutex.WaitOne(0)){signal.Set();return;}}catch(AbandonedMutexException){}
   try{
    var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
    var win=new PanelWindow(Config.Load());
    var watcher=ThreadPool.RegisterWaitForSingleObject(signal,(s,t)=>win.Dispatcher.BeginInvoke(new Action(win.Summon)),null,Timeout.Infinite,false);
    try{app.Run(win);}finally{watcher.Unregister(null);}
   }catch(Exception ex){MessageBox.Show(ex.GetBaseException().Message,"随手开启动异常",MessageBoxButton.OK,MessageBoxImage.Error);}
   finally{mutex.ReleaseMutex();}
  }
 }
}
}

