using System;using System.Collections.Generic;using System.IO;using System.Linq;using System.Runtime.InteropServices;using System.Windows.Forms;using AzLua;
class ManagerShellTests {
 [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr window,int message,IntPtr wparam,IntPtr lparam);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindow(string className,string caption);
 [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr window,out WindowRect rect);
 [DllImport("user32.dll")]static extern bool GetUpdateRect(IntPtr window,out WindowRect rect,bool erase);
 [DllImport("user32.dll")]static extern IntPtr GetCapture();
 [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr window);
 [StructLayout(LayoutKind.Sequential)]
 struct WindowRect { public int Left,Top,Right,Bottom; }
 static void Check(bool value,string message){if(!value)throw new Exception(message);}
 static void Fails(Action action){try{action();}catch{return;}throw new Exception("Expected hotkey change to fail");}
 static IEnumerable<Control> Descendants(Control parent){
  foreach(Control child in parent.Controls){yield return child;foreach(var nested in Descendants(child))yield return nested;}
 }
 static void ListMouse(ModListBox list,int message,int flags,int x,int y){
  SendMessage(list.Handle,message,new IntPtr(flags),new IntPtr((y << 16) | (x & 0xffff)));
 }
 static string ListOrder(ModListBox list){
  return String.Join(",",list.Items.Cast<ModRowItem>().Select(row=>row.Mod.Id));
 }
 static void CheckDragOrder(string root){
  var store=new Store(root);
  foreach(string id in new[]{"a","b","c","d"}){
   string folder=Path.Combine(store.ModsPath,id);
   Directory.CreateDirectory(folder);
   File.WriteAllText(Path.Combine(folder,"mod.ini"),"[mod]\napi=azlua1\nid="+id+"\nentry=main.lua\nenabled=false\n");
   File.WriteAllText(Path.Combine(folder,"main.lua"),"");
  }
  using(var form=new MainForm(store)){
   form.Show();Application.DoEvents();
   var list=Descendants(form).OfType<ModListBox>().Single();
   int x=list.ClientSize.Width/2;
   Func<int,int> center=index=>list.GetItemRectangle(index).Top+list.ItemHeight/2;
   Check(ListOrder(list)=="a,b,c,d","Drag fixture did not start in order");
   ListMouse(list,0x0200,0,x,center(1));
   list.Update();
   ListMouse(list,0x0200,0,x,center(2));
   WindowRect dirty;
   Check(GetUpdateRect(list.Handle,out dirty,false)&&dirty.Top==list.GetItemRectangle(1).Top&&
    dirty.Bottom==list.GetItemRectangle(2).Bottom,"Hover repainted outside the two affected rows");
   list.Update();
   ListMouse(list,0x0201,1,x,center(0));
   Check(FindWindow(null,DragCardWindow.WindowCaption)==IntPtr.Zero,"Clicking showed a drag preview before movement");
   ListMouse(list,0x0200,1,x,center(1));
   IntPtr preview=FindWindow(null,DragCardWindow.WindowCaption);
   WindowRect first=new WindowRect(),moved=new WindowRect();
   Check(preview!=IntPtr.Zero&&IsWindowVisible(preview)&&GetWindowRect(preview,out first),"Drag preview did not appear");
   Check(GetCapture()==list.Handle,"Drag preview stole mouse capture");
   ListMouse(list,0x0200,1,x+25,center(1)+15);
   Check(GetWindowRect(preview,out moved)&&moved.Left-first.Left==25&&moved.Top-first.Top==15,
    "Drag preview did not track horizontal and vertical movement");
   ListMouse(list,0x0202,0,x,center(2));
   Application.DoEvents();
   Check(FindWindow(null,DragCardWindow.WindowCaption)==IntPtr.Zero,"Drop left a drag preview behind");
   Check(ListOrder(list)=="b,c,a,d","Drag down did not insert at the release position");
   Check(((ModRowItem)list.SelectedItem).Mod.Id=="a","Drag changed selection away from the moved mod");
   ListMouse(list,0x0201,1,x,center(2));
   ListMouse(list,0x0200,1,x,center(1));
   ListMouse(list,0x0202,0,-1,center(0));
   Application.DoEvents();
   Check(ListOrder(list)=="a,b,c,d","Drag up outside the horizontal bounds did not insert");
   ListMouse(list,0x0201,1,x,center(0));
   ListMouse(list,0x0200,1,x,center(1));
   list.Capture=false;
   Check(FindWindow(null,DragCardWindow.WindowCaption)==IntPtr.Zero,"Capture loss left a drag preview behind");
   ListMouse(list,0x0202,0,x,center(3));
   Application.DoEvents();
   Check(ListOrder(list)=="a,b,c,d","Capture loss committed a canceled drag");
   ListMouse(list,0x0201,1,x,center(0));
   ListMouse(list,0x0200,1,x,center(1));
   ListMouse(list,0x0202,0,x,center(3));
   Application.DoEvents();
   Check(ListOrder(list)=="b,c,d,a","Drag did not insert at the end");
  }
  using(var reopened=new MainForm(new Store(root))){
   reopened.Show();Application.DoEvents();
   var list=Descendants(reopened).OfType<ModListBox>().Single();
   Check(ListOrder(list)=="b,c,d,a","Dragged order was lost after reopening");
  }
  using(var form=new Form{ClientSize=new System.Drawing.Size(300,150)})
  using(var list=new ModListBox{Dock=DockStyle.Fill}){
   form.Controls.Add(list);
   for(int i=0;i<10;i++)list.Items.Add(new ModRowItem{Mod=new Mod{Id="mod"+i,Name="Mod "+i}});
   form.Show();Application.DoEvents();
   int from=-1,to=-1;
   list.ModMoved+=(source,target)=>{from=source;to=target;};
   int x=list.ClientSize.Width/2, bottom=list.ClientSize.Height-1;
   ListMouse(list,0x0201,1,x,list.ItemHeight/2);
   ListMouse(list,0x0200,1,x,bottom);
   // 冷启动时第一次拖拽要等定时器起来，2 秒不够；同时周期性重发鼠标位置，保证自动滚动定时器不被漏掉。
   var wait=System.Diagnostics.Stopwatch.StartNew();long reported=0;
   while(list.IndexFromPoint(new System.Drawing.Point(x,bottom))!=list.Items.Count-1 && wait.ElapsedMilliseconds<8000){
    Application.DoEvents();
    System.Threading.Thread.Sleep(10);
    if(wait.ElapsedMilliseconds-reported>=250){reported=wait.ElapsedMilliseconds;ListMouse(list,0x0200,1,x,bottom);}
   }
   Check(list.TopIndex>0,"Holding at the bottom did not scroll the list");
   ListMouse(list,0x0202,0,x,bottom);
   Application.DoEvents();
   Check(from==0&&to==list.Items.Count-1,"Scrolling did not make the last mod a drop target");
  }
 }
 [STAThread]static int Main(string[] args){try{
  Application.EnableVisualStyles();string root=Path.GetFullPath(args[0]);var store=new Store(root);
  // UI 线程上的未处理异常默认会弹模态框，测试会一直卡在那里；改成落盘后立即失败。
  Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
  Application.ThreadException+=(s,e)=>{try{Directory.CreateDirectory(args[0]);File.WriteAllText(Path.Combine(args[0],"thread.txt"),e.Exception.ToString());}catch{}Environment.Exit(3);};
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
  using(var shell=new ManagerShell(store,ManagerPresentation.Tray)){
   Check(!shell.WindowVisible&&shell.RegisteredHotkey!=0,"Hidden manager did not register its global key");
   Check(shell.BackgroundPresentation==ManagerPresentation.Tray,"Tray-only handoff did not preserve window visibility");
   int first=shell.RegisteredHotkey;SendMessage(shell.MessageWindow,0x312,new IntPtr(first),IntPtr.Zero);Application.DoEvents();
   Check(shell.WindowVisible,"Registered shortcut did not open the manager");
   shell.HideManager();Application.DoEvents();Check(!shell.WindowVisible,"Close did not retain tray residency");
   SendMessage(shell.MessageWindow,ManagerWindow.ShowMessage,IntPtr.Zero,IntPtr.Zero);Application.DoEvents();
   Check(shell.WindowVisible&&Application.OpenForms.OfType<MainForm>().Count()==1,"IPC activation created duplicate windows");
   Check(!Application.OpenForms.OfType<MainForm>().Single().TopMost,"Manager should only stay on top when explicitly pinned");
   var managerForm=Application.OpenForms.OfType<MainForm>().Single();
   Check(shell.BackgroundPresentation==ManagerPresentation.Background&&managerForm.ShowInTaskbar,
    "Visible manager would be hidden from the taskbar during background elevation");
   managerForm.WindowState=FormWindowState.Minimized;
   Check(shell.BackgroundPresentation==ManagerPresentation.Minimized,"Minimized manager would be hidden from the taskbar during elevation");
   managerForm.WindowState=FormWindowState.Maximized;
   Check(shell.BackgroundPresentation==ManagerPresentation.Maximized,"Maximized state was lost during elevation");
   managerForm.WindowState=FormWindowState.Normal;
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
  using(var reopened=new ManagerShell(new Store(root),ManagerPresentation.Tray)){Check(reopened.RegisteredHotkey!=0&&!reopened.WindowVisible,"Saved chord failed after reopening");}
  foreach(ManagerPresentation presentation in Enum.GetValues(typeof(ManagerPresentation)))
   Check(ManagerShell.PresentationFromArguments(ManagerShell.HandoffArguments(presentation).Split(' '))==presentation,
    "Elevation handoff arguments changed the requested presentation");
  using(var foreground=new Form()){
   foreground.Show();foreground.Activate();Application.DoEvents();
   var active=Form.ActiveForm;
   using(var reopened=new ManagerShell(new Store(root),ManagerPresentation.Background)){
    Application.DoEvents();
    var managerForm=Application.OpenForms.OfType<MainForm>().Single();
    Check(reopened.WindowVisible&&managerForm.ShowInTaskbar&&managerForm.WindowState==FormWindowState.Normal,
     "Elevated background startup did not show its taskbar window");
    Check(Form.ActiveForm==active,"Elevated background startup activated the manager");
    SendMessage(reopened.MessageWindow,ManagerWindow.ShowMessage,IntPtr.Zero,IntPtr.Zero);
    Application.DoEvents();
    Check(Form.ActiveForm==managerForm,"Manager could not be activated after a background handoff");
   }
  }
  using(var reopened=new ManagerShell(new Store(root),ManagerPresentation.Minimized)){
   Application.DoEvents();
   var managerForm=Application.OpenForms.OfType<MainForm>().Single();
   Check(reopened.WindowVisible&&managerForm.ShowInTaskbar&&managerForm.WindowState==FormWindowState.Minimized,
    "Elevated minimized startup discarded its taskbar window");
   reopened.ExitManager();
   reopened.Dispose();
  }
  using(var reopened=new ManagerShell(new Store(root),ManagerPresentation.Maximized)){
   Application.DoEvents();
   var managerForm=Application.OpenForms.OfType<MainForm>().Single();
   Check(reopened.WindowVisible&&managerForm.ShowInTaskbar&&managerForm.WindowState==FormWindowState.Maximized,
    "Elevated background startup did not restore the maximized taskbar window");
  }
  CheckDragOrder(Path.Combine(root,"drag-order"));
  File.WriteAllText(Path.Combine(root,"proof.txt"),"PASS default Insert; hidden tray startup; global shortcut activation; window reuse; close-to-tray; unchanged binding; conflict preservation; custom chord persistence; disabled shortcut; reopen and cleanup; elevation window-state handoff; background taskbar without activation; minimized taskbar; row-only hover repaint; floating drag preview; pointer tracking; drag insertion; edge scrolling; capture loss; order persistence");
  Console.WriteLine(File.ReadAllText(Path.Combine(root,"proof.txt")));return 0;
 }catch(Exception error){Directory.CreateDirectory(args[0]);File.WriteAllText(Path.Combine(args[0],"error.txt"),error.ToString());Console.Error.WriteLine(error);return 1;}}
}
