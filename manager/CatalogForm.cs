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
        readonly Panel columnsHeader = new Panel();
        readonly UiTransition rowMotion = new UiTransition();
        CatalogResult data;
        int mode;
        bool busy;
        int hoveredRow = -1, fadingRow = -1;
        float hoverTint, fadingTint;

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
            Font = new Font(UiStyle.FontFamily, 9.5f);
            AutoScaleMode = AutoScaleMode.None;

            var root = new TableLayoutPanel {
                Dock = DockStyle.Fill,
                Padding = new Padding(UiStyle.S(18), UiStyle.S(16), UiStyle.S(18), UiStyle.S(12)),
                ColumnCount = 1,
                RowCount = 4,
                BackColor = UiStyle.CanvasBg
            };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, UiStyle.S(42)));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, UiStyle.S(48)));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, UiStyle.S(52)));
            Controls.Add(root);
            root.Controls.Add(new Label { Text = "获取模组", Font = new Font(UiStyle.FontFamily, 16f, FontStyle.Bold),
                ForeColor = UiStyle.TextMain, Dock = DockStyle.Fill, Margin = new Padding(0) }, 0, 0);

            var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = new Padding(0), BackColor = UiStyle.CanvasBg };
            var searchWrap = new SearchField(search, "搜索模组或作者") { Width = UiStyle.S(230), Margin = new Padding(0, 0, UiStyle.S(8), 0) };
            search.TextChanged += (s, e) => Render();
            bar.Controls.Add(searchWrap);

            filter.Text = "全部"; filter.Height = UiStyle.S(34); filter.Margin = new Padding(0, 0, UiStyle.S(8), 0);
            filter.UseSecondary();
            filter.FitWidth(82, 22);
            filter.Click += (s, e) => { mode = (mode + 1) % 4; Render(); };
            bar.Controls.Add(filter);

            bar.Controls.Add(MakeBtn("刷新", () => Run(() => service.Get(true)), false));

            download.Text = "下载并导入"; download.Height = UiStyle.S(34); download.Margin = new Padding(0, 0, UiStyle.S(8), 0);
            download.Font = new Font(UiStyle.FontFamily, 9.5f, FontStyle.Bold);
            download.UsePrimary();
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
            root.Controls.Add(bar, 0, 1);

            var listCard = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(UiStyle.S(8)), Margin = new Padding(0, 0, 0, UiStyle.S(8)) };
            var table = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1,
                Margin = new Padding(0), BackColor = UiStyle.CardBg };
            table.RowStyles.Add(new RowStyle(SizeType.Absolute, UiStyle.S(29)));
            table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            columnsHeader.Dock = DockStyle.Fill;
            columnsHeader.Margin = new Padding(0);
            columnsHeader.Paint += (s, e) => DrawCatalogHeader(e.Graphics);
            table.Controls.Add(columnsHeader, 0, 0);
            list.Dock = DockStyle.Fill;
            list.Margin = new Padding(0);
            list.View = View.Details;
            list.HeaderStyle = ColumnHeaderStyle.None;
            list.FullRowSelect = true;
            list.MultiSelect = false;
            list.BorderStyle = BorderStyle.None;
            list.BackColor = UiStyle.CardBg;
            list.ForeColor = UiStyle.TextMain;
            list.HideSelection = false;
            list.Columns.Add("模组", UiStyle.S(210));
            list.Columns.Add("最新版本", UiStyle.S(90));
            list.Columns.Add("作者", UiStyle.S(130));
            list.Columns.Add("状态", UiStyle.S(160));
            list.Columns.Add("标签", UiStyle.S(220));
            var rowHeight = new ImageList { ImageSize = new Size(1, UiStyle.S(39)) };
            list.SmallImageList = rowHeight;
            Disposed += (s, e) => { rowMotion.Dispose(); rowHeight.Dispose(); };
            list.OwnerDraw = true;
            list.DrawItem += DrawCatalogRow;
            list.MouseMove += (s, e) => {
                var hit = list.GetItemAt(e.X, e.Y);
                HighlightCatalogRow(hit == null ? -1 : hit.Index);
            };
            list.MouseLeave += (s, e) => HighlightCatalogRow(-1);
            list.SizeChanged += (s, e) => FitCatalogColumns();
            UiStyle.ThemeScrollbars(list);
            list.SelectedIndexChanged += (s, e) => {
                if (IsDisposed || Disposing || list.IsDisposed || list.Disposing) return;
                SyncAction();
                if (list.SelectedItems.Count > 0) status.Text = ((CatalogEntry)list.SelectedItems[0].Tag).description;
            };
            table.Controls.Add(list, 0, 1);
            listCard.Controls.Add(table);
            root.Controls.Add(listCard, 0, 2);

            status.Dock = DockStyle.Fill;
            status.ForeColor = UiStyle.TextMuted;
            status.Font = new Font(UiStyle.FontFamily, 8.8f);
            status.BackColor = UiStyle.CanvasBg;
            status.Text = "正在读取模组目录…";
            root.Controls.Add(status, 0, 3);

            Shown += (s, e) => Run(() => service.Get(true));
        }

        void HighlightCatalogRow(int target) {
            if (target == hoveredRow) return;
            int previous = hoveredRow, stale = fadingRow;
            float from = target == stale ? fadingTint : 0f;
            float to = hoverTint;
            hoveredRow = target;
            fadingRow = previous;
            if (stale != target && stale != previous) RedrawRow(stale);
            rowMotion.Start(UiStyle.HoverDuration, progress => {
                hoverTint = from + (1f - from) * progress;
                fadingTint = to * (1f - progress);
                RedrawRow(previous);
                RedrawRow(target);
                if (progress >= 1f) fadingRow = -1;
            });
        }

        void RedrawRow(int index) {
            if (list.IsHandleCreated && index >= 0 && index < list.Items.Count)
                list.RedrawItems(index, index, true);
        }

        void FitCatalogColumns() {
            int width = list.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - UiStyle.Pixels(list, 3);
            if (width <= 0) return;
            float[] shares = { .27f, .13f, .16f, .18f };
            int remaining = width;
            for (int i = 0; i < shares.Length; i++) {
                list.Columns[i].Width = (int)(width * shares[i]);
                remaining -= list.Columns[i].Width;
            }
            list.Columns[shares.Length].Width = Math.Max(0, remaining);
            columnsHeader.Invalidate();
        }

        void DrawCatalogHeader(Graphics graphics) {
            int x = 0, padding = UiStyle.Pixels(list, 10);
            foreach (ColumnHeader column in list.Columns) {
                var bounds = new Rectangle(x + padding, 0, Math.Max(0, column.Width - 2 * padding), columnsHeader.Height);
                TextRenderer.DrawText(graphics, column.Text, Font, bounds, UiStyle.TextMuted,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                x += column.Width;
            }
        }

        void DrawCatalogRow(object sender, DrawListViewItemEventArgs e) {
            var bounds = new Rectangle(0, e.Bounds.Top, list.Columns.Cast<ColumnHeader>().Sum(c => c.Width), e.Bounds.Height);
            if (bounds.Width <= 0 || bounds.Height <= 0) return;
            using (var buffer = BufferedGraphicsManager.Current.Allocate(e.Graphics, bounds)) {
                var graphics = buffer.Graphics;
                graphics.ResetTransform();
                graphics.Clear(UiStyle.CardBg);
                graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                bool selected = e.Item.Selected;
                float hover = e.ItemIndex == hoveredRow ? hoverTint : e.ItemIndex == fadingRow ? fadingTint : 0f;
                if (selected || hover > 0f)
                    using (var path = UiStyle.RoundedRect(new Rectangle(1, 1, bounds.Width - 2, bounds.Height - 2),
                        UiStyle.Pixels(list, UiStyle.RowRadius)))
                    using (var brush = new SolidBrush(selected ? UiStyle.SelectedBg : UiStyle.Mix(UiStyle.CardBg, UiStyle.HoverBg, hover)))
                        graphics.FillPath(brush, path);
                int x = 0, padding = UiStyle.Pixels(list, 10);
                for (int i = 0; i < e.Item.SubItems.Count && i < list.Columns.Count; i++) {
                    int width = list.Columns[i].Width;
                    var cell = new Rectangle(x + padding, 0, Math.Max(0, width - 2 * padding), bounds.Height);
                    TextRenderer.DrawText(graphics, e.Item.SubItems[i].Text, Font, cell,
                        selected && i == 0 ? UiStyle.AccentInk : i == 0 ? UiStyle.TextMain : UiStyle.TextSub,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                    x += width;
                }
                buffer.Render(e.Graphics);
            }
        }

        SoftButton MakeBtn(string text, Action action, bool primary) {
            var b = new SoftButton { Text = text, Height = UiStyle.S(34), Margin = new Padding(0, 0, UiStyle.S(8), 0) };
            if (primary) b.UsePrimary();
            else b.UseSecondary();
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
            rowMotion.Stop();
            hoveredRow = fadingRow = -1;
            hoverTint = fadingTint = 0f;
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
            FitCatalogColumns();
            SyncAction();
        }
    }
}
