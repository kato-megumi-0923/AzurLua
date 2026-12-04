using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
namespace AzLua {
    public class MainForm : MonitorDpiForm {
        readonly Store store;
        public event EventHandler ManagerHotkeyRequested;
        internal void SetShellStatus(string text){Report(text);}
        internal bool PinTopMost{get;private set;}
        bool showingInBackground;
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool ShowWindow(IntPtr window,int command);
        protected override bool ShowWithoutActivation{get{return showingInBackground;}}
        internal void ShowInBackground(FormWindowState state){
            showingInBackground=true;
            try{
                if(state==FormWindowState.Maximized)WindowState=state;
                Show();
                if(state==FormWindowState.Minimized)ShowWindow(Handle,7); // SW_SHOWMINNOACTIVE
            }
            finally{showingInBackground=false;}
        }

        readonly ModListBox modList=new ModListBox();
        readonly BrandMark brandIcon=new BrandMark();
        readonly TextBox search=new TextBox(),detailDesc=new TextBox(),detailMeta=new TextBox();
        readonly Label status=new StatusLine(),session=new Label(),detailTitle=new Label(),detailSub=new Label();
        readonly PillBadge modeBadge=new PillBadge(),detailBadge=new PillBadge();
        SoftButton modeToggle,repairButton,pinButton,cfgBtn,reloadBtn,dirBtn,delBtn;
        readonly Timer timer=new Timer();
        readonly Dictionary<Timer,IDisposable> pending=new Dictionary<Timer,IDisposable>();
        internal bool HasPendingOperations{get{return pending.Count>0;}}
        List<Mod> mods=new List<Mod>();
        readonly HashSet<string> reloads=new HashSet<string>();

