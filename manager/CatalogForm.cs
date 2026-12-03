using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows.Forms;

namespace AzLua {
    public class CatalogForm : MonitorDpiForm {
        readonly ModCatalog service;
        readonly TextBox search = new TextBox();
        readonly ListView list = new ListView();
        readonly Label status = new Label();
        readonly SoftButton filter = new SoftButton(), download = new SoftButton();
        CatalogResult data;
        int mode;
        bool busy;

        public CatalogForm(Store store) : this(new ModCatalog(store.Root)) { }

        internal CatalogForm(ModCatalog catalog) {
            service = catalog;
            Text = "AzurLua · 获取与更新模组";
            Icon = AppIconBank.GetIcon();
            Size = new Size(UiStyle.S(920), UiStyle.S(600));
            MinimumSize = new Size(UiStyle.S(760), UiStyle.S(460));
            StartPosition = FormStartPosition.CenterParent;
            BackColor = UiStyle.CanvasBg;
            ForeColor = UiStyle.TextMain;
            Font = new Font("Microsoft YaHei UI", 9.5f);
            AutoScaleMode = AutoScaleMode.None;

            var root = new TableLayoutPanel {
                Dock = DockStyle.Fill,
                Padding = new Padding(UiStyle.S(18), UiStyle.S(16), UiStyle.S(18), UiStyle.S(12)),
                ColumnCount = 1,
                RowCount = 3,
                BackColor = UiStyle.CanvasBg
            };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, UiStyle.S(48)));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, UiStyle.S(52)));
            Controls.Add(root);

            var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = new Padding(0), BackColor = UiStyle.CanvasBg };
            var searchWrap = new CardPanel { Size = new Size(UiStyle.S(230), UiStyle.S(34)), Radius = UiStyle.S(8), FillColor = Color.White, StrokeColor = UiStyle.Border, Padding = new Padding(UiStyle.S(10), UiStyle.S(6), UiStyle.S(10), UiStyle.S(6)), Margin = new Padding(0, 0, UiStyle.S(8), 0) };
            search.Dock = DockStyle.Fill; search.BorderStyle = BorderStyle.None; search.BackColor = Color.White; search.ForeColor = UiStyle.TextMain;
            search.TextChanged += (s, e) => Render();
            searchWrap.Controls.Add(search);
            bar.Controls.Add(searchWrap);

            filter.Text = "全部"; filter.Height = UiStyle.S(34); filter.Margin = new Padding(0, 0, UiStyle.S(8), 0);
            filter.ApplyPalette(Color.White, UiStyle.HoverBg, UiStyle.TextMain, true, UiStyle.Border);
            filter.FitWidth(82, 22);
            filter.Click += (s, e) => { mode = (mode + 1) % 4; Render(); };
            bar.Controls.Add(filter);

            bar.Controls.Add(MakeBtn("刷新", () => Run(() => service.Get(true)), false));

            download.Text = "下载并导入"; download.Height = UiStyle.S(34); download.Margin = new Padding(0, 0, UiStyle.S(8), 0);
            download.Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold);
            download.ApplyPalette(UiStyle.Accent, UiStyle.AccentHover, Color.White, false, Color.Empty);
            download.FitWidth(104, 24);
            download.Click += (s, e) => {
                if (list.SelectedItems.Count == 0) return;
                var item = (CatalogEntry)list.SelectedItems[0].Tag;
                Run(() => {
                    if (item.updateAvailable) {
                        var updated = service.Update(item.id);
                        var next = service.Get(false);
                        next.message = "已更新至 " + updated.version + "；配置和启用状态已保留，旧版已备份。";
                        return next;
                    }
                    service.Install(item.id);
                    return service.Get(false);
                });
            };
            bar.Controls.Add(download);
            bar.Controls.Add(MakeBtn("使用说明", () => { if (list.SelectedItems.Count > 0) Process.Start(new ProcessStartInfo(((CatalogEntry)list.SelectedItems[0].Tag).Readme) { UseShellExecute = true }); }, false));
            root.Controls.Add(bar, 0, 0);

            var listCard = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(UiStyle.S(8)), Margin = new Padding(0, 0, 0, UiStyle.S(8)) };
            list.Dock = DockStyle.Fill;
            list.View = View.Details;
            list.FullRowSelect = true;
            list.MultiSelect = false;
            list.BorderStyle = BorderStyle.None;
            list.BackColor = Color.White;
            list.ForeColor = UiStyle.TextMain;
            list.Columns.Add("模组", UiStyle.S(210));
            list.Columns.Add("最新版本", UiStyle.S(90));
            list.Columns.Add("作者", UiStyle.S(130));
            list.Columns.Add("状态", UiStyle.S(160));
            list.Columns.Add("标签", UiStyle.S(220));
            list.SelectedIndexChanged += (s, e) => {
                if (IsDisposed || Disposing || list.IsDisposed || list.Disposing) return;
                SyncAction();
                if (list.SelectedItems.Count > 0) status.Text = ((CatalogEntry)list.SelectedItems[0].Tag).description;
            };
            listCard.Controls.Add(list);
            root.Controls.Add(listCard, 0, 1);

            status.Dock = DockStyle.Fill;
            status.ForeColor = UiStyle.TextMuted;
            status.Font = new Font("Microsoft YaHei UI", 8.8f);
            status.BackColor = UiStyle.CanvasBg;
            status.Text = "正在读取模组目录…";
            root.Controls.Add(status, 0, 2);

            Shown += (s, e) => Run(() => service.Get(true));
        }

        SoftButton MakeBtn(string text, Action action, bool primary) {
            var b = new SoftButton { Text = text, Height = UiStyle.S(34), Margin = new Padding(0, 0, UiStyle.S(8), 0) };
            if (primary) b.ApplyPalette(UiStyle.Accent, UiStyle.AccentHover, Color.White, false, Color.Empty);
            else b.ApplyPalette(Color.White, UiStyle.HoverBg, UiStyle.TextMain, true, UiStyle.Border);
            b.FitWidth(72, 22);
            b.Click += (s, e) => { try { action(); } catch (Exception error) { status.Text = error.Message; } };
            return b;
        }

        bool Matches(CatalogEntry entry) { return mode == 0 || mode == 1 && !entry.installed || mode == 2 && entry.installed || mode == 3 && entry.updateAvailable; }

        void SyncAction() {
            var entry = list.SelectedItems.Count == 0 ? null : (CatalogEntry)list.SelectedItems[0].Tag;
            download.Text = entry != null && entry.updateAvailable ? "更新到 " + entry.version : entry != null && entry.installed ? "已安装" : "下载并导入";
            download.FitWidth(104, 24);
            download.Enabled = !busy && entry != null && (!entry.installed || entry.updateAvailable);
        }

        void Run(Func<CatalogResult> action) {
            if (busy) return;
            busy = true;
            download.Enabled = false;
            status.Text = "正在下载、校验并处理模组，请稍候…";
            var worker = new BackgroundWorker();
            worker.DoWork += (s, e) => e.Result = action();
            worker.RunWorkerCompleted += (s, e) => {
                Action finish = () => {
                    worker.Dispose();
                    if (IsDisposed || Disposing) return;
                    busy = false;
                    if (e.Error != null) { Render(); status.Text = e.Error.Message; return; }
                    data = (CatalogResult)e.Result;
                    Render();
                    status.Text = String.IsNullOrEmpty(data.message) ? "新安装默认关闭；更新保留配置和启用状态，旧版自动备份。" : data.message;
                };
                if (IsDisposed || Disposing) { worker.Dispose(); return; }
                if (InvokeRequired) { try { BeginInvoke(finish); } catch (InvalidOperationException) { worker.Dispose(); } } else finish();
            };
            worker.RunWorkerAsync();
        }

        void Render() {
            if (IsDisposed || Disposing) return;
            download.Enabled = false;
            if (data == null) return;
            filter.Text = new[] { "全部", "未安装", "已安装", "可更新" }[mode] + " (" + data.mods.Count(Matches) + ")";
            filter.FitWidth(82, 22);
            string selected = list.SelectedItems.Count == 0 ? null : ((CatalogEntry)list.SelectedItems[0].Tag).id;
            list.BeginUpdate();
            try {
                list.Items.Clear();
                foreach (var e in data.mods.Where(e => Matches(e) && (e.name + " " + e.id + " " + e.author + " " + String.Join(" ", e.tags)).IndexOf(search.Text, StringComparison.OrdinalIgnoreCase) >= 0)) {
                    var row = new ListViewItem(new[] { e.name, e.version, e.author, e.installed ? (e.updateAvailable ? "可更新 · " : "已安装 ") + e.installedVersion : "未安装", String.Join(" · ", e.tags) }) { Tag = e };
                    list.Items.Add(row);
                    if (e.id == selected) row.Selected = true;
                }
            } finally { list.EndUpdate(); }
            SyncAction();
        }
    }
}
