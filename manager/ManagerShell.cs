using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Security.Principal;
using System.Windows.Forms;

namespace AzLua {
 internal enum ManagerPresentation { Foreground, Tray, Background, Minimized, Maximized }

 internal sealed class ManagerWindow : NativeWindow,IDisposable {
  internal const int ShowMessage=0x8000+71;
  internal const int ExitMessage=0x8000+72;
  internal Action ShowRequested,ExitRequested;internal int HotkeyId;
  [DllImport("user32.dll",SetLastError=true)]static extern bool RegisterHotKey(IntPtr window,int id,uint modifiers,uint key);
  [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr window,int id);
  [DllImport("user32.dll")]static extern bool ChangeWindowMessageFilterEx(IntPtr window,uint message,uint action,IntPtr change);
  internal ManagerWindow(string name){CreateHandle(new CreateParams{Caption=name,ExStyle=0x80});ChangeWindowMessageFilterEx(Handle,ShowMessage,1,IntPtr.Zero);ChangeWindowMessageFilterEx(Handle,ExitMessage,1,IntPtr.Zero);}
  internal bool Register(int id,TrialHotkey binding){return RegisterHotKey(Handle,id,0x4000u|(binding.alt?1u:0)|(binding.control?2u:0)|(binding.shift?4u:0),(uint)binding.key);}
  internal void Unregister(int id){if(id!=0)UnregisterHotKey(Handle,id);}
  protected override void WndProc(ref Message message){
   if(message.Msg==ExitMessage){if(ExitRequested!=null)ExitRequested();return;}
   if(message.Msg==ShowMessage||message.Msg==0x312&&message.WParam.ToInt32()==HotkeyId){if(ShowRequested!=null)ShowRequested();return;}base.WndProc(ref message);
  }
  public void Dispose(){Unregister(1);Unregister(2);DestroyHandle();}
 }
 internal sealed class ManagerShell : ApplicationContext {
  readonly Store store;readonly MainForm form;readonly ManagerWindow window;readonly NotifyIcon tray;
  readonly ContextMenuStrip trayMenu;
  readonly System.Windows.Forms.Timer privilegeTimer=new System.Windows.Forms.Timer{Interval=3000};
  bool exiting,elevationDeclined,disposed;TrialHotkey registeredBinding;
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindow(string cls,string caption);
  [DllImport("user32.dll")]static extern bool PostMessage(IntPtr window,int message,IntPtr wparam,IntPtr lparam);
  [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr window,out uint process);
  [DllImport("user32.dll")]static extern bool AllowSetForegroundWindow(uint process);
  [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr window);
  [DllImport("user32.dll")]static extern bool IsWindowEnabled(IntPtr window);
  [DllImport("user32.dll")]static extern bool BringWindowToTop(IntPtr window);
  [DllImport("user32.dll")]static extern bool AttachThreadInput(uint from,uint to,bool attach);
  [DllImport("kernel32.dll")]static extern uint GetCurrentThreadId();
  [DllImport("kernel32.dll")]static extern IntPtr OpenProcess(uint access,bool inherit,int process);
  [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr handle);
  [DllImport("advapi32.dll")]static extern bool OpenProcessToken(IntPtr process,uint access,out IntPtr token);
  [DllImport("advapi32.dll")]static extern bool GetTokenInformation(IntPtr token,int kind,out int value,int length,out int needed);
  internal static bool NeedsElevation(Store source){
   using(var identity=WindowsIdentity.GetCurrent())if(new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator))return false;
   string game=source.Config.Game;if(String.IsNullOrWhiteSpace(game))return false;
   foreach(var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(game)))using(process){
    IntPtr handle=OpenProcess(0x1000,false,process.Id);if(handle==IntPtr.Zero)continue;
    try{IntPtr token;if(!OpenProcessToken(handle,8,out token))continue;try{int value,needed;if(GetTokenInformation(token,20,out value,4,out needed)&&value!=0)return true;}finally{CloseHandle(token);}}
    finally{CloseHandle(handle);}
   }
   return false;
  }
  internal static string ElevationFailure;
  internal static ManagerPresentation PresentationFromArguments(string[] args){
   if(args.Contains("--tray"))return ManagerPresentation.Tray;
   if(args.Contains("--background"))return ManagerPresentation.Background;
   if(args.Contains("--minimized"))return ManagerPresentation.Minimized;
   if(args.Contains("--maximized-background"))return ManagerPresentation.Maximized;
   return ManagerPresentation.Foreground;
  }
  internal static string HandoffArguments(ManagerPresentation presentation){
   switch(presentation){
    case ManagerPresentation.Tray:return "--tray --handoff";
    case ManagerPresentation.Background:return "--background --handoff";
    case ManagerPresentation.Minimized:return "--minimized --handoff";
    case ManagerPresentation.Maximized:return "--maximized-background --handoff";
    default:return "--show --handoff";
   }
  }
  static bool Elevate(Store source,ManagerPresentation presentation){
   Diag.Log("Elevation handoff: "+presentation);
   try{Process.Start(new ProcessStartInfo(Path.Combine(source.Root,"AzurLuaModManager.exe"),HandoffArguments(presentation)){UseShellExecute=true,Verb="runas",WorkingDirectory=source.Root});return true;}
   catch(System.ComponentModel.Win32Exception error){
    // 1223 = 用户取消了 UAC；5 = 当前环境无法触发提权（UAC 关闭 / 受限令牌 / 无交互桌面）。
    // 两种都按普通权限继续，不能因为拿不到管理员权限就让整个管理器启动失败。
    ElevationFailure=error.NativeErrorCode==1223?"已取消管理员授权，按普通权限运行。":"无法请求管理员权限（"+error.Message+"），按普通权限运行；写入游戏目录时可能失败。";
    return false;
   }catch(Exception error){ElevationFailure="无法请求管理员权限（"+error.Message+"），按普通权限运行。";return false;}
  }
  internal static string Key(string root){using(var hash=SHA256.Create())return "AzurLua.Manager."+BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(Path.GetFullPath(root).TrimEnd('\\').ToUpperInvariant()))).Replace("-","").Substring(0,24);}
  internal static bool RequestExit(string root){
   // 只用 FindWindow 判断是否退出：跨权限（管理器已提权、安装器普通权限）时
   // 打开对方进程句柄会拿到 ERROR_ACCESS_DENIED，WaitForExit 直接抛 Win32Exception。
   var window=FindWindow(null,Key(root));
   if(window==IntPtr.Zero)return true;
   if(!PostMessage(window,ManagerWindow.ExitMessage,IntPtr.Zero,IntPtr.Zero))
    return FindWindow(null,Key(root))==IntPtr.Zero;
   for(int attempt=0;attempt<40;attempt++){
    Thread.Sleep(100);
    if(FindWindow(null,Key(root))==IntPtr.Zero)return true;
   }
   return false;
  }
  internal static void EnsureRunning(string root,bool show){
   var current=FindWindow(null,Key(root));if(current!=IntPtr.Zero){if(show){uint pid;GetWindowThreadProcessId(current,out pid);AllowSetForegroundWindow(pid);PostMessage(current,ManagerWindow.ShowMessage,IntPtr.Zero,IntPtr.Zero);}return;}
   string exe=Path.Combine(root,"AzurLuaModManager.exe");if(!File.Exists(exe))throw new Exception("管理器程序不存在。");
   Process.Start(new ProcessStartInfo(exe,show?"--show":"--tray"){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,WorkingDirectory=root});
  }
  internal static void Run(Store store,ManagerPresentation presentation,bool handoff=false){
   bool activate=presentation==ManagerPresentation.Foreground;
   if(!handoff&&FindWindow(null,Key(store.Root))!=IntPtr.Zero){Diag.Log("Run: existing window, reuse");if(activate)EnsureRunning(store.Root,true);return;}
   // 提权只是"尽量"：Process.Start 成功不代表新实例真的起来了（UAC 未响应、子进程启动即退出
   // 都会留下"窗口闪一下就没了"的观感）。等不到新实例就继续用当前进程跑，不能让界面凭空消失。
   Diag.Log("Run: presentation="+presentation+" handoff="+handoff+" needsElevation="+NeedsElevation(store));
   if(!handoff&&NeedsElevation(store)&&Elevate(store,presentation)){
    for(int i=0;i<50;i++){
     Thread.Sleep(100);
     if(FindWindow(null,Key(store.Root))!=IntPtr.Zero){Diag.Log("Run: elevated instance ready, exit");return;}
    }
    Diag.Log("Run: elevated instance never showed up, continue unelevated");
    ElevationFailure="管理员实例未就绪，已按普通权限继续；写入游戏目录时可能失败。";
   }
   bool created;using(var gate=new Mutex(true,"Local\\"+Key(store.Root),out created)){
    if(!created&&handoff){try{created=gate.WaitOne(5000);}catch(AbandonedMutexException){created=true;}}
    if(!created){Diag.Log("Run: mutex held elsewhere, exit");if(activate){for(int i=0;i<20&&FindWindow(null,Key(store.Root))==IntPtr.Zero;i++)Thread.Sleep(100);if(FindWindow(null,Key(store.Root))!=IntPtr.Zero)EnsureRunning(store.Root,true);}return;}
    Diag.Log("Run: entering message loop");
    try{using(var shell=new ManagerShell(store,presentation))Application.Run(shell);}finally{Diag.Log("Run: message loop ended");gate.ReleaseMutex();}
   }
  }
  internal ManagerShell(Store source,ManagerPresentation presentation){
   store=source;form=new MainForm(store);window=new ManagerWindow(Key(store.Root));window.ShowRequested=ShowManager;
   window.ExitRequested=()=>{if(CanHandOff())ExitManager();};
   trayMenu=new ContextMenuStrip{Renderer=new CloudyMenuRenderer(),ShowImageMargin=false};
   trayMenu.Items.Add("打开管理器",null,(s,e)=>ShowManager());trayMenu.Items.Add("窗口快捷键…",null,(s,e)=>ConfigureHotkey());trayMenu.Items.Add("退出管理器",null,(s,e)=>ExitManager());
   tray=new NotifyIcon{Icon=AppIconBank.GetIcon()??SystemIcons.Application,Text="AzurLua 模组管理器",ContextMenuStrip=trayMenu,Visible=true};tray.DoubleClick+=(s,e)=>ShowManager();
   form.ManagerHotkeyRequested+=(s,e)=>ConfigureHotkey();
   form.FormClosing+=(s,e)=>{Diag.Log("FormClosing reason="+e.CloseReason+" exiting="+exiting);if(!exiting&&e.CloseReason==CloseReason.UserClosing){e.Cancel=true;form.Hide();}};
   form.FormClosed+=(s,e)=>{if(!exiting)ExitThread();};
   privilegeTimer.Tick+=(s,e)=>{if(exiting||elevationDeclined||!CanHandOff()||!NeedsElevation(store))return;TryElevation(BackgroundPresentation);};privilegeTimer.Start();
   try{SetHotkey(store.Config.ManagerHotkey??new TrialHotkey{key=45},store.Config.ManagerHotkeyEnabled,false);}catch(Exception error){form.SetShellStatus(error.Message);}
   if(!String.IsNullOrEmpty(ElevationFailure)){form.SetShellStatus(ElevationFailure);ElevationFailure=null;}
   if(presentation==ManagerPresentation.Foreground)ShowManager();
   else if(presentation!=ManagerPresentation.Tray){
    var state=presentation==ManagerPresentation.Minimized?FormWindowState.Minimized:
      presentation==ManagerPresentation.Maximized?FormWindowState.Maximized:FormWindowState.Normal;
    form.ShowInBackground(state);
   }
  }
  internal bool WindowVisible{get{return form.Visible;}}
  internal ManagerPresentation BackgroundPresentation{get{
   if(!form.Visible)return ManagerPresentation.Tray;
   if(form.WindowState==FormWindowState.Minimized)return ManagerPresentation.Minimized;
   if(form.WindowState==FormWindowState.Maximized)return ManagerPresentation.Maximized;
   return ManagerPresentation.Background;
  }}
  internal IntPtr MessageWindow{get{return window.Handle;}}
  internal int RegisteredHotkey{get{return window.HotkeyId;}}
  bool CanHandOff(){
   return !form.HasPendingOperations&&(!form.IsHandleCreated||IsWindowEnabled(form.Handle))
    &&!Application.OpenForms.Cast<Form>().Any(other=>other!=form&&other.Visible);
  }
  bool TryElevation(ManagerPresentation presentation){
   if(!CanHandOff())return false;
   try{using(store.LockModChanges()){}}
   catch{ return false; }
   try{
    if(Elevate(store,presentation)){
     using(store.LockModChanges()){CloseForExit();return true;}
    }
    elevationDeclined=true;
   }
   catch(Exception error){form.SetShellStatus(error.Message);elevationDeclined=true;}
   return false;
  }
  internal void ShowManager(){
   if(!exiting&&!elevationDeclined&&NeedsElevation(store)&&TryElevation(ManagerPresentation.Foreground))return;
   if(form.IsDisposed)return;form.TopMost=form.PinTopMost;form.Show();if(form.WindowState==FormWindowState.Minimized)form.WindowState=FormWindowState.Normal;
   Form target=form;foreach(Form owned in form.OwnedForms)if(owned.Visible)target=owned;
   target.BringToFront();target.Activate();
   if(GetForegroundWindow()==target.Handle||SetForegroundWindow(target.Handle))return;
   uint ignored;uint foreground=GetWindowThreadProcessId(GetForegroundWindow(),out ignored),current=GetCurrentThreadId();
   bool attached=foreground!=0&&foreground!=current&&AttachThreadInput(current,foreground,true);
   try{BringWindowToTop(target.Handle);SetForegroundWindow(target.Handle);target.Activate();}
   finally{if(attached)AttachThreadInput(current,foreground,false);}
  }
  internal void HideManager(){form.Close();}
  internal void SetHotkey(TrialHotkey binding,bool enabled,bool save=true){
   if(enabled)binding.Validate();int previous=window.HotkeyId,next=previous==1?2:1;
   bool same=previous!=0&&registeredBinding!=null&&binding.key==registeredBinding.key&&binding.control==registeredBinding.control&&binding.alt==registeredBinding.alt&&binding.shift==registeredBinding.shift;
   bool added=enabled&&!same;
   if(added&&!window.Register(next,binding))throw new Exception("此窗口快捷键已被占用，原快捷键保持不变。");
   try{if(save)store.UpdateSettings(settings=>{settings.ManagerHotkey=binding;settings.ManagerHotkeyEnabled=enabled;});}
   catch{if(added)window.Unregister(next);throw;}
   if(!enabled||!same)window.Unregister(previous);window.HotkeyId=enabled?(same?previous:next):0;registeredBinding=enabled?binding:null;
   tray.Text=enabled?"AzurLua · "+binding:"AzurLua 模组管理器";form.SetShellStatus(enabled?"窗口快捷键："+binding:"窗口快捷键已关闭；可从托盘打开管理器。");
  }
  void ConfigureHotkey(){ShowManager();if(exiting)return;using(var dialog=new ManagerHotkeyForm(new Store(store.Root).Config,(key,enabled)=>SetHotkey(key,enabled)))dialog.ShowDialog(form);}
  internal void ExitManager(){
   Diag.Log("ExitManager from "+new StackTrace().GetFrame(1).GetMethod().Name);
   try{using(store.LockModChanges())CloseForExit();}
   catch(Exception error){ShowManager();form.SetShellStatus(error.Message);}
  }
  void CloseForExit(){
   if(exiting)return;
   exiting=true;
   privilegeTimer.Stop();
   form.Close();
   ExitThread();
  }
  protected override void Dispose(bool disposing){
   if(disposing&&!disposed){
    disposed=true;
    privilegeTimer.Dispose();
    window.Dispose();
    tray.Visible=false;
    tray.ContextMenuStrip=null;
    tray.Dispose();
    trayMenu.Dispose();
    form.Dispose();
   }
   base.Dispose(disposing);
  }
 }
 internal sealed class ManagerHotkeyForm:MonitorDpiForm {
  internal ManagerHotkeyForm(Settings settings,Action<TrialHotkey,bool> save){
   Text="管理器窗口快捷键";Icon=AppIconBank.GetIcon();ClientSize=new Size(UiStyle.S(460),UiStyle.S(260));FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=false;StartPosition=FormStartPosition.CenterParent;BackColor=UiStyle.CanvasBg;ForeColor=UiStyle.TextMain;Font=new Font(UiStyle.FontFamily,9.5f);
   var card=new CardPanel{Location=new Point(UiStyle.S(16),UiStyle.S(14)),Size=new Size(UiStyle.S(428),UiStyle.S(180))};
   var initial=settings.ManagerHotkey??new TrialHotkey{key=45};
   var enabled=new ToggleSwitch{Text="启用全局快捷键",Checked=settings.ManagerHotkeyEnabled,Left=UiStyle.S(18),Top=UiStyle.S(16),Width=UiStyle.S(300),BackColor=UiStyle.CardBg,ForeColor=UiStyle.TextMain};
   var key=new TextBox{Left=UiStyle.S(18),Top=UiStyle.S(50),Width=UiStyle.S(390),ReadOnly=true,ShortcutsEnabled=false,BackColor=UiStyle.CanvasBg,ForeColor=UiStyle.TextMain,BorderStyle=BorderStyle.FixedSingle};
   int selected=initial.key;
   var ctrl=new CheckBox{Text="Ctrl",Checked=initial.control,Left=UiStyle.S(18),Top=UiStyle.S(90),Width=UiStyle.S(85),BackColor=UiStyle.CardBg};
   var alt=new CheckBox{Text="Alt",Checked=initial.alt,Left=UiStyle.S(112),Top=UiStyle.S(90),Width=UiStyle.S(85),BackColor=UiStyle.CardBg};
   var shift=new CheckBox{Text="Shift",Checked=initial.shift,Left=UiStyle.S(206),Top=UiStyle.S(90),Width=UiStyle.S(90),BackColor=UiStyle.CardBg};
   Action refreshPreview=()=>{key.Text=new TrialHotkey{key=selected,control=ctrl.Checked,alt=alt.Checked,shift=shift.Checked}.ToString();};
   refreshPreview();
   ctrl.CheckedChanged+=(s,e)=>refreshPreview();
   alt.CheckedChanged+=(s,e)=>refreshPreview();
   shift.CheckedChanged+=(s,e)=>refreshPreview();
   key.PreviewKeyDown+=(s,e)=>{e.IsInputKey=true;};
   key.KeyDown+=(s,e)=>{
    e.Handled=true;e.SuppressKeyPress=true;
    if(e.KeyCode==Keys.ControlKey||e.KeyCode==Keys.ShiftKey||e.KeyCode==Keys.Menu||e.KeyCode==Keys.LWin||e.KeyCode==Keys.RWin)return;
    selected=(int)e.KeyCode;ctrl.Checked=e.Control;alt.Checked=e.Alt;shift.Checked=e.Shift;
    refreshPreview();
   };
   var message=new Label{Text="点击输入框后直接按下单键或 Ctrl / Alt / Shift 组合键，也可手动勾选下方修饰键。",Left=UiStyle.S(18),Top=UiStyle.S(126),Width=UiStyle.S(390),Height=UiStyle.S(42),ForeColor=UiStyle.TextMuted,BackColor=UiStyle.CardBg};
   card.Controls.AddRange(new Control[]{enabled,key,ctrl,alt,shift,message});
   Controls.Add(card);
   var apply=new SoftButton{Text="保存",Left=UiStyle.S(256),Top=UiStyle.S(208),Size=new Size(UiStyle.S(90),UiStyle.S(34)),Font=new Font(UiStyle.FontFamily,9.5f,FontStyle.Bold)};
   apply.UsePrimary();
   var cancel=new SoftButton{Text="取消",Left=UiStyle.S(354),Top=UiStyle.S(208),Size=new Size(UiStyle.S(90),UiStyle.S(34))};
   cancel.Click+=(s,e)=>{DialogResult=DialogResult.Cancel;Close();};
   apply.Click+=(s,e)=>{try{save(new TrialHotkey{key=selected,control=ctrl.Checked,alt=alt.Checked,shift=shift.Checked},enabled.Checked);DialogResult=DialogResult.OK;Close();}catch(Exception error){message.Text=error.Message;}};
   Controls.AddRange(new Control[]{apply,cancel});
  }
 }
}
