using System;using System.Collections.Generic;using System.IO;using System.Linq;using System.Runtime.InteropServices;using System.Windows.Forms;using AzLua;
class ManagerShellTests {
 [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr window,int message,IntPtr wparam,IntPtr lparam);
 static void Check(bool value,string message){if(!value)throw new Exception(message);}
 static void Fails(Action action){try{action();}catch{return;}throw new Exception("Expected hotkey change to fail");}
 static IEnumerable<Control> Descendants(Control parent){
  foreach(Control child in parent.Controls){yield return child;foreach(var nested in Descendants(child))yield return nested;}
 }
 [STAThread]static int Main(string[] args){try{
  Application.EnableVisualStyles();string root=Path.GetFullPath(args[0]);var store=new Store(root);
  Check(store.Config.ManagerHotkey.key==45&&store.Config.ManagerHotkeyEnabled,"Default shortcut is not Insert");
  using(var dialog=new SettingsDialog(@"C:\Current\Game.exe","",null,null,null,null,null)){
   var check=Descendants(dialog).OfType<SoftButton>().Single(x=>x.Text=="启动前自检");
   var game=Descendants(dialog).OfType<TextBox>().Single(x=>x.Text==@"C:\Current\Game.exe");
   Check(check.Enabled,"Saved game path cannot be checked");
   game.Text=@"C:\New\Game.exe";
   Check(!check.Enabled&&check.Text=="请先保存设置","Prelaunch check was available for an unsaved game path");
   game.Text=@"c:\current\game.exe";
   Check(check.Enabled&&check.Text=="启动前自检","Returning to saved game path did not restore prelaunch check");
   var integration=Descendants(dialog).OfType<SoftButton>().Single(x=>x.Text=="接入启动器");
   var launcher=Descendants(dialog).OfType<TextBox>().Single(x=>x!=game);
   launcher.Text=@"C:\Launcher\AZUPRO_JP_Gamelauncher.exe";
   Check(dialog.LauncherPath==launcher.Text&&!integration.Enabled&&integration.Text=="日服不支持接入","Japanese launcher should remain selectable for launching without offering integration");
   launcher.Text=@"C:\Launcher\launcher.exe";
   Check(integration.Enabled&&integration.Text=="接入启动器","Selecting a different launcher did not restore the integration entry");
  }
  store.Config.ManagerHotkey=new TrialHotkey{key=135,control=true,alt=true,shift=true};store.Save();
  using(var shell=new ManagerShell(store,true)){
   Check(!shell.WindowVisible&&shell.RegisteredHotkey!=0,"Hidden manager did not register its global key");
   int first=shell.RegisteredHotkey;SendMessage(shell.MessageWindow,0x312,new IntPtr(first),IntPtr.Zero);Application.DoEvents();
   Check(shell.WindowVisible,"Registered shortcut did not open the manager");
   shell.HideManager();Application.DoEvents();Check(!shell.WindowVisible,"Close did not retain tray residency");
   SendMessage(shell.MessageWindow,ManagerWindow.ShowMessage,IntPtr.Zero,IntPtr.Zero);Application.DoEvents();
   Check(shell.WindowVisible&&Application.OpenForms.OfType<MainForm>().Count()==1,"IPC activation created duplicate windows");
   Check(!Application.OpenForms.OfType<MainForm>().Single().TopMost,"Manager should only stay on top when explicitly pinned");
   shell.SetHotkey(new TrialHotkey{key=135,control=true,alt=true,shift=true},true);
   Check(shell.RegisteredHotkey==first,"Saving an unchanged hotkey should keep its registration");
   using(var collision=new ManagerWindow("AzurLua Hotkey Test "+Guid.NewGuid().ToString("N"))){
    Check(collision.Register(1,new TrialHotkey{key=134,control=true,alt=true,shift=true}),"Unable to reserve conflict fixture key");
    Fails(()=>shell.SetHotkey(new TrialHotkey{key=134,control=true,alt=true,shift=true},true));
    Check(shell.RegisteredHotkey==first&&new Store(root).Config.ManagerHotkey.key==135,"Conflict discarded the original binding");
   }
   shell.SetHotkey(new TrialHotkey{key=133,control=true,shift=true},true);
   var saved=new Store(root).Config;Check(saved.ManagerHotkey.key==133&&saved.ManagerHotkey.control&&saved.ManagerHotkey.shift&&!saved.ManagerHotkey.alt,"Custom chord did not persist");
   shell.SetHotkey(saved.ManagerHotkey,false);shell.HideManager();Application.DoEvents();
   SendMessage(shell.MessageWindow,0x312,new IntPtr(first),IntPtr.Zero);Check(!shell.WindowVisible&&shell.RegisteredHotkey==0,"Disabled shortcut still activates");
   shell.SetHotkey(saved.ManagerHotkey,true);
  }
  using(var reopened=new ManagerShell(new Store(root),true)){Check(reopened.RegisteredHotkey!=0&&!reopened.WindowVisible,"Saved chord failed after reopening");}
  File.WriteAllText(Path.Combine(root,"proof.txt"),"PASS default Insert; hidden tray startup; global shortcut activation; window reuse; close-to-tray; unchanged binding; conflict preservation; custom chord persistence; disabled shortcut; reopen and cleanup");
  Console.WriteLine(File.ReadAllText(Path.Combine(root,"proof.txt")));return 0;
 }catch(Exception error){Directory.CreateDirectory(args[0]);File.WriteAllText(Path.Combine(args[0],"error.txt"),error.ToString());Console.Error.WriteLine(error);return 1;}}
}