        public MainForm(Store value) {
            store=value;
            Text="AzurLua Mod Manager · "+BuildInfo.Display;
            Size=new Size(UiStyle.S(1060),UiStyle.S(690));
            MinimumSize=new Size(UiStyle.S(916),UiStyle.S(590));
            StartPosition=FormStartPosition.CenterScreen;
            BackColor=UiStyle.CanvasBg;
            ForeColor=UiStyle.TextMain;
            Font=new Font(UiStyle.FontFamily,9.5f);
            AutoScaleMode=AutoScaleMode.None;

            var root=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(UiStyle.S(28),UiStyle.S(16),UiStyle.S(28),UiStyle.S(12)),ColumnCount=1,RowCount=4,BackColor=UiStyle.CanvasBg};
            root.RowStyles.Add(new RowStyle(SizeType.Absolute,UiStyle.S(54)));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute,UiStyle.S(91)));
            root.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute,UiStyle.S(24)));
            Controls.Add(root);

            // 1. 顶部极简标题栏
            var header=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=new Padding(0),BackColor=UiStyle.CanvasBg};
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,60));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,40));
            var brand=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,Margin=new Padding(0),BackColor=UiStyle.CanvasBg};
            brandIcon.Size=new Size(UiStyle.S(34),UiStyle.S(34));brandIcon.Margin=new Padding(0,UiStyle.S(4),UiStyle.S(10),0);
            brand.Controls.Add(brandIcon);
            brand.Controls.Add(new Label{Text="AzurLua",Font=new Font(UiStyle.FontFamily,16f,FontStyle.Bold),ForeColor=UiStyle.TextMain,AutoSize=true,Margin=new Padding(0,UiStyle.S(6),UiStyle.S(10),0)});
            brand.Controls.Add(new Label{Text=BuildInfo.Display,Font=new Font(UiStyle.FontFamily,8.5f),ForeColor=UiStyle.TextMuted,AutoSize=true,Margin=new Padding(0,UiStyle.S(14),0,0)});
            header.Controls.Add(brand,0,0);

            var topActions=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,WrapContents=false,Margin=new Padding(0),Padding=new Padding(0,UiStyle.S(8),0,0),BackColor=UiStyle.CanvasBg};
            var settingsBtn=MakeSoftBtn("设置",OpenSettings,false);
            settingsBtn.FitWidth(72,22);
            settingsBtn.Margin=new Padding(0);
            pinButton=MakeSoftBtn("窗口置顶",ToggleTopMost,false);
            pinButton.Margin=new Padding(0,0,UiStyle.S(8),0);
            topActions.Controls.Add(settingsBtn);
            topActions.Controls.Add(pinButton);
            header.Controls.Add(topActions,1,0);
            root.Controls.Add(header,0,0);

            // 2. 运行状态与启动操作
            var runtimeSurface=UiStyle.Mix(UiStyle.Sidebar,UiStyle.AccentSoft,.37f);
            var heroCard=new CardPanel{Dock=DockStyle.Fill,FillColor=runtimeSurface,StrokeColor=Color.Empty,Margin=new Padding(0,UiStyle.S(2),0,UiStyle.S(12)),Padding=new Padding(UiStyle.S(16),UiStyle.S(8),UiStyle.S(16),UiStyle.S(8))};
            var heroGrid=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=new Padding(0),BackColor=runtimeSurface};
            heroGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
            heroGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));

            var heroLeft=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Margin=new Padding(0),BackColor=runtimeSurface};
            heroLeft.RowStyles.Add(new RowStyle(SizeType.Absolute,UiStyle.S(31)));
            heroLeft.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            modeBadge.Margin=new Padding(0,UiStyle.S(2),0,0);
            heroLeft.Controls.Add(modeBadge,0,0);
            session.Dock=DockStyle.Fill;session.Margin=new Padding(UiStyle.S(4),0,0,0);session.ForeColor=UiStyle.TextMuted;session.Font=new Font(UiStyle.FontFamily,8.8f);session.TextAlign=ContentAlignment.MiddleLeft;session.AutoEllipsis=true;session.BackColor=runtimeSurface;
            heroLeft.Controls.Add(session,0,1);
            heroGrid.Controls.Add(heroLeft,0,0);

            var heroRight=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,WrapContents=false,Margin=new Padding(0),Padding=new Padding(0,UiStyle.S(10),0,0),BackColor=runtimeSurface};
            var launchBtn=MakeSoftBtn("打开启动器",LaunchGame,true);
            launchBtn.FitWidth(104,26);
            launchBtn.Margin=new Padding(0);
            modeToggle=MakeSoftBtn("切为注入模式",ToggleInjectionMode,false);
            modeToggle.Margin=new Padding(0,0,UiStyle.S(10),0);
            modeToggle.Font=new Font(UiStyle.FontFamily,9.5f,FontStyle.Bold);
            repairButton=MakeSoftBtn("修复注入",RepairInjection,false);
            repairButton.Margin=new Padding(0,0,UiStyle.S(8),0);
            repairButton.FitWidth(80,20);
            heroRight.Controls.Add(launchBtn);
            heroRight.Controls.Add(modeToggle);
            heroRight.Controls.Add(repairButton);
            heroGrid.Controls.Add(heroRight,1,0);
            heroCard.Controls.Add(heroGrid);
            root.Controls.Add(heroCard,0,1);

            // 3. 主体双栏区域（左列表 + 右详情）
            var body=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=new Padding(0,0,0,UiStyle.S(8)),BackColor=UiStyle.CanvasBg};
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,59));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,41));

            // 3.1 左侧模组列表卡片
            var listCard=new CardPanel{Dock=DockStyle.Fill,Margin=new Padding(0,0,UiStyle.S(14),0),Padding=new Padding(UiStyle.S(16),UiStyle.S(12),UiStyle.S(16),UiStyle.S(12))};
            var listLayout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Margin=new Padding(0),BackColor=UiStyle.CardBg};
            listLayout.RowStyles.Add(new RowStyle(SizeType.Absolute,UiStyle.S(36)));
            listLayout.RowStyles.Add(new RowStyle(SizeType.Absolute,UiStyle.S(47)));
            listLayout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            listLayout.Controls.Add(new Label{Text="模组",Font=new Font(UiStyle.FontFamily,15f,FontStyle.Bold),
                ForeColor=UiStyle.TextMain,Dock=DockStyle.Fill,Margin=new Padding(0)},0,0);

            var listBar=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,BackColor=UiStyle.CardBg};
            listBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            listBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            var searchWrap=new SearchField(search,"搜索模组"){Dock=DockStyle.Fill,BackColor=UiStyle.CardBg,Margin=new Padding(0,0,UiStyle.S(10),UiStyle.S(8))};
            search.TextChanged+=(s,e)=>Render();
            listBar.Controls.Add(searchWrap,0,0);

            var listBtns=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,AutoSize=true,Margin=new Padding(0,UiStyle.S(2),0,0),BackColor=UiStyle.CardBg};
            var bCatalog=MakeSoftBtn("获取模组",()=>{using(var catalog=new CatalogForm(new Store(store.Root)))catalog.ShowDialog(this);RefreshMods();},false);bCatalog.Height=UiStyle.S(34);bCatalog.FitWidth(80,18);bCatalog.Margin=new Padding(0,0,UiStyle.S(6),0);
            var bImport=MakeSoftBtn("导入 ZIP",Import,false);bImport.Height=UiStyle.S(34);bImport.FitWidth(76,18);bImport.Margin=new Padding(0,0,UiStyle.S(6),0);
            var bRefresh=MakeSoftBtn("刷新",RefreshMods,false);bRefresh.Height=UiStyle.S(34);bRefresh.FitWidth(56,16);bRefresh.Margin=new Padding(0);
            listBtns.Controls.Add(bCatalog);listBtns.Controls.Add(bImport);listBtns.Controls.Add(bRefresh);
            listBar.Controls.Add(listBtns,1,0);
            listLayout.Controls.Add(listBar,0,1);

            modList.Dock=DockStyle.Fill;
            modList.ModToggled+=(mod,next)=>ToggleMod(mod,next);
            modList.ModMoved+=(from,to)=>Guard(()=>MoveMod(from,to));
            modList.SelectedIndexChanged+=(s,e)=>ShowDetail();
            modList.DoubleClick+=(s,e)=>{if(CurrentMod()!=null)Guard(Configure);};
            listLayout.Controls.Add(modList,0,2);
            listCard.Controls.Add(listLayout);
            body.Controls.Add(listCard,0,0);

            // 3.2 右侧详情与操作卡片
            var detailCard=new CardPanel{Dock=DockStyle.Fill,Margin=new Padding(0),Padding=new Padding(UiStyle.S(16),UiStyle.S(16),UiStyle.S(16),UiStyle.S(12))};
            var detailLayout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=5,BackColor=UiStyle.CardBg};
            detailLayout.RowStyles.Add(new RowStyle(SizeType.Absolute,UiStyle.S(32)));
            detailLayout.RowStyles.Add(new RowStyle(SizeType.Absolute,UiStyle.S(32)));
            detailLayout.RowStyles.Add(new RowStyle(SizeType.Percent,42));
            detailLayout.RowStyles.Add(new RowStyle(SizeType.Percent,58));
            detailLayout.RowStyles.Add(new RowStyle(SizeType.Absolute,UiStyle.S(46)));

            detailTitle.Dock=DockStyle.Fill;detailTitle.Font=new Font(UiStyle.FontFamily,14f,FontStyle.Bold);detailTitle.ForeColor=UiStyle.TextMain;detailTitle.AutoEllipsis=true;detailTitle.BackColor=UiStyle.CardBg;
            detailLayout.Controls.Add(detailTitle,0,0);

            var subBar=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,BackColor=UiStyle.CardBg,Margin=new Padding(0,UiStyle.S(2),0,0)};
            detailBadge.Height=UiStyle.S(24);detailBadge.Margin=new Padding(0,0,UiStyle.S(8),0);
            detailSub.AutoSize=true;detailSub.ForeColor=UiStyle.TextMuted;detailSub.Font=new Font(UiStyle.FontFamily,8.5f);detailSub.Margin=new Padding(0,UiStyle.S(4),0,0);detailSub.BackColor=UiStyle.CardBg;
            subBar.Controls.Add(detailBadge);subBar.Controls.Add(detailSub);
            detailLayout.Controls.Add(subBar,0,1);

            detailDesc.Dock=DockStyle.Fill;detailDesc.Multiline=true;detailDesc.ReadOnly=true;detailDesc.WordWrap=true;detailDesc.BorderStyle=BorderStyle.None;detailDesc.BackColor=UiStyle.CardBg;detailDesc.ForeColor=UiStyle.TextSub;detailDesc.ScrollBars=ScrollBars.Vertical;detailDesc.Margin=new Padding(0,UiStyle.S(10),0,UiStyle.S(8));detailDesc.Font=new Font(UiStyle.FontFamily,9.5f);
            UiStyle.ThemeScrollbars(detailDesc);detailLayout.Controls.Add(detailDesc,0,2);
            detailDesc.TextChanged+=(s,e)=>FitReaderScrollBar(detailDesc);
            detailDesc.SizeChanged+=(s,e)=>FitReaderScrollBar(detailDesc);

            var metaWrap=new CardPanel{Dock=DockStyle.Fill,Radius=UiStyle.RowRadius,FillColor=UiStyle.Sidebar,StrokeColor=Color.Empty,BackColor=UiStyle.CardBg,Padding=new Padding(UiStyle.S(12),UiStyle.S(10),UiStyle.S(8),UiStyle.S(10)),Margin=new Padding(0,0,0,UiStyle.S(10))};
            detailMeta.Dock=DockStyle.Fill;detailMeta.Multiline=true;detailMeta.ReadOnly=true;detailMeta.WordWrap=true;detailMeta.ScrollBars=ScrollBars.Vertical;detailMeta.BorderStyle=BorderStyle.None;detailMeta.BackColor=UiStyle.Sidebar;detailMeta.ForeColor=UiStyle.TextMuted;detailMeta.Font=new Font(UiStyle.FontFamily,8.5f);
            UiStyle.ThemeScrollbars(detailMeta);
            detailMeta.TextChanged+=(s,e)=>FitReaderScrollBar(detailMeta);
            detailMeta.SizeChanged+=(s,e)=>FitReaderScrollBar(detailMeta);
            detailMeta.DoubleClick+=(s,e)=>{if(!String.IsNullOrWhiteSpace(detailMeta.Text))SoftMessageBox.Show(this,detailMeta.Text,detailTitle.Text+" · 运行回执");};
            metaWrap.Controls.Add(detailMeta);
            detailLayout.Controls.Add(metaWrap,0,3);

            var detailActions=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,BackColor=UiStyle.CardBg,Padding=new Padding(0,UiStyle.S(4),0,0)};
            cfgBtn=MakeSoftBtn("模组配置",Configure,true);cfgBtn.FitWidth(82,20);cfgBtn.Margin=new Padding(0,0,UiStyle.S(6),0);
            reloadBtn=MakeSoftBtn("重载",Reload,false);reloadBtn.FitWidth(55,18);reloadBtn.Margin=new Padding(0,0,UiStyle.S(6),0);
            dirBtn=MakeSoftBtn("模组目录",()=>Open(store.ModsPath),false);dirBtn.FitWidth(76,16);dirBtn.Margin=new Padding(0,0,UiStyle.S(6),0);
            delBtn=MakeSoftBtn("删除",DeleteCurrentMod,false);delBtn.ApplyPalette(Color.Transparent,UiStyle.RedSoft,UiStyle.RedText,false,Color.Empty);delBtn.FitWidth(53,18);delBtn.Margin=new Padding(0);
            detailActions.Controls.Add(cfgBtn);detailActions.Controls.Add(reloadBtn);detailActions.Controls.Add(dirBtn);detailActions.Controls.Add(delBtn);
            detailLayout.Controls.Add(detailActions,0,4);

            detailCard.Controls.Add(detailLayout);
            body.Controls.Add(detailCard,1,0);
            root.Controls.Add(body,0,2);

            // 4. 底部极简反馈栏
            status.Dock=DockStyle.Fill;status.ForeColor=UiStyle.TextMuted;status.Font=new Font(UiStyle.FontFamily,8.5f);status.AutoEllipsis=true;status.TextAlign=ContentAlignment.MiddleLeft;status.BackColor=UiStyle.CanvasBg;
            root.Controls.Add(status,0,3);

            EnsureProxyStash();ApplyAppIcon();UpdateInjectionModeUi();UpdatePinUi();
            timer.Interval=1000;timer.Tick+=(s,e)=>UpdateLive();
            Shown+=(s,e)=>{RefreshMods();if(modList.Items.Count>0)modList.SelectedIndex=0;ShowDetail();timer.Start();};
        }

        void StartPending(Timer poll,IDisposable resource=null){
            pending.Add(poll,resource);
            poll.Start();
        }
        void StopPending(Timer poll){
            IDisposable resource;
            if(!pending.TryGetValue(poll,out resource))return;
            pending.Remove(poll);poll.Dispose();
            if(resource!=null)resource.Dispose();
        }
        protected override void Dispose(bool disposing){
            if(disposing){
                timer.Dispose();
                foreach(var poll in pending.Keys.ToArray())StopPending(poll);
            }
            base.Dispose(disposing);
        }

        SoftButton MakeSoftBtn(string title,Action action,bool primary){
            var b=new SoftButton{Text=title,Height=UiStyle.S(34)};
            if(primary)b.UsePrimary();
            else b.UseSecondary();
            b.Click+=(s,e)=>Guard(action);
            return b;
        }

        // 同一个控件一帧内只排一次队：既防抖，也保证回调执行时用的是最新的文本和尺寸，
        // 不会出现"先排了设 None、后算出要 Vertical 却被提前返回挡住"的过时覆盖。
        readonly HashSet<TextBox> fittingReaders=new HashSet<TextBox>();
        void FitReaderScrollBar(TextBox reader){
            if(reader.IsDisposed||!reader.IsHandleCreated||!fittingReaders.Add(reader))return;
            try{ reader.BeginInvoke(new Action(()=>{
                try{
                    if(reader.IsDisposed||!reader.IsHandleCreated||reader.Width<=0||reader.Height<=0)return;
                    // 滚动条会占用宽度：按"最终会用的宽度"来量，否则加/去滚动条会让换行数来回变化。
                    int reserved=reader.ScrollBars==ScrollBars.Vertical?SystemInformation.VerticalScrollBarWidth:0;
                    var available=new Size(Math.Max(1,reader.Width-reserved-6),int.MaxValue);
                    var measured=TextRenderer.MeasureText(reader.Text,reader.Font,available,
                        TextFormatFlags.WordBreak|TextFormatFlags.TextBoxControl|TextFormatFlags.NoPrefix);
                    var wanted=measured.Height>reader.Height-4?ScrollBars.Vertical:ScrollBars.None;
                    if(reader.ScrollBars==wanted)return;
                    // ScrollBars 的 setter 会重建窗口句柄，只能在这里（消息循环里）改，不能在 SizeChanged 里同步改。
                    reader.ScrollBars=wanted;
                }
                finally{fittingReaders.Remove(reader);}
            })); }
            catch(InvalidOperationException){ fittingReaders.Remove(reader); }   // 句柄刚好被销毁（ObjectDisposedException 也是它的子类）
        }

        void LaunchGame(){
            store.ReloadSettings();
            string dir=GetGameDir();
            bool hasDll=!String.IsNullOrEmpty(dir)&&File.Exists(Path.Combine(dir,"xinput1_4.dll"));
            bool hasIni=!String.IsNullOrEmpty(dir)&&File.Exists(Path.Combine(dir,"azurlua-bootstrap.ini"));
            if(!hasDll||!hasIni){
                string tip="当前处于纯净模式，无法通过管理器直接打开启动器。如需加载 Mod，请先点击「切为注入模式」后再打开启动器。";
                Report(tip);
                SoftMessageBox.Show(this,tip,"请先切换为注入模式",SoftMessageKind.Warning);
                return;
            }
            if(!File.Exists((store.Config.Launcher??"").Trim())){
                using(var picker=new OpenFileDialog{Title="选择启动器 EXE",Filter="启动器|*.exe",CheckFileExists=true}){
                    if(picker.ShowDialog(this)!=DialogResult.OK)return;
                    store.UpdateSettings(settings=>settings.Launcher=picker.FileName);
                }
            }
            store.Launch();
            Report("已打开启动器；请从启动器进入游戏。");
        }

        void RunPrelaunchCheck(){
            string dir=GetGameDir();
            if(!String.IsNullOrEmpty(dir)&&Directory.Exists(dir)){
                bool hasDll=File.Exists(Path.Combine(dir,"xinput1_4.dll"));
                bool hasIni=File.Exists(Path.Combine(dir,"azurlua-bootstrap.ini"));
                string stash=ProxyStashDir();
                bool hasStash=File.Exists(Path.Combine(stash,"xinput1_4.dll"));
                if(!hasDll&&!hasIni&&hasStash){
                    string tip="当前处于纯净模式，游戏目录未放入代理文件。如需使用 Mod，请先点击「切为注入模式」后再自检或启动游戏。";
                    Report(tip);
                    SoftMessageBox.Show(this,tip,"启动前自检",SoftMessageKind.Info);
                    return;
                }
            }
            string result=store.Check(true);
            Report(result);
            SoftMessageBox.Show(this,result,"启动前自检",SoftMessageKind.Success);
        }

        void ApplyAppIcon(){
            var ic=AppIconBank.GetIcon();
            if(ic!=null)Icon=ic;
        }

        void OpenSettings(){
            store.ReloadSettings();
            string originalGame=store.Config.Game,originalLauncher=store.Config.Launcher;
            using(var dlg=new SettingsDialog(
                store.Config.Game,store.Config.Launcher,
                ()=>Guard(RunPrelaunchCheck),
                ()=>{if(ManagerHotkeyRequested!=null)ManagerHotkeyRequested(this,EventArgs.Empty);},
                ()=>Guard(()=>Process.Start(new ProcessStartInfo(Path.Combine(store.Root,"AzurLuaLauncherSetup.exe"),"--configure "+Store.QuoteArgument(store.Root)){UseShellExecute=true,WorkingDirectory=store.Root})),
                ()=>Open(Path.Combine(store.Root,"logs")),
                ()=>Guard(()=>{string exe=Path.Combine(store.Root,"Uninstall.exe");if(!File.Exists(exe))throw new Exception("请先使用新版安装包更新，以添加卸载入口。");Process.Start(new ProcessStartInfo(exe){UseShellExecute=true,WorkingDirectory=store.Root});Application.Exit();})
            )){
                if(dlg.ShowDialog(this)==DialogResult.OK){
                    store.UpdateSettings(settings=>{
                        if(dlg.GamePath!=(originalGame??"").Trim())settings.Game=dlg.GamePath;
                        if(dlg.LauncherPath!=(originalLauncher??"").Trim())settings.Launcher=dlg.LauncherPath;
                    });
                    EnsureProxyStash();
                    UpdateInjectionModeUi();
                    Report("设置已保存。");
                }
            }
        }

        void ToggleTopMost(){PinTopMost=!PinTopMost;TopMost=PinTopMost;UpdatePinUi();Report(PinTopMost?"已开启窗口置顶（始终保持在最前）。":"已取消窗口置顶。");}
        void UpdatePinUi(){
            if(pinButton==null)return;
            pinButton.Text=PinTopMost?"★ 已置顶":"窗口置顶";
            pinButton.Font=new Font(UiStyle.FontFamily,9.5f,PinTopMost?FontStyle.Bold:FontStyle.Regular);
            if(PinTopMost)pinButton.UsePrimary();
            else pinButton.UseSecondary();
            pinButton.FitWidth(84,22);
        }

        void Guard(Action action){try{action();}catch(Exception e){Diag.Log("Guard caught: "+e);Report(e.Message);SoftMessageBox.Show(this,e.Message,"AzurLua Mod Manager",SoftMessageKind.Warning);}}
        void Report(string text){status.Text=text;}
        static void Open(string path){Directory.CreateDirectory(path);Process.Start(new ProcessStartInfo("explorer.exe","\""+path+"\""){UseShellExecute=true});}
        Mod CurrentMod(){var row=modList.SelectedItem as ModRowItem;return row==null?null:row.Mod;}
        Mod Selected(){var m=CurrentMod();if(m==null)throw new Exception("请先选择一个模组。");return m;}

        void RefreshMods(){
            store.ReloadSettings();
            var errors=new List<string>();
            mods=store.Scan(errors);
            Render();
            Report(errors.Count>0?String.Join("；",errors):mods.Count==0?"尚无模组。点击“导入 ZIP”或“获取模组”添加。":"共发现 "+mods.Count+" 个 Lua 模组 · 拖动或 Ctrl+↑/↓ 可调整顺序。");
            UpdateLive();
        }

        void Render(string selectedId=null){
            Diag.Log("Render start items="+modList.Items.Count+" mods="+mods.Count);
            var prev=CurrentMod();
            string prevId=selectedId??(prev==null?null:prev.Id);
            modList.CancelDrag();
            modList.ResetRowHover();
            modList.AllowReorder=String.IsNullOrEmpty(search.Text);
            modList.BeginUpdate();
            try{
                modList.Items.Clear();
                foreach(var mod in mods.Where(x=>(x.Name+" "+x.Id).IndexOf(search.Text,StringComparison.OrdinalIgnoreCase)>=0)){
                    var s=live==null||live.mods==null?null:live.mods.FirstOrDefault(x=>x.id==mod.Id);
                    modList.Items.Add(new ModRowItem{Mod=mod,RawState=s==null?null:s.state,StatusText=s==null?(mod.Enabled?"等待运行时":"未启用"):State(s.state)});
                }
                if(prevId!=null){
                    for(int i=0;i<modList.Items.Count;i++){
                        var r=(ModRowItem)modList.Items[i];
                        if(r.Mod.Id==prevId){modList.SelectedIndex=i;break;}
                    }
                }
                if(modList.SelectedIndex<0&&modList.Items.Count>0)modList.SelectedIndex=0;
            }finally{modList.EndUpdate();}
            Diag.Log("Render end items="+modList.Items.Count);
            ShowDetail();
        }

        void MoveMod(int from,int to){
            if(!modList.AllowReorder||from<0||to<0||from>=mods.Count||to>=mods.Count||from==to)return;
            var reordered=new List<Mod>(mods);
            var item=reordered[from];
            reordered.RemoveAt(from);
            reordered.Insert(to,item);
            store.SaveModOrder(reordered.Select(x=>x.Id));
            mods=reordered;
            Render(item.Id);
            Report("已保存模组顺序："+(to+1)+" / "+mods.Count+"。");
        }

        void ToggleMod(Mod mod,bool enabled){
            try{
                if(reloads.Contains(mod.Id))throw new Exception("正在等待此模组的停止回执。");
                store.SetEnabled(mod,enabled,mods);
                Report((enabled?"已启用：":"已停用：")+mod.Name);
                Render();
            }catch(Exception error){Report(error.Message);modList.Invalidate();}
        }

        static string State(string state){switch(state){case "syncing":return "同步战斗数据";case "recovering":return "保持试用角色";case "waiting_hero":return "等待对应角色";case "waiting_world":return "等待大世界";case "preparing":return "准备试用数据";case "creating":return "创建角色实体";case "switching":return "切换主控";case "restoring":return "还原队伍";case "running":return "运行中";case "disabled":return "已停用";case "needs_adapter":return "待完成角色适配";case "discovering":return "检查接口";case "blocked":return "依赖未就绪";case "failed":return "运行失败";case "starting":return "正在启动";case "stop_failed":return "还原失败，仍驻留";case "active":return "已生效";case "ready":return "就绪";default:return state;}}
        bool autoLauncherBusy,autoLauncherFailed;DateTime nextAutoLauncher;
        bool OwnAutoPending(string path){try{if(!File.Exists(path)||(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return false;var state=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string,string>>(File.ReadAllText(path));return state.ContainsKey("product")&&state["product"]=="AzurLua.AutoLauncher"&&state.ContainsKey("launcher")&&String.Equals(Path.GetFullPath(state["launcher"]),Path.GetFullPath(store.Config.Launcher),StringComparison.OrdinalIgnoreCase);}catch{return false;}}
        void TryAutoLauncher(){
            if(autoLauncherBusy||autoLauncherFailed||DateTime.UtcNow<nextAutoLauncher)return;nextAutoLauncher=DateTime.UtcNow.AddSeconds(10);
            string pending=Path.Combine(store.Root,"launcher","auto-pending.json"),helper=Path.Combine(store.Root,"AzurLuaLauncherSetup.exe");
            if(!OwnAutoPending(pending)||!File.Exists(helper)||!File.Exists(store.Config.Launcher))return;
            try{
                autoLauncherBusy=true;var child=Process.Start(new ProcessStartInfo(helper,"--install "+Store.QuoteArgument(store.Root)+" "+Store.QuoteArgument(store.Config.Launcher)){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true});var poll=new Timer{Interval=200};
                poll.Tick+=(s,e)=>{if(!child.HasExited)return;int code;string error;
                    try{code=child.ExitCode;error=child.StandardError.ReadToEnd();}
                    finally{StopPending(poll);autoLauncherBusy=false;}
                    if(code==0){try{if(OwnAutoPending(pending))File.Delete(pending);}catch(Exception cleanup){autoLauncherFailed=true;Report(cleanup.Message);return;}Report("已自动接入官方启动器；重新打开启动器即可。");}
                    else if(code==2)Report("等待官方启动器完全退出后自动接入。");
                    else{autoLauncherFailed=true;Report("自动接入暂未完成："+error+" 可在设置中重试接入启动器。");}};
                StartPending(poll,child);
            }catch(Exception error){autoLauncherBusy=false;autoLauncherFailed=true;Report("自动接入暂未完成："+error.Message);}
        }

        RuntimeStatus live;
        string GetGameExePath(){return (store.Config.Game??"").Trim();}
        string GetGameDir(){string p=GetGameExePath();return String.IsNullOrEmpty(p)?null:Path.GetDirectoryName(p);}
        string ProxyStashDir(){return Path.Combine(store.Root,"proxy_stash");}
        void EnsureProxyStash(){
            try{
                string dir=GetGameDir();if(String.IsNullOrEmpty(dir)||!Directory.Exists(dir))return;
                string stash=ProxyStashDir(),src=Path.Combine(dir,"xinput1_4.dll"),dst=Path.Combine(stash,"xinput1_4.dll");
                if(!File.Exists(dst)&&Store.IsKnownProxy(src)){
                    Directory.CreateDirectory(stash);
                    File.Copy(src,dst,false);
                }
            }catch{}
        }

        string injectionDisplay;
        void UpdateInjectionModeUi(){
            if(modeToggle==null)return;
            string dir=GetGameDir();
            if(String.IsNullOrEmpty(dir)||!Directory.Exists(dir)){
                if(injectionDisplay=="missing")return;
                injectionDisplay="missing";
                repairButton.Enabled=false;
                modeBadge.SetPill("● 未配置游戏目录",UiStyle.GraySoft,UiStyle.TextMuted);
                modeToggle.Text="配置游戏路径";modeToggle.ApplyPalette(UiStyle.GraySoft,UiStyle.Border,UiStyle.TextMuted,false,Color.Empty);modeToggle.FitWidth(116,24);
                return;
            }
            bool hasDll=File.Exists(Path.Combine(dir,"xinput1_4.dll"));
            bool hasIni=File.Exists(Path.Combine(dir,"azurlua-bootstrap.ini"));
            bool running=store.GameRunning();
            string display=hasDll.ToString()+hasIni+running;
            if(display==injectionDisplay)return;
            injectionDisplay=display;
            repairButton.Enabled=(hasDll||hasIni)&&!running;
            if(!hasDll&&!hasIni){
                modeBadge.SetPill("● 纯净模式 · 游戏目录无代理",UiStyle.GreenSoft,UiStyle.GreenText);
                modeToggle.Text=running?"切为注入模式（运行中）":"切为注入模式";
                if(running)modeToggle.ApplyPalette(UiStyle.GraySoft,UiStyle.GraySoft,UiStyle.TextMuted,true,UiStyle.Border);
                else modeToggle.ApplyPalette(UiStyle.AmberSoft,UiStyle.Mix(UiStyle.AmberSoft,UiStyle.AmberText,.16f),UiStyle.AmberText,false,Color.Empty);
            }else if(hasDll&&hasIni){
                modeBadge.SetPill("● 注入模式 · 已放入游戏目录",UiStyle.AmberSoft,UiStyle.AmberText);
                modeToggle.Text=running?"切为纯净模式（运行中）":"切为纯净模式";
                if(running)modeToggle.ApplyPalette(UiStyle.GraySoft,UiStyle.GraySoft,UiStyle.TextMuted,true,UiStyle.Border);
                else modeToggle.ApplyPalette(UiStyle.GreenSoft,UiStyle.Mix(UiStyle.GreenSoft,UiStyle.GreenText,.16f),UiStyle.GreenText,false,Color.Empty);
            }else{
                modeBadge.SetPill("● 代理文件不完整",UiStyle.RedSoft,UiStyle.RedText);
                modeToggle.Text="清理恢复纯净";
                modeToggle.ApplyPalette(UiStyle.RedSoft,UiStyle.Mix(UiStyle.RedSoft,UiStyle.RedText,.18f),UiStyle.RedText,false,Color.Empty);
            }
            modeToggle.FitWidth(118,26);
        }

        void RepairInjection(){
            string result=store.RepairInjection();
            UpdateInjectionModeUi();
            Report(result.Split(new[]{Environment.NewLine},StringSplitOptions.None)[0]);
            SoftMessageBox.Show(this,result,"修复注入",SoftMessageKind.Success);
        }

        void ToggleInjectionMode(){
            string dir=GetGameDir();
            if(String.IsNullOrEmpty(dir)||!Directory.Exists(dir)){OpenSettings();return;}
            if(store.GameRunning())throw new Exception("检测到游戏正在运行，请先退出游戏后再切换纯净 / 注入模式。");
            string dllPath=Path.Combine(dir,"xinput1_4.dll"),iniPath=Path.Combine(dir,"azurlua-bootstrap.ini");
            bool hasDll=File.Exists(dllPath),hasIni=File.Exists(iniPath);
            if(!hasDll&&!hasIni){
                string stash=ProxyStashDir();
                string sDll=Path.Combine(stash,"xinput1_4.dll");
                if(!File.Exists(sDll))throw new Exception("未找到代理 DLL 文件，请检查目录："+stash);
                if(!Store.IsKnownProxy(sDll))throw new Exception("暂存的 xinput1_4.dll 未通过 AzurLua 代理校验。");
                File.Copy(sDll,dllPath,false);
                try{store.WriteBootstrap(iniPath,false);}
                catch{File.Delete(dllPath);throw;}
                UpdateInjectionModeUi();
                Report("已切换为注入模式：代理与引导配置已自动写入游戏目录，下次启动游戏生效。");
            }else{
                if(hasDll&&!Store.IsKnownProxy(dllPath)){
                    if(!hasIni||!Store.IsAzurLuaBootstrap(iniPath))
                        throw new Exception("无法确认现有 xinput1_4.dll 属于 AzurLua，已保留原文件。");
                    const string message="现有代理未通过校验。修复会把原 DLL 备份到游戏目录，再使用经过校验的备用代理。";
                    if(SoftMessageBox.Confirm(this,message,"修复 AzurLua 注入","修复注入",false))RepairInjection();
                    return;
                }
                if(hasIni&&!Store.IsAzurLuaBootstrap(iniPath))throw new Exception("无法确认现有引导配置属于 AzurLua，已保留原文件。");
                EnsureProxyStash();
                if(hasDll&&!Store.IsKnownProxy(Path.Combine(ProxyStashDir(),"xinput1_4.dll")))throw new Exception("未能备份 AzurLua 代理，已保留原文件。");
                if(File.Exists(dllPath))File.Delete(dllPath);
                if(File.Exists(iniPath))File.Delete(iniPath);
                if(File.Exists(dllPath)||File.Exists(iniPath))throw new Exception("移除游戏目录代理文件失败，请确认游戏已完全退出。");
                UpdateInjectionModeUi();
                Report("已切换为纯净模式：已从游戏目录移除代理文件，启动游戏无第三方 DLL。");
            }
        }

        void UpdateLive(){
            TryAutoLauncher();
            UpdateInjectionModeUi();
            live=store.LiveStatus();
            session.Text=live==null?"Lua 运行时未连接 · 进游戏后自动同步运行状态":"游戏 PID "+live.pid+" · Unity 主线程 "+live.main_thread+" · Lua "+live.runtime;
            bool changed=false;
            for(int i=0;i<modList.Items.Count;i++){
                var row=(ModRowItem)modList.Items[i];
                var s=live==null||live.mods==null?null:live.mods.FirstOrDefault(x=>x.id==row.Mod.Id);
                string nextRaw=s==null?null:s.state;
                string nextText=s==null?(row.Mod.Enabled?"等待运行时":"未启用"):State(s.state);
                if(row.RawState!=nextRaw||row.StatusText!=nextText){row.RawState=nextRaw;row.StatusText=nextText;changed=true;}
            }
            if(changed)modList.Invalidate();
            ShowDetail();
        }

        void ShowDetail(){
            var mod=CurrentMod();
            if(mod==null){
                detailTitle.Text="未选择模组";
                detailBadge.SetPill("空状态",UiStyle.GraySoft,UiStyle.TextMuted);
                detailSub.Text="";
                detailDesc.Text="在左侧点击任意模组即可查看说明与运行回执，点击左侧圆角复选框可快速启停。";
                detailMeta.Text="提示：点击右上角「设置」可调整游戏路径、快捷键或执行自检与卸载。";
                cfgBtn.Enabled=reloadBtn.Enabled=delBtn.Enabled=false;
                return;
            }
            cfgBtn.Enabled=delBtn.Enabled=true;reloadBtn.Enabled=mod.Enabled;
            var s=live==null||live.mods==null?null:live.mods.FirstOrDefault(x=>x.id==mod.Id);
            detailTitle.Text=mod.Name;
            detailSub.Text="v"+mod.Version+"  ·  "+mod.Id;
            string stText=s==null?(mod.Enabled?"等待运行时":"未启用"):State(s.state);
            if(s!=null&&(s.state=="active"||s.state=="ready"||s.state=="running"))detailBadge.SetPill(stText,UiStyle.GreenSoft,UiStyle.GreenText);
            else if(s!=null&&(s.state=="failed"||s.state=="stop_failed"||s.state=="blocked"))detailBadge.SetPill(stText,UiStyle.RedSoft,UiStyle.RedText);
            else detailBadge.SetPill(stText,UiStyle.GraySoft,UiStyle.TextMuted);
            string nextDesc=String.IsNullOrWhiteSpace(mod.Description)?"暂无模组描述。":mod.Description;
            if(detailDesc.Text!=nextDesc)detailDesc.Text=nextDesc;
            string deps=mod.Depends==null||mod.Depends.Length==0?"无":String.Join(", ",mod.Depends);
            string receipt=s==null?"尚无当前会话回执":State(s.state)+(String.IsNullOrEmpty(s.message)?"":"："+s.message);
            string stateDir=Path.Combine(store.Root,"state",mod.Id);
            string stateLine=(Directory.Exists(stateDir)||mod.Id=="home.inventory")?(Environment.NewLine+"导出目录："+stateDir):"";
            string nextMeta="入口脚本："+mod.Entry+Environment.NewLine+"模组依赖："+deps+stateLine+Environment.NewLine+"运行回执："+receipt;
            if(detailMeta.Text!=nextMeta)detailMeta.Text=nextMeta;
        }

        void Import(){
            using(var d=new OpenFileDialog{Filter="Lua 模组包|*.zip",CheckFileExists=true}){
                if(d.ShowDialog(this)!=DialogResult.OK)return;
                string backup;
                var mod=store.Import(d.FileName,out backup);
                RefreshMods();
                if(backup==null)Report("已导入 "+mod.Name+"，当前关闭，可勾选启用。");
                else{
                    string message="已修复 "+mod.Name+"。旧文件备份："+backup;
                    Report(message);
                    SoftMessageBox.Show(this,message,"修复模组",SoftMessageKind.Success);
                }
            }
        }
        void DeleteCurrentMod(){
            var mod=Selected();
            string tip="确定要删除模组「"+mod.Name+"」("+mod.Id+") 吗？\n\n将移除其模组目录与配置（保留 state 导出数据）。";
            if(!SoftMessageBox.Confirm(this,tip,"删除模组","确认删除",true))return;
            store.DeleteMod(mod,mods);
            RefreshMods();
            Report("已删除模组："+mod.Name);
        }
        void Reload(){
            var mod=Selected();if(!mod.Enabled)throw new Exception("请先启用模组。");if(reloads.Contains(mod.Id))throw new Exception("此模组正在重载。");
            if(mods.Any(x=>x.Enabled&&x.Depends.Contains(mod.Id)))throw new Exception("请先停用依赖此模块的模组。");
            bool connected=store.LiveStatus()!=null;store.SetEnabled(mod,false,mods);Render();
            if(!connected){store.SetEnabled(mod,true,mods);Render();Report("Lua 文件将在下次启动读取。");return;}
            reloads.Add(mod.Id);var wait=new Timer{Interval=200};DateTime deadline=DateTime.UtcNow.AddSeconds(10);
            wait.Tick+=(s,e)=>{
                try{
                    var snapshot=store.LiveStatus();var receipt=snapshot==null||snapshot.mods==null?null:snapshot.mods.FirstOrDefault(x=>x.id==mod.Id);
                    if(receipt!=null&&receipt.state=="disabled"){
                        StopPending(wait);reloads.Remove(mod.Id);store.SetEnabled(mod,true,mods);Render();Report("已收到停止回执，正在重新加载 "+mod.Name+"。");
                    }else if((receipt!=null&&receipt.state=="stop_failed")||DateTime.UtcNow>=deadline){
                        StopPending(wait);reloads.Remove(mod.Id);Report("未能确认停止，未重新加载："+(receipt==null?"运行时未连接":receipt.message));
                    }
                }catch(Exception error){StopPending(wait);reloads.Remove(mod.Id);Report(error.Message);}
            };
            StartPending(wait);Report("正在等待停止回执，再重新读取脚本。");
        }
        void Configure(){ConfigureMod(Selected());}
        public void ConfigureMod(Mod mod){var declared=ModUi.Load(mod);if(declared!=null){using(var dialog=new ModUiForm(store,mod,declared))dialog.ShowDialog(this);return;}if(mod.Id=="vehicle.local"){using(var vehicle=new VehicleForm(store,mod))vehicle.ShowDialog(this);return;}if(mod.Id=="camera.firstperson"){using(var camera=new FirstPersonForm(store,mod))camera.ShowDialog(this);return;}if(mod.Id=="uid.display"){using(var uid=new UidForm(store,mod))uid.ShowDialog(this);return;}if(mod.Id=="trial.party"){using(var trial=new TrialForm(store,mod))trial.ShowDialog(this);return;}if(mod.Id=="wardrobe.local"){using(var wardrobe=new WardrobeForm(store,mod))wardrobe.ShowDialog(this);return;}using(var dialog=new ThemedDialog{Text=mod.Name+" · 配置",Size=new Size(660,460),StartPosition=FormStartPosition.CenterParent,Font=Font}){
            var grid=new DataGridView{Dock=DockStyle.Fill,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,AllowUserToAddRows=true};grid.Columns.Add("key","配置键");grid.Columns.Add("value","值");foreach(var p in store.ReadOptions(mod))grid.Rows.Add(p.Key,p.Value);
            var save=new Button{Text="保存配置",Dock=DockStyle.Bottom,Height=40};save.Click+=(s,e)=>Guard(()=>{var values=new Dictionary<string,string>();foreach(DataGridViewRow row in grid.Rows){if(row.IsNewRow)continue;string key=Convert.ToString(row.Cells[0].Value).Trim();if(key.Length==0)continue;if(values.ContainsKey(key))throw new Exception("配置键重复："+key);values.Add(key,Convert.ToString(row.Cells[1].Value));}store.SaveOptions(mod,values);dialog.DialogResult=DialogResult.OK;dialog.Close();Report("配置已保存；模块在下次配置检查时读取。");});dialog.PrimaryAction=save;dialog.Controls.Add(grid);dialog.Controls.Add(save);dialog.ShowDialog(this);
        }}
    }
    public class FirstPersonForm : ThemedDialog {
        readonly Store store;readonly Mod mod;readonly NumericUpDown fov=new NumericUpDown(),height=new NumericUpDown(),forward=new NumericUpDown();readonly CheckBox stable=new CheckBox();readonly TextBox shortcut=new TextBox();readonly Label state=new Label();readonly Timer timer=new Timer();TrialHotkey binding;
        public FirstPersonForm(Store value,Mod item){
            store=value;mod=item;Text="第一人称视角";Size=new Size(680,430);MinimumSize=Size;StartPosition=FormStartPosition.CenterParent;Font=new Font(UiStyle.FontFamily,10);
            var options=store.ReadFirstPerson(mod);binding=store.ReadHotkey(mod,118);var root=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(20),ColumnCount=2,RowCount=7};root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,125));root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));for(int i=0;i<5;i++)root.RowStyles.Add(new RowStyle(SizeType.Absolute,43));root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,44));Controls.Add(root);
            SetupNumber(fov,50,110,1,0,options.fov);SetupNumber(height,-.30m,.50m,.01m,2,options.height_offset);SetupNumber(forward,-.20m,.30m,.01m,2,options.forward_offset);
            Add(root,0,"视野角度（度）",fov);Add(root,1,"眼位高度偏移（米）",height);Add(root,2,"机位前移（米）",forward);
            stable.Text="稳定头部机位（减轻动画晃动）";stable.Checked=options.stable_head;stable.Dock=DockStyle.Fill;Add(root,3,"机位跟随",stable);
            var keys=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false};shortcut.ReadOnly=true;shortcut.ShortcutsEnabled=false;shortcut.Width=245;shortcut.Text=binding.ToString();shortcut.PreviewKeyDown+=(s,e)=>e.IsInputKey=true;shortcut.KeyDown+=(s,e)=>{e.Handled=true;e.SuppressKeyPress=true;CaptureBinding(e.KeyData);};keys.Controls.Add(shortcut);var reset=new Button{Text="恢复 F7",AutoSize=true};reset.Click+=(s,e)=>{binding=new TrialHotkey{key=118};shortcut.Text=binding.ToString();};keys.Controls.Add(reset);Add(root,4,"切换快捷键",keys);
            state.Dock=DockStyle.Fill;root.Controls.Add(state,0,5);root.SetColumnSpan(state,2);var actions=new FlowLayoutPanel{Dock=DockStyle.Fill};var save=new Button{Text="保存配置",AutoSize=true};var apply=new Button{Text="进入第一人称",AutoSize=true};var restore=new Button{Text="还原第三人称",AutoSize=true};actions.Controls.Add(save);PrimaryAction=apply;actions.Controls.Add(apply);actions.Controls.Add(restore);root.Controls.Add(actions,0,6);root.SetColumnSpan(actions,2);save.Click+=(s,e)=>Send(null);apply.Click+=(s,e)=>Send("apply");restore.Click+=(s,e)=>Send("restore");timer.Interval=700;timer.Tick+=(s,e)=>RefreshState();timer.Start();FormClosed+=(s,e)=>timer.Dispose();RefreshState();
        }
        static void Add(TableLayoutPanel root,int row,string title,Control control){root.Controls.Add(new Label{Text=title,AutoSize=true,Margin=new Padding(0,6,0,0)},0,row);root.Controls.Add(control,1,row);}
        static void SetupNumber(NumericUpDown box,decimal min,decimal max,decimal increment,int decimals,double value){box.Minimum=min;box.Maximum=max;box.DecimalPlaces=decimals;box.Increment=increment;box.Value=(decimal)Math.Max((double)min,Math.Min((double)max,value));box.Width=190;}
        void CaptureBinding(Keys data){int key=(int)(data&Keys.KeyCode);if(new[]{16,17,18,91,92,160,161,162,163,164,165}.Contains(key))return;var candidate=new TrialHotkey{key=key,control=(data&Keys.Control)!=0,alt=(data&Keys.Alt)!=0,shift=(data&Keys.Shift)!=0};try{candidate.Validate();binding=candidate;shortcut.Text=binding.ToString();}catch(Exception error){state.Text=error.Message;}}
        void RefreshState(){try{var live=store.LiveStatus();var current=live==null||live.mods==null?null:live.mods.FirstOrDefault(x=>x.id==mod.Id);state.Text=(current==null?"请进入大世界并启用第一人称模组。":current.message)+Environment.NewLine+"隐藏头部与头发，保留身体；菜单、拍照及演出期间暂停。保存配置不会自动切换视角。";}catch(Exception error){state.Text=error.Message;}}
        void Send(string action){try{store.SaveFirstPerson(mod,new FirstPersonOptions{fov=(double)fov.Value,height_offset=(double)height.Value,forward_offset=(double)forward.Value,stable_head=stable.Checked},binding,action);state.Text=action==null?"配置已保存；"+binding+" 切换视角。":"操作已提交，等待游戏回执。";}catch(Exception error){MessageBox.Show(this,error.Message,"第一人称视角");}}
    }
    public class TrialBuildForm : ThemedDialog {
        readonly ComboBox rank=new ComboBox(),grade=new ComboBox(),mode=new ComboBox();readonly ComboBox[] gear=Enumerable.Range(0,5).Select(i=>new ComboBox()).ToArray(),quality=Enumerable.Range(0,5).Select(i=>new ComboBox()).ToArray();readonly NumericUpDown[] levels=Enumerable.Range(0,5).Select(i=>new NumericUpDown()).ToArray();
        readonly TeamChoice initial;public TeamChoice Result;
        public TrialBuildForm(Store store,int heroId,TeamChoice value){
            initial=value;Text="临阶、定弦与装备";Size=new Size(900,500);MinimumSize=Size;StartPosition=FormStartPosition.CenterParent;Font=new Font(UiStyle.FontFamily,10);
            var catalog=store.ReadBuildCatalog();var hero=(catalog.heroes??new HeroBuild[0]).FirstOrDefault(x=>x.id==heroId);
            var root=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(18),ColumnCount=1,RowCount=5};root.RowStyles.Add(new RowStyle(SizeType.Absolute,45));root.RowStyles.Add(new RowStyle(SizeType.Absolute,42));root.RowStyles.Add(new RowStyle(SizeType.Absolute,225));root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,42));Controls.Add(root);
            var progression=new FlowLayoutPanel{Dock=DockStyle.Fill};progression.Controls.Add(new Label{Text="临阶度",AutoSize=true,Margin=new Padding(0,6,8,0)});rank.Width=170;grade.Width=290;rank.DropDownStyle=grade.DropDownStyle=mode.DropDownStyle=ComboBoxStyle.DropDownList;progression.Controls.Add(rank);progression.Controls.Add(new Label{Text="定弦",AutoSize=true,Margin=new Padding(20,6,8,0)});progression.Controls.Add(grade);root.Controls.Add(progression,0,0);
            foreach(var entry in (hero==null?new[]{new BuildStep{value=value.rank,name="临阶 "+value.rank}}:hero.ranks).OrderBy(x=>x.value))rank.Items.Add(entry);
            foreach(var entry in (hero==null?new[]{new BuildStep{value=value.grade,name="定弦 "+value.grade}}:hero.grades).OrderBy(x=>x.value))grade.Items.Add(entry);
            foreach(BuildStep step in rank.Items)if(step.value==value.rank)rank.SelectedItem=step;foreach(BuildStep step in grade.Items)if(step.value==value.grade)grade.SelectedItem=step;if(rank.SelectedIndex<0&&rank.Items.Count>0)rank.SelectedIndex=0;if(grade.SelectedIndex<0&&grade.Items.Count>0)grade.SelectedIndex=0;
            var equipmentMode=new FlowLayoutPanel{Dock=DockStyle.Fill};equipmentMode.Controls.Add(new Label{Text="装备",AutoSize=true,Margin=new Padding(0,6,20,0)});mode.Width=250;mode.Items.AddRange(new object[]{"沿用该位置原队员装备","不装备","自定义五个装备槽"});mode.SelectedIndex=value.gear_mode=="custom"?2:value.gear_mode=="none"?1:0;equipmentMode.Controls.Add(mode);root.Controls.Add(equipmentMode,0,1);
            var grid=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=4,RowCount=6};grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,70));grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,95));grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,115));foreach(string title in new[]{"槽位","装备选择","等级","品质"})grid.Controls.Add(new Label{Text=title,AutoSize=true});
            for(int i=0;i<5;i++){int index=i;var selected=value.equipment[i];gear[i].Dock=quality[i].Dock=levels[i].Dock=DockStyle.Fill;gear[i].DropDownStyle=quality[i].DropDownStyle=ComboBoxStyle.DropDownList;gear[i].Items.Add(new EquipmentEntry{config_id=0,name="不装备"});foreach(var e in (catalog.equipment??new EquipmentEntry[0]).Where(x=>x.type==index+1).OrderByDescending(x=>x.owned_guid>0).ThenByDescending(x=>x.rarity).ThenBy(x=>x.config_id))gear[i].Items.Add(e);
                levels[i].Minimum=0;levels[i].Maximum=100;quality[i].Items.AddRange(new object[]{"新手","进阶","精良","史诗","传奇"});quality[i].SelectedIndex=Math.Max(0,Math.Min(4,selected.quality-1));levels[i].Value=Math.Max(0,Math.Min(100,selected.level));
                foreach(EquipmentEntry e in gear[i].Items)if(e.config_id==selected.config_id&&e.owned_guid==selected.owned_guid)gear[i].SelectedItem=e;if(gear[i].SelectedIndex<0)gear[i].SelectedIndex=0;gear[i].SelectedIndexChanged+=(sender,e)=>UpdateEquipment(index,true);grid.Controls.Add(new Label{Text="槽 "+(i+1),AutoSize=true},0,i+1);grid.Controls.Add(gear[i],1,i+1);grid.Controls.Add(levels[i],2,i+1);grid.Controls.Add(quality[i],3,i+1);UpdateEquipment(i,false);
            }
            root.Controls.Add(grid,0,2);root.Controls.Add(new Label{Dock=DockStyle.Fill,Text="背包装备沿用现有属性；试用装备可选等级和品质，使用本地主属性与套装效果。\r\n配置随整队应用，使用同一快捷键还原。"},0,3);
            var actions=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft};var ok=new Button{Text="确定",AutoSize=true};var cancel=new Button{Text="取消",AutoSize=true,DialogResult=DialogResult.Cancel};actions.Controls.Add(ok);actions.Controls.Add(cancel);root.Controls.Add(actions,0,4);PrimaryAction=ok;CancelButton=cancel;ok.Click+=(sender,e)=>Accept();mode.SelectedIndexChanged+=(sender,e)=>{for(int i=0;i<5;i++)UpdateEquipment(i,false);};for(int i=0;i<5;i++)UpdateEquipment(i,false);
        }
        void UpdateEquipment(int i,bool changed){var e=gear[i].SelectedItem as EquipmentEntry;bool enabled=mode.SelectedIndex==2;gear[i].Enabled=enabled;bool trial=enabled&&e!=null&&e.config_id>0&&e.owned_guid==0;levels[i].Enabled=quality[i].Enabled=trial;int cap=e==null?0:Math.Max(0,e.max_level);if(levels[i].Value>cap)levels[i].Value=cap;levels[i].Maximum=cap;if(e!=null&&e.owned_guid>0){levels[i].Value=Math.Min(cap,e.level);quality[i].SelectedIndex=Math.Max(0,Math.Min(4,e.quality-1));}else if(changed&&e!=null&&e.config_id>0){levels[i].Value=cap;quality[i].SelectedIndex=4;}}
        void Accept(){if(rank.SelectedItem==null||grade.SelectedItem==null)return;Result=new TeamChoice{slot=initial.slot,rank=((BuildStep)rank.SelectedItem).value,grade=((BuildStep)grade.SelectedItem).value,gear_mode=mode.SelectedIndex==2?"custom":mode.SelectedIndex==1?"none":"inherit"};for(int i=0;i<5;i++){var e=(EquipmentEntry)gear[i].SelectedItem;Result.equipment[i]=new EquipmentChoice{config_id=e.config_id,owned_guid=e.owned_guid,level=(int)levels[i].Value,quality=quality[i].SelectedIndex+1};}DialogResult=DialogResult.OK;Close();}
    }
    public class TrialForm : ThemedDialog {
        readonly Store store;readonly Mod mod;readonly ComboBox[] heroes={new ComboBox(),new ComboBox(),new ComboBox()};readonly NumericUpDown[] levels={new NumericUpDown(),new NumericUpDown(),new NumericUpDown()};readonly Label[] positions={new Label(),new Label(),new Label()},receipts={new Label(),new Label(),new Label()};readonly bool[] available=new bool[3];readonly int[] preferred=new int[3];
        readonly Label state=new Label();readonly Button apply=new Button(),restore=new Button();readonly Timer clock=new Timer();readonly TextBox keyBox=new TextBox();TrialHotkey binding;string signature;
        readonly TeamChoice[] builds=new TeamChoice[3];readonly Button[] buildButtons=Enumerable.Range(0,3).Select(i=>new Button()).ToArray();
        public TrialForm(Store value,Mod item){
            store=value;mod=item;Text="三人试用编队";Size=new Size(1080,470);MinimumSize=new Size(980,450);StartPosition=FormStartPosition.CenterParent;Font=new Font(UiStyle.FontFamily,10);
            var options=store.ReadOptions(mod);var roster=store.ReadRoster();bool schema=GetInt(options,"team_schema",0)==2;int legacySlot=GetInt(options,"slot",-1);if(legacySlot<0)legacySlot=roster.current_slot;
            binding=store.ReadTrialHotkey(mod);
            var root=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(20),ColumnCount=1,RowCount=5};root.RowStyles.Add(new RowStyle(SizeType.Absolute,42));root.RowStyles.Add(new RowStyle(SizeType.Absolute,180));root.RowStyles.Add(new RowStyle(SizeType.Absolute,44));root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,44));Controls.Add(root);
            root.Controls.Add(new Label{Text="三个位置分别配置角色、等级、临阶度、定弦与装备；选择“保留原队员”可只替换部分队伍。",AutoSize=true},0,0);
            var grid=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=5,RowCount=4};grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,25));grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,40));grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,70));grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,190));grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,35));grid.RowStyles.Add(new RowStyle(SizeType.Absolute,28));for(int i=0;i<3;i++)grid.RowStyles.Add(new RowStyle(SizeType.Absolute,48));
            foreach(string title in new[]{"原队员位置","试用角色","等级","临阶／定弦／装备","运行状态"})grid.Controls.Add(new Label{Text=title,AutoSize=true});
            for(int i=0;i<3;i++){
                int index=i;preferred[i]=schema?GetInt(options,"slot_"+i+"_hero",0):legacySlot==i?GetInt(options,"hero_id",101003):0;
                builds[i]=store.ReadTrialBuild(mod,i);buildButtons[i].Dock=DockStyle.Fill;UpdateBuildLabel(i);buildButtons[i].Click+=(sender,e)=>{int id=SelectedHero(index);if(id<=0)return;using(var dialog=new TrialBuildForm(store,id,builds[index]))if(dialog.ShowDialog(this)==DialogResult.OK){builds[index]=dialog.Result;UpdateBuildLabel(index);}};
                levels[i].Minimum=1;levels[i].Maximum=100;levels[i].Value=Math.Max(1,Math.Min(100,schema?GetInt(options,"slot_"+i+"_level",60):legacySlot==i?GetInt(options,"level",40):60));levels[i].Dock=DockStyle.Fill;
                heroes[i].DropDownStyle=ComboBoxStyle.DropDownList;heroes[i].Dock=DockStyle.Fill;heroes[i].Format+=(sender,e)=>{var h=e.ListItem as HeroEntry;if(h!=null&&h.id==0)e.Value=h.name;};heroes[i].FormattingEnabled=true;heroes[i].SelectedIndexChanged+=(sender,e)=>{levels[index].Enabled=buildButtons[index].Enabled=available[index]&&SelectedHero(index)>0;};
                positions[i].Dock=receipts[i].Dock=DockStyle.Fill;positions[i].AutoEllipsis=receipts[i].AutoEllipsis=true;grid.Controls.Add(positions[i],0,i+1);grid.Controls.Add(heroes[i],1,i+1);grid.Controls.Add(levels[i],2,i+1);grid.Controls.Add(buildButtons[i],3,i+1);grid.Controls.Add(receipts[i],4,i+1);
            }
            root.Controls.Add(grid,0,1);
            var shortcut=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false};shortcut.Controls.Add(new Label{Text="应用／还原快捷键",AutoSize=true,Margin=new Padding(0,6,8,0)});keyBox.ReadOnly=true;keyBox.ShortcutsEnabled=false;keyBox.Width=250;keyBox.Text=binding.ToString();keyBox.PreviewKeyDown+=(sender,e)=>e.IsInputKey=true;keyBox.KeyDown+=(sender,e)=>{e.Handled=true;e.SuppressKeyPress=true;CaptureHotkey(e.KeyData);};shortcut.Controls.Add(keyBox);var reset=new Button{Text="恢复 F8",AutoSize=true};reset.Click+=(sender,e)=>{binding=new TrialHotkey();keyBox.Text=binding.ToString();};shortcut.Controls.Add(reset);root.Controls.Add(shortcut,0,2);
            state.Dock=DockStyle.Fill;state.AutoEllipsis=true;root.Controls.Add(state,0,3);
            var actions=new FlowLayoutPanel{Dock=DockStyle.Fill};var save=new Button{Text="保存配置",AutoSize=true};apply.Text="应用整队";restore.Text="还原全部队员";apply.AutoSize=restore.AutoSize=true;actions.Controls.Add(save);PrimaryAction=apply;actions.Controls.Add(apply);actions.Controls.Add(restore);root.Controls.Add(actions,0,4);
            save.Click+=(sender,e)=>Send(null);apply.Click+=(sender,e)=>Send("apply");restore.Click+=(sender,e)=>Send("restore");clock.Interval=700;clock.Tick+=(sender,e)=>RefreshState();clock.Start();FormClosed+=(sender,e)=>clock.Dispose();RefreshState();
        }
        static int GetInt(Dictionary<string,string> values,string name,int fallback){int value;return values.ContainsKey(name)&&Int32.TryParse(values[name],out value)?value:fallback;}
        void UpdateBuildLabel(int i){buildButtons[i].Text="临阶 "+builds[i].rank+" · 定弦 "+builds[i].grade+" · "+(builds[i].gear_mode=="custom"?"配装":builds[i].gear_mode=="none"?"无装备":"沿用装备");}
        int SelectedHero(int slot){var hero=heroes[slot].SelectedItem as HeroEntry;return hero==null?0:hero.id;}
        void CaptureHotkey(Keys data){
            int code=(int)(data&Keys.KeyCode);if(new[]{16,17,18,91,92,160,161,162,163,164,165}.Contains(code))return;
            var candidate=new TrialHotkey{key=code,control=(data&Keys.Control)!=0,alt=(data&Keys.Alt)!=0,shift=(data&Keys.Shift)!=0};
            try{candidate.Validate();binding=candidate;keyBox.Text=binding.ToString();state.Text="快捷键已选择；点击保存配置或应用整队后生效。";}catch(Exception error){state.Text=error.Message;}
        }
        void RefreshChoices(){
            var roster=store.ReadRoster();var catalog=store.ReadHeroCatalog().Where(x=>!x.owned).ToArray();string stamp=String.Join("|",catalog.Select(x=>x.id+":"+x.name));
            if(stamp!=signature&&!heroes.Any(x=>x.DroppedDown)){
                for(int i=0;i<3;i++){int wanted=heroes[i].SelectedItem==null||String.IsNullOrEmpty(signature)?preferred[i]:SelectedHero(i);heroes[i].BeginUpdate();try{heroes[i].Items.Clear();heroes[i].Items.Add(new HeroEntry{id=0,name="保留原队员",owned=true});foreach(var hero in catalog)heroes[i].Items.Add(hero);foreach(HeroEntry hero in heroes[i].Items)if(hero.id==wanted)heroes[i].SelectedItem=hero;if(heroes[i].SelectedIndex<0)heroes[i].SelectedIndex=0;}finally{heroes[i].EndUpdate();}}
                signature=stamp;
            }
            for(int i=0;i<3;i++){var member=roster.slots.FirstOrDefault(x=>x.slot==i);available[i]=member!=null;positions[i].Text=member==null?"位置 "+(i+1)+" · 空位，配置保留":(i+1)+" · "+member.name;heroes[i].Enabled=available[i];levels[i].Enabled=buildButtons[i].Enabled=available[i]&&SelectedHero(i)>0;}
        }
        void RefreshState(){
            try{
                RefreshChoices();var live=store.LiveStatus();var current=live==null||live.mods==null?null:live.mods.FirstOrDefault(x=>x.id==mod.Id);var team=store.ReadTeamRuntime();
                for(int i=0;i<3;i++){var row=team==null||team.slots==null?null:team.slots.FirstOrDefault(x=>x.slot==i);receipts[i].Text=!available[i]?"空位，跳过":row==null?"等待回执":row.state=="original"||row.state=="skipped"?"原队员":row.state=="active"?"已应用":row.state=="ready"?"已还原":row.state=="syncing"||row.state=="recovering"?"同步中":row.state=="restoring"?"还原中":"准备中";}
                state.Text=(current==null?"进入大世界并启用试用编队后可应用。":current.message)+Environment.NewLine+"空位自动跳过并保留配置；补齐队员后重新应用即可参与。快捷键保存后生效，启动时不自动应用。";
                bool ready=current!=null&&(current.state=="ready"||current.state=="active");apply.Enabled=ready&&Enumerable.Range(0,3).Any(i=>available[i]&&SelectedHero(i)>0);restore.Enabled=current!=null&&current.state!="disabled"&&current.state!="waiting_world";
            }catch(Exception error){state.Text="等待编队数据更新："+error.Message;apply.Enabled=false;}
        }
        void Send(string action){try{
            if(action=="restore")store.RestoreTrialTeam(mod);
            else{var items=Enumerable.Range(0,3).Select(i=>{builds[i].slot=i;builds[i].hero_id=String.IsNullOrEmpty(signature)?preferred[i]:SelectedHero(i);builds[i].level=(int)levels[i].Value;return builds[i];}).ToArray();store.SaveTrialTeam(mod,items,binding,action);for(int i=0;i<3;i++)preferred[i]=items[i].hero_id;}
            state.Text=action==null?"配置已保存；"+binding+" 应用或还原当前配置。":"操作已提交，等待游戏回执。";
        }catch(Exception error){MessageBox.Show(this,error.Message,"三人试用编队");}}
    }
    public class VehicleForm : ThemedDialog {
        readonly Store store;readonly Mod mod;readonly ComboBox vehicles=new ComboBox();readonly Label state=new Label();readonly Button ride=new Button(),leave=new Button();readonly Timer clock=new Timer();
        string signature="";int preferred=500927;
        public VehicleForm(Store owner,Mod item){
            store=owner;mod=item;Text="载具 · 本地试用";Size=new Size(680,340);MinimumSize=Size;StartPosition=FormStartPosition.CenterParent;Font=new Font(UiStyle.FontFamily,10);
            var options=store.ReadOptions(mod);int saved;if(options.ContainsKey("vehicle_id")&&Int32.TryParse(options["vehicle_id"],out saved)&&saved>0)preferred=saved;
            var root=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(20),ColumnCount=2,RowCount=4};root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,90));root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,46));root.RowStyles.Add(new RowStyle(SizeType.Absolute,48));root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,44));Controls.Add(root);
            vehicles.DropDownStyle=ComboBoxStyle.DropDownList;vehicles.Dock=DockStyle.Fill;root.Controls.Add(new Label{Text="载具",AutoSize=true},0,0);root.Controls.Add(vehicles,1,0);
            var help=new Label{Text="本地试用，使用游戏原有移动与飞行控制。\nT 下车；也可点击下方按钮恢复角色操控。",Dock=DockStyle.Fill,AutoSize=false};root.Controls.Add(help,0,1);root.SetColumnSpan(help,2);state.Dock=DockStyle.Fill;state.AutoEllipsis=true;root.Controls.Add(state,0,2);root.SetColumnSpan(state,2);
            var actions=new FlowLayoutPanel{Dock=DockStyle.Fill};ride.Text="骑乘选中载具";leave.Text="下车／还原";ride.AutoSize=leave.AutoSize=true;PrimaryAction=ride;actions.Controls.Add(ride);actions.Controls.Add(leave);root.Controls.Add(actions,0,3);root.SetColumnSpan(actions,2);
            ride.Click+=(s,e)=>Send("ride");leave.Click+=(s,e)=>Send("leave");vehicles.SelectedIndexChanged+=(s,e)=>RefreshState();clock.Interval=700;clock.Tick+=(s,e)=>RefreshState();clock.Start();FormClosed+=(s,e)=>clock.Dispose();RefreshState();
        }
        void RefreshState(){try{
            var items=store.ReadVehicleCatalog();string stamp=String.Join("|",items.Select(x=>x.id+":"+x.name+":"+x.kind+":"+x.local_available));
            if(stamp!=signature&&!vehicles.DroppedDown){var selected=vehicles.SelectedItem as VehicleEntry;int wanted=selected==null?preferred:selected.id;signature=stamp;vehicles.BeginUpdate();try{vehicles.Items.Clear();foreach(var row in items.OrderBy(x=>x.id)){vehicles.Items.Add(row);if(row.id==wanted)vehicles.SelectedItem=row;}if(vehicles.SelectedIndex<0&&vehicles.Items.Count>0)vehicles.SelectedIndex=0;}finally{vehicles.EndUpdate();}}
            var status=store.LiveStatus();var current=status==null||status.mods==null?null:status.mods.FirstOrDefault(x=>x.id==mod.Id);var chosen=vehicles.SelectedItem as VehicleEntry;
            state.Text=current==null?"请进入大世界并启用载具模组。":current.message;
            ride.Enabled=chosen!=null&&chosen.local_available&&current!=null&&(current.state=="ready"||current.state=="active"||current.state=="error");leave.Enabled=current!=null&&(current.state=="active"||current.state=="creating"||current.state=="leaving");
        }catch(Exception error){state.Text="等待载具目录："+error.Message;ride.Enabled=false;}}
        void Send(string action){try{var row=vehicles.SelectedItem as VehicleEntry;store.VehicleCommand(mod,action,row==null?0:row.id);if(action=="ride")preferred=row.id;state.Text="操作已提交，等待游戏回执。";}catch(Exception error){MessageBox.Show(this,error.Message,"载具试用");}}
    }
    public class WardrobeForm : ThemedDialog {
        readonly Store store;readonly Mod mod;
        readonly ComboBox heroes=new ComboBox(),skins=new ComboBox();readonly Label state=new Label();readonly Button apply=new Button(),restore=new Button();readonly Timer clock=new Timer();
        SkinEntry[] catalog=new SkinEntry[0];string signature="";int preferredHero,preferredSkin;
        public WardrobeForm(Store value,Mod item){
            store=value;mod=item;Text="皮肤装扮 · 本地替换";Size=new Size(660,330);MinimumSize=Size;StartPosition=FormStartPosition.CenterParent;Font=new Font(UiStyle.FontFamily,10);
            var options=store.ReadOptions(mod);string optionValue;int number;
            preferredHero=options.TryGetValue("hero_id",out optionValue)&&Int32.TryParse(optionValue,out number)?number:101010;
            preferredSkin=options.TryGetValue("clothing_id",out optionValue)&&Int32.TryParse(optionValue,out number)?number:1010101;
            var root=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(20),ColumnCount=2,RowCount=4};root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,100));root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,46));root.RowStyles.Add(new RowStyle(SizeType.Absolute,46));root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,44));Controls.Add(root);
            heroes.DropDownStyle=skins.DropDownStyle=ComboBoxStyle.DropDownList;heroes.Dock=skins.Dock=DockStyle.Fill;root.Controls.Add(new Label{Text="角色",AutoSize=true},0,0);root.Controls.Add(heroes,1,0);root.Controls.Add(new Label{Text="皮肤装扮",AutoSize=true},0,1);root.Controls.Add(skins,1,1);
            state.Dock=DockStyle.Fill;state.AutoEllipsis=true;root.Controls.Add(state,0,2);root.SetColumnSpan(state,2);
            var actions=new FlowLayoutPanel{Dock=DockStyle.Fill};apply.Text="应用装扮";restore.Text="全部还原";apply.AutoSize=restore.AutoSize=true;PrimaryAction=apply;actions.Controls.Add(apply);actions.Controls.Add(restore);root.Controls.Add(actions,0,3);root.SetColumnSpan(actions,2);
            heroes.SelectedIndexChanged+=(s,e)=>RefreshSkins();apply.Click+=(s,e)=>Send("apply");restore.Click+=(s,e)=>Send("restore");clock.Interval=700;clock.Tick+=(s,e)=>RefreshState();clock.Start();FormClosed+=(s,e)=>clock.Dispose();RefreshState();
        }
        void RefreshSkins(){
            var hero=heroes.SelectedItem as HeroEntry;var selected=skins.SelectedItem as SkinEntry;int wanted=selected!=null&&hero!=null&&selected.hero_id==hero.id?selected.id:preferredSkin;
            skins.BeginUpdate();try{skins.Items.Clear();if(hero!=null)foreach(var item in catalog.Where(x=>x.hero_id==hero.id).OrderBy(x=>x.id)){skins.Items.Add(item);if(item.id==wanted)skins.SelectedItem=item;}if(skins.SelectedIndex<0&&skins.Items.Count>0)skins.SelectedIndex=0;}finally{skins.EndUpdate();}
        }
        void RefreshState(){
            try{
                var next=store.ReadSkinCatalog();string stamp=String.Join("|",next.Select(x=>x.id+":"+x.name+":"+x.owned));
                if(stamp!=signature&&!heroes.DroppedDown&&!skins.DroppedDown){
                    var selected=heroes.SelectedItem as HeroEntry;var selectedSkin=skins.SelectedItem as SkinEntry;if(selectedSkin!=null)preferredSkin=selectedSkin.id;int wanted=selected==null?preferredHero:selected.id;catalog=next;signature=stamp;
                    var choices=catalog.GroupBy(x=>x.hero_id).Where(x=>x.Any(skin=>skin.id!=skin.hero_id)).Select(x=>new HeroEntry{id=x.Key,name=x.First().hero_name}).OrderBy(x=>x.id);
                    heroes.BeginUpdate();try{heroes.Items.Clear();foreach(var hero in choices){heroes.Items.Add(hero);if(hero.id==wanted)heroes.SelectedItem=hero;}if(heroes.SelectedIndex<0&&heroes.Items.Count>0)heroes.SelectedIndex=0;}finally{heroes.EndUpdate();}RefreshSkins();
                }
                var live=store.LiveStatus();var current=live==null||live.mods==null?null:live.mods.FirstOrDefault(x=>x.id==mod.Id);
                state.Text=(current==null?"请进入大世界并启用皮肤装扮模组。":current.message)+Environment.NewLine+"对应角色加入当前队伍后生效；仅本地显示，可随时还原。";
                apply.Enabled=current!=null&&(current.state=="ready"||current.state=="active"||current.state=="waiting_hero")&&skins.SelectedItem!=null;restore.Enabled=current!=null&&current.state!="waiting_world";
            }catch(Exception e){state.Text="装扮目录等待更新："+e.Message;apply.Enabled=false;}
        }
        void Send(string action){try{var skin=skins.SelectedItem as SkinEntry;if(skin==null&&action=="apply")throw new Exception("请选择装扮。");store.WardrobeCommand(mod,action,skin==null?0:skin.hero_id,skin==null?0:skin.id);state.Text="操作已提交，等待角色模型回执。";}catch(Exception e){MessageBox.Show(this,e.Message,"皮肤装扮");}}
    }
    public class UidForm : ThemedDialog {
        readonly Store store;readonly Mod mod;readonly ComboBox mode=new ComboBox();readonly TextBox value=new TextBox(),nameValue=new TextBox();readonly CheckBox rename=new CheckBox();readonly Label preview=new Label(),state=new Label();readonly Timer clock=new Timer();
        static readonly string[] modes={"original","hide","custom"};
        public UidForm(Store owner,Mod item){
            store=owner;mod=item;Text="UID 与玩家名称";Size=new Size(620,500);MinimumSize=Size;StartPosition=FormStartPosition.CenterParent;Font=new Font(UiStyle.FontFamily,10);
            var options=store.ReadOptions(mod);string current=options.ContainsKey("mode")?options["mode"]:"hide";
            var root=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(20),ColumnCount=2,RowCount=8};root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,120));root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));foreach(int height in new[]{40,40,36,40,58,52})root.RowStyles.Add(new RowStyle(SizeType.Absolute,height));root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,44));Controls.Add(root);
            mode.DropDownStyle=ComboBoxStyle.DropDownList;mode.Items.AddRange(new object[]{"原始显示","隐藏 UID","自定义 UID"});mode.Dock=DockStyle.Fill;mode.SelectedIndex=Math.Max(0,Array.IndexOf(modes,current));value.Dock=DockStyle.Fill;value.MaxLength=20;value.Text=options.ContainsKey("custom_uid")?options["custom_uid"]:"123456789";
            root.Controls.Add(new Label{Text="UID 显示模式",AutoSize=true},0,0);root.Controls.Add(mode,1,0);root.Controls.Add(new Label{Text="自定义 UID",AutoSize=true},0,1);root.Controls.Add(value,1,1);
            rename.Text="自定义玩家名称";rename.AutoSize=true;rename.Checked=options.ContainsKey("name_enabled")&&options["name_enabled"]=="true";root.Controls.Add(rename,0,2);root.SetColumnSpan(rename,2);nameValue.Dock=DockStyle.Fill;nameValue.MaxLength=32;nameValue.Text=options.ContainsKey("custom_name")?options["custom_name"]:"Player";root.Controls.Add(new Label{Text="显示名称",AutoSize=true},0,3);root.Controls.Add(nameValue,1,3);
            preview.Dock=DockStyle.Fill;root.Controls.Add(preview,0,4);root.SetColumnSpan(preview,2);
            var help=new Label{Text="仅修改本机界面显示，真实账号 UID、名称及复制功能仍由游戏提供。\r\n支持个人信息与拍照预览；先勾选此模组，停用可还原。",Dock=DockStyle.Fill};root.Controls.Add(help,0,5);root.SetColumnSpan(help,2);state.Dock=DockStyle.Fill;root.Controls.Add(state,0,6);root.SetColumnSpan(state,2);
            var actions=new FlowLayoutPanel{Dock=DockStyle.Fill};var apply=new Button{Text="应用",AutoSize=true};var restore=new Button{Text="全部恢复原始显示",AutoSize=true};PrimaryAction=apply;actions.Controls.Add(apply);actions.Controls.Add(restore);root.Controls.Add(actions,0,7);root.SetColumnSpan(actions,2);
            mode.SelectedIndexChanged+=(s,e)=>Preview();value.TextChanged+=(s,e)=>Preview();rename.CheckedChanged+=(s,e)=>Preview();nameValue.TextChanged+=(s,e)=>Preview();apply.Click+=(s,e)=>TrySave();restore.Click+=(s,e)=>{mode.SelectedIndex=0;rename.Checked=false;TrySave();};clock.Interval=700;clock.Tick+=(s,e)=>RefreshState();clock.Start();FormClosed+=(s,e)=>clock.Dispose();Preview();RefreshState();
        }
        void Preview(){value.Enabled=mode.SelectedIndex==2;nameValue.Enabled=rename.Checked;preview.Text=(mode.SelectedIndex==2?"预览：UID:"+value.Text:mode.SelectedIndex==1?"预览：隐藏 UID 文字":"预览：游戏原始 UID")+Environment.NewLine+(rename.Checked?"玩家名称："+nameValue.Text:"玩家名称：使用原始名称");}
        void Save(){store.SetUidDisplay(mod,modes[mode.SelectedIndex],value.Text,rename.Checked,nameValue.Text);state.Text="已保存，等待运行时应用。";}
        void TrySave(){try{Save();}catch(Exception error){MessageBox.Show(this,error.Message,"UID 与玩家名称");}}
        void RefreshState(){try{var live=store.LiveStatus();var receipt=live==null||live.mods==null?null:live.mods.FirstOrDefault(x=>x.id==mod.Id);state.Text=receipt==null?"请在主窗口启用 UID 与玩家名称模组。":receipt.message;}catch(Exception error){state.Text=error.Message;}}
    }
    static class Program {
        [System.Runtime.InteropServices.DllImport("user32.dll")]static extern bool SetProcessDpiAwarenessContext(IntPtr dpiFlag);
        [System.Runtime.InteropServices.DllImport("user32.dll")]static extern bool SetProcessDPIAware();
        internal static void EnableHighDpi(){try{if(SetProcessDpiAwarenessContext(new IntPtr(-4)))return;}catch{}try{SetProcessDPIAware();}catch{}}
        [STAThread]static void Main(string[] args){
        // 维护用：把界面里那枚品牌徽标导出成多尺寸 PNG，再合成 exe 图标（app.ico），
        // 保证任务栏/资源管理器的图标和界面内一致。
        if(args.Length>=2&&args[0]=="--icon"){
            string folder=args[1];Directory.CreateDirectory(folder);
            foreach(int size in new[]{16,20,24,32,40,48,64,128,256}){
                using(var bitmap=new Bitmap(size,size,System.Drawing.Imaging.PixelFormat.Format32bppArgb)){
                    using(var graphics=Graphics.FromImage(bitmap)){
                        graphics.Clear(Color.Transparent);
                        BrandMark.Draw(graphics,size-1,Math.Max(2,(int)Math.Round((size-1)*0.235)),Color.FromArgb(0xd9,0x32,0x43));
                    }
                    bitmap.Save(Path.Combine(folder,"mark-"+size+".png"),System.Drawing.Imaging.ImageFormat.Png);
                }
            }
            return;
        }
        if(args.Length>0&&args[0]=="--exit"){
            try{Environment.ExitCode=ManagerShell.RequestExit(args.Length>1?args[1]:AppDomain.CurrentDomain.BaseDirectory)?0:1;}
            catch(Exception e){Diag.Log("Exit request failed: "+e);Environment.ExitCode=1;}
            return;
        }
        EnableHighDpi();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        Diag.Log("===== start pid="+Process.GetCurrentProcess().Id+" args="+String.Join(" ",args));
        Application.ThreadException+=(s,e)=>Diag.Log("ThreadException: "+e.Exception);
        AppDomain.CurrentDomain.UnhandledException+=(s,e)=>Diag.Log("UnhandledException: "+e.ExceptionObject);
        Application.ApplicationExit+=(s,e)=>Diag.Log("ApplicationExit");
        AppDomain.CurrentDomain.ProcessExit+=(s,e)=>Diag.Log("ProcessExit");
        try{ManagerShell.Run(new Store(AppDomain.CurrentDomain.BaseDirectory),ManagerShell.PresentationFromArguments(args),args.Contains("--handoff"));Diag.Log("Run returned");}
        catch(Exception e){Diag.Log("Startup error: "+e);if(!args.Contains("--tray"))MessageBox.Show(e.ToString(),"AzurLua Mod Manager - Startup Error");}
        Diag.Log("===== end");
    }
    }
}
