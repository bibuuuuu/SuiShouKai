using System;
using System.Text;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.IO;
using System.Windows.Threading;

namespace Quick {
// Window selection and packaged-app identity from CodexAltQ.
// Run on the launcher's existing UI thread without a second tray or message loop.
internal sealed class CodexWindow {
    const string AppId = "OpenAI.Codex_2p2nqsd0c76g0!App";
    delegate bool EnumProc(IntPtr h,IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb,IntPtr data);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h,int cmd);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h,int cmd);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h,int index);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder b,int n);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern int GetPackageFamilyName(IntPtr h,ref uint len,StringBuilder b);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access,bool inherit,uint pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    static bool IsCodex(IntPtr w) {
        uint pid; GetWindowThreadProcessId(w,out pid);
        IntPtr h=OpenProcess(0x1000,false,pid);
        if(h==IntPtr.Zero)return false;
        try{
            uint len=256;var b=new StringBuilder(256);
            return GetPackageFamilyName(h,ref len,b)==0 && String.Equals(b.ToString(),"OpenAI.Codex_2p2nqsd0c76g0",StringComparison.OrdinalIgnoreCase)
                && IsMainProcess(pid);
        } finally {CloseHandle(h);}
    }
    static bool IsMainProcess(uint pid){
        try{using(var p=Process.GetProcessById((int)pid)){return p.ProcessName=="ChatGPT"||p.ProcessName=="Codex";}}catch{return false;}
    }
    internal static IntPtr FindMain(){
        IntPtr found=IntPtr.Zero;
        EnumWindows(delegate(IntPtr w,IntPtr unused){
            if(!IsWindowVisible(w)||GetWindow(w,4)!=IntPtr.Zero||(GetWindowLong(w,-20)&0x08000080)!=0)return true;
            var b=new StringBuilder(80);GetClassName(w,b,b.Capacity);
            if(b.ToString()!="Chrome_WidgetWin_1"||!IsCodex(w))return true;
            found=w;return false;
        },IntPtr.Zero);
        return found;
    }

    readonly DispatcherTimer focus=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(75)};
    readonly Stopwatch launchDelay=new Stopwatch();
    IntPtr restoring,origin;
    int retries;
    public CodexWindow(){focus.Tick+=RetryFocus;}
    public void Cancel(){focus.Stop();}
    void RetryFocus(object sender,EventArgs args){
        IntPtr active=GetForegroundWindow();
        // Never pull focus back if the user has since switched to another window.
        if(active==restoring || (active!=IntPtr.Zero&&active!=origin) ||
           !IsWindowVisible(restoring) || --retries<=0 || !IsCodex(restoring)){
            focus.Stop();return;
        }
        if(!IsIconic(restoring))SetForegroundWindow(restoring);
    }
    static void StartApp(){
        string explorer=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe");
        using(Process child=Process.Start(new ProcessStartInfo(explorer,@"shell:AppsFolder\"+AppId){UseShellExecute=true})){}
    }
    public void Toggle(bool minimize){
        SwitchTo(FindMain(),minimize,StartApp);
    }
    void SwitchTo(IntPtr target,bool minimize,Action start){
        Cancel();
        if(target==IntPtr.Zero){
            if(launchDelay.IsRunning&&launchDelay.ElapsedMilliseconds<3000)return;
            launchDelay.Restart();
            start();
            return;
        }
        launchDelay.Reset();
        origin=GetForegroundWindow();
        if(minimize&&origin==target&&!IsIconic(target)){
            ShowWindowAsync(target,6); // SW_MINIMIZE
            return;
        }
        if(IsIconic(target))ShowWindowAsync(target,9); // SW_RESTORE
        SetForegroundWindow(target);
        restoring=target;
        retries=5;
        focus.Start();
    }
}
}
