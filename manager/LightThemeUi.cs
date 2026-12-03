using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace AzLua {
    internal static class AppIconBank {
        static Bitmap cachedBitmap;
        static Icon cachedIcon;

        [DllImport("user32.dll", SetLastError = true)]
        static extern bool DestroyIcon(IntPtr hIcon);

        internal static Bitmap GetBitmap() {
            if (cachedBitmap != null) return cachedBitmap;
            try {
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("app_icon.png")) {
                    if (s == null) return null;
                    using (var raw = new Bitmap(s))
                        cachedBitmap = new Bitmap(raw);
                    return cachedBitmap;
                }
            } catch { return null; }
        }

        internal static Icon GetIcon() {
            if (cachedIcon != null) return cachedIcon;
            try {
                cachedIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (cachedIcon != null) return cachedIcon;
            } catch { }
            Bitmap src = GetBitmap();
            if (src == null) return null;
            try {
                using (var resized = new Bitmap(128, 128)) {
                    using (var g = Graphics.FromImage(resized)) {
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        g.DrawImage(src, 0, 0, 128, 128);
                    }
                    IntPtr hIcon = resized.GetHicon();
                    try {
                        cachedIcon = (Icon)Icon.FromHandle(hIcon).Clone();
                        return cachedIcon;
                    } finally {
                        DestroyIcon(hIcon);
                    }
                }
            } catch { return null; }
        }
    }

    public class MonitorDpiForm : Form {
        internal int WindowDpi { get; private set; }
        public MonitorDpiForm(){ WindowDpi=(int)Math.Round(UiStyle.Scale*96); AutoScaleMode=AutoScaleMode.None; }
        void ApplyDpi(int dpi){
            if(dpi<=0||WindowDpi==dpi)return;
            float factor=(float)dpi/WindowDpi;
            WindowDpi=dpi;
            Scale(new SizeF(factor,factor));
            UpdateListMetrics(this);
            Invalidate(true);
        }
        void UpdateListMetrics(Control parent){
            foreach(Control child in parent.Controls){
                var list=child as ModListBox;
                if(list!=null)list.ItemHeight=UiStyle.Pixels(list,64);
                if(child.HasChildren)UpdateListMetrics(child);
            }
        }
        protected override void OnShown(EventArgs e){
            using(var graphics=CreateGraphics())ApplyDpi((int)Math.Round(graphics.DpiX));
            base.OnShown(e);
        }
        protected override void WndProc(ref Message m){
            if(m.Msg==0x02E0 && m.LParam!=IntPtr.Zero){
                var rect=(NativeRect)System.Runtime.InteropServices.Marshal.PtrToStructure(m.LParam,typeof(NativeRect));
                ApplyDpi((int)(m.WParam.ToInt64()&0xffff));
                SetBounds(rect.Left,rect.Top,rect.Right-rect.Left,rect.Bottom-rect.Top);
                m.Result=IntPtr.Zero;
                return;
            }
            base.WndProc(ref m);
        }
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct NativeRect { public int Left,Top,Right,Bottom; }
    }

    internal static class UiStyle {
        internal static float Scale {
            get { using(var g=Graphics.FromHwnd(IntPtr.Zero))return g.DpiX/96f; }
        }
        internal static int S(int px) { return (int)Math.Round(px * Scale); }
        internal static int Pixels(Control control,int px) {
            var form=control.FindForm() as MonitorDpiForm;
            return form==null?S(px):(int)Math.Round(px*form.WindowDpi/96f);
        }

        internal static readonly Color CanvasBg = Color.FromArgb(245, 247, 250);
        internal static readonly Color CardBg = Color.White;
        internal static readonly Color Border = Color.FromArgb(226, 232, 240);
        internal static readonly Color Divider = Color.FromArgb(241, 245, 249);
        internal static readonly Color HoverBg = Color.FromArgb(248, 250, 252);
        internal static readonly Color SelectedBg = Color.FromArgb(239, 246, 255);
        internal static readonly Color TextMain = Color.FromArgb(15, 23, 42);
        internal static readonly Color TextSub = Color.FromArgb(71, 85, 105);
        internal static readonly Color TextMuted = Color.FromArgb(100, 116, 139);

        internal static readonly Color Accent = Color.FromArgb(37, 99, 235);
        internal static readonly Color AccentHover = Color.FromArgb(29, 78, 216);
        internal static readonly Color AccentSoft = Color.FromArgb(219, 234, 254);

        internal static readonly Color GreenSolid = Color.FromArgb(22, 163, 74);
        internal static readonly Color GreenHover = Color.FromArgb(21, 128, 61);
        internal static readonly Color GreenSoft = Color.FromArgb(220, 252, 231);
        internal static readonly Color GreenText = Color.FromArgb(21, 128, 61);

        internal static readonly Color AmberSolid = Color.FromArgb(217, 119, 6);
        internal static readonly Color AmberHover = Color.FromArgb(180, 83, 9);
        internal static readonly Color AmberSoft = Color.FromArgb(254, 243, 199);
        internal static readonly Color AmberText = Color.FromArgb(180, 83, 9);

        internal static readonly Color RedSolid = Color.FromArgb(220, 38, 38);
        internal static readonly Color RedHover = Color.FromArgb(185, 28, 28);
        internal static readonly Color RedSoft = Color.FromArgb(254, 226, 226);
        internal static readonly Color RedText = Color.FromArgb(185, 28, 28);

        internal static readonly Color GraySoft = Color.FromArgb(241, 245, 249);

        internal static GraphicsPath RoundedRect(Rectangle rect, int radius) {
            var path = new GraphicsPath();
            int d = Math.Max(2, radius * 2);
            if (d > rect.Width) d = rect.Width;
            if (d > rect.Height) d = rect.Height;
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    internal sealed class CardPanel : Panel {
        public int Radius { get; set; }
        public Color FillColor { get; set; }
        public Color StrokeColor { get; set; }

        public CardPanel() {
            Radius = UiStyle.S(10);
            FillColor = UiStyle.CardBg;
            StrokeColor = UiStyle.Border;
            DoubleBuffered = true;
            BackColor = UiStyle.CanvasBg;
            Resize += (s, e) => Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e) {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = UiStyle.RoundedRect(rect, Radius))
            using (var brush = new SolidBrush(FillColor))
            using (var pen = new Pen(StrokeColor, 1f)) {
                e.Graphics.FillPath(brush, path);
                e.Graphics.DrawPath(pen, path);
            }
        }
    }

    internal sealed class PillBadge : Control {
        public Color PillBackColor { get; set; }
        public Color PillTextColor { get; set; }

        public PillBadge() {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            PillBackColor = UiStyle.GraySoft;
            PillTextColor = UiStyle.TextMuted;
            BackColor = Color.Transparent;
            Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold);
            Height = UiStyle.S(28);
        }

        public void SetPill(string text, Color bg, Color fg) {
            Text = text;
            PillBackColor = bg;
            PillTextColor = fg;
            UpdateAutoSize();
            Invalidate();
        }

        void UpdateAutoSize() {
            var sz = TextRenderer.MeasureText(Text ?? "", Font);
            Width = Math.Max(UiStyle.S(76), sz.Width + UiStyle.S(24));
        }

        protected override void OnPaint(PaintEventArgs e) {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = UiStyle.RoundedRect(rect, Height / 2))
            using (var brush = new SolidBrush(PillBackColor)) {
                e.Graphics.FillPath(brush, path);
            }
            TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(0, 0, Width, Height), PillTextColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }
    }

    internal sealed class SoftButton : Control {
        public Color NormalBg { get; set; }
        public Color HoverBg { get; set; }
        public Color NormalFg { get; set; }
        public Color BorderColor { get; set; }
        public int Radius { get; set; }
        public bool ShowBorder { get; set; }
        bool hovered;
        bool pressed;

        public SoftButton() {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            NormalBg = Color.White;
            HoverBg = UiStyle.HoverBg;
            NormalFg = UiStyle.TextMain;
            BorderColor = UiStyle.Border;
            ShowBorder = true;
            Radius = UiStyle.S(8);
            Height = UiStyle.S(34);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Regular);
        }

        public void ApplyPalette(Color bg, Color hover, Color fg, bool border, Color borderCol) {
            NormalBg = bg;
            HoverBg = hover;
            NormalFg = fg;
            ShowBorder = border;
            BorderColor = borderCol;
            Invalidate();
        }

        public void FitWidth(int minWidth = 76, int padX = 24) {
            var sz = TextRenderer.MeasureText(Text ?? "", Font);
            Width = Math.Max(UiStyle.S(minWidth), sz.Width + UiStyle.S(padX));
        }

        protected override void OnMouseEnter(EventArgs e) { hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hovered = false; pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { pressed = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e) {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            Color bg = !Enabled ? UiStyle.GraySoft : (pressed || hovered ? HoverBg : NormalBg);
            Color fg = !Enabled ? UiStyle.TextMuted : NormalFg;
            using (var path = UiStyle.RoundedRect(rect, Radius))
            using (var brush = new SolidBrush(bg)) {
                e.Graphics.FillPath(brush, path);
                if (ShowBorder) {
                    using (var pen = new Pen(BorderColor, 1f))
                        e.Graphics.DrawPath(pen, path);
                }
            }
            TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(0, 0, Width, Height), fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }
    }

    internal sealed class ModRowItem {
        public Mod Mod;
        public string StatusText;
        public string RawState;
    }

    internal sealed class ModListBox : ListBox {
        public event Action<Mod, bool> ModToggled;
        int hoverIndex = -1;
        readonly Font titleFont = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold);
        readonly Font subFont = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Regular);
        readonly Font pillFont = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Bold);

        public ModListBox() {
            DrawMode = DrawMode.OwnerDrawFixed;
            ItemHeight = UiStyle.Pixels(this,64);
            BorderStyle = BorderStyle.None;
            BackColor = UiStyle.CardBg;
            IntegralHeight = false;
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnMouseMove(MouseEventArgs e) {
            int idx = IndexFromPoint(e.Location);
            if (idx != hoverIndex) {
                hoverIndex = idx;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e) {
            if (hoverIndex != -1) {
                hoverIndex = -1;
                Invalidate();
            }
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e) {
            int idx = IndexFromPoint(e.Location);
            if (idx >= 0 && idx < Items.Count && e.Button == MouseButtons.Left) {
                SelectedIndex = idx;
                if (e.X >= UiStyle.Pixels(this,8) && e.X <= UiStyle.Pixels(this,48)) {
                    var row = Items[idx] as ModRowItem;
                    if (row != null && ModToggled != null)
                        ModToggled(row.Mod, !row.Mod.Enabled);
                    return;
                }
            }
            base.OnMouseDown(e);
        }

        protected override void OnDrawItem(DrawItemEventArgs e) {
            if (e.Index < 0 || e.Index >= Items.Count) return;
            var row = Items[e.Index] as ModRowItem;
            if (row == null) return;

            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            bool hovered = e.Index == hoverIndex;
            Color bg = selected ? UiStyle.SelectedBg : (hovered ? UiStyle.HoverBg : UiStyle.CardBg);

            using (var bgBrush = new SolidBrush(bg))
                g.FillRectangle(bgBrush, e.Bounds);

            if (selected) {
                using (var bar = new SolidBrush(UiStyle.Accent))
                    g.FillRectangle(bar, e.Bounds.X, e.Bounds.Y + UiStyle.Pixels(this,8), UiStyle.Pixels(this,3), e.Bounds.Height - UiStyle.Pixels(this,16));
            }

            // 底部分割线
            using (var sep = new Pen(UiStyle.Divider, 1f))
                g.DrawLine(sep, e.Bounds.X + UiStyle.Pixels(this,16), e.Bounds.Bottom - 1, e.Bounds.Right - UiStyle.Pixels(this,16), e.Bounds.Bottom - 1);

            // 自定义圆角复选框
            int cbSize = UiStyle.Pixels(this,20);
            var cbRect = new Rectangle(e.Bounds.X + UiStyle.Pixels(this,18), e.Bounds.Y + (e.Bounds.Height - cbSize) / 2, cbSize, cbSize);
            using (var cbPath = UiStyle.RoundedRect(cbRect, UiStyle.Pixels(this,5))) {
                if (row.Mod.Enabled) {
                    using (var fill = new SolidBrush(UiStyle.Accent))
                        g.FillPath(fill, cbPath);
                    using (var pen = new Pen(Color.White, 2f * g.DpiX / 96f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }) {
                        g.DrawLines(pen, new[] {
                            new Point(cbRect.X + UiStyle.Pixels(this,5), cbRect.Y + UiStyle.Pixels(this,10)),
                            new Point(cbRect.X + UiStyle.Pixels(this,9), cbRect.Y + UiStyle.Pixels(this,14)),
                            new Point(cbRect.X + UiStyle.Pixels(this,15), cbRect.Y + UiStyle.Pixels(this,6))
                        });
                    }
                } else {
                    using (var fill = new SolidBrush(Color.White))
                        g.FillPath(fill, cbPath);
                    using (var pen = new Pen(Color.FromArgb(203, 213, 225), 1.5f))
                        g.DrawPath(pen, cbPath);
                }
            }

            // 右侧状态胶囊
            string st = row.StatusText ?? "等待运行时";
            Color pillBg = UiStyle.GraySoft, pillFg = UiStyle.TextMuted;
            if (row.RawState == "active" || row.RawState == "ready" || row.RawState == "running") {
                pillBg = UiStyle.GreenSoft; pillFg = UiStyle.GreenText;
            } else if (row.RawState == "failed" || row.RawState == "stop_failed" || row.RawState == "blocked") {
                pillBg = UiStyle.RedSoft; pillFg = UiStyle.RedText;
            } else if (!String.IsNullOrEmpty(row.RawState) && row.RawState != "disabled") {
                pillBg = UiStyle.AccentSoft; pillFg = UiStyle.Accent;
            }
            var stSize = TextRenderer.MeasureText(st, pillFont);
            int pillW = Math.Max(UiStyle.Pixels(this,68), stSize.Width + UiStyle.Pixels(this,18));
            int pillH = UiStyle.Pixels(this,24);
            var pillRect = new Rectangle(e.Bounds.Right - pillW - UiStyle.Pixels(this,16), e.Bounds.Y + (e.Bounds.Height - pillH) / 2, pillW, pillH);
            using (var pPath = UiStyle.RoundedRect(pillRect, pillH / 2))
            using (var pBrush = new SolidBrush(pillBg))
                g.FillPath(pBrush, pPath);
            TextRenderer.DrawText(g, st, pillFont, pillRect, pillFg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);

            // 中间文字区
            int textX = e.Bounds.X + UiStyle.Pixels(this,52);
            int textW = Math.Max(UiStyle.Pixels(this,80), pillRect.X - textX - UiStyle.Pixels(this,12));
            var titleRect = new Rectangle(textX, e.Bounds.Y + UiStyle.Pixels(this,10), textW, UiStyle.Pixels(this,24));
            var subRect = new Rectangle(textX, e.Bounds.Y + UiStyle.Pixels(this,35), textW, UiStyle.Pixels(this,20));
            TextRenderer.DrawText(g, row.Mod.Name, titleFont, titleRect, UiStyle.TextMain,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
            string subText = row.Mod.Id + "  ·  v" + row.Mod.Version;
            TextRenderer.DrawText(g, subText, subFont, subRect, UiStyle.TextMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        }
    }

    internal sealed class SettingsDialog : MonitorDpiForm {
        readonly TextBox gameBox = new TextBox(), launcherBox = new TextBox();
        public string GamePath { get { return gameBox.Text.Trim(); } }
        public string LauncherPath { get { return launcherBox.Text.Trim(); } }

        public SettingsDialog(string initialGame, string initialLauncher,
            Action onCheck, Action onHotkey, Action onIntegrate, Action onLogs, Action onUninstall) {
            Text = "设置与工具";
            Icon = AppIconBank.GetIcon();
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(UiStyle.S(580), UiStyle.S(326));
            BackColor = UiStyle.CanvasBg;
            ForeColor = UiStyle.TextMain;
            Font = new Font("Microsoft YaHei UI", 9.5f);

            var card = new CardPanel { Location = new Point(UiStyle.S(18), UiStyle.S(16)), Size = new Size(UiStyle.S(544), UiStyle.S(136)), Padding = new Padding(UiStyle.S(16)) };
            AddPathRow(card, UiStyle.S(16), "游戏 EXE", gameBox, initialGame);
            AddPathRow(card, UiStyle.S(74), "启动器（选填）", launcherBox, initialLauncher);
            Controls.Add(card);

            var toolCard = new CardPanel { Location = new Point(UiStyle.S(18), UiStyle.S(164)), Size = new Size(UiStyle.S(544), UiStyle.S(94)) };
            var toolTitle = new Label { Text = "维护与系统工具", Font = new Font(Font.FontFamily, 9f, FontStyle.Bold), ForeColor = UiStyle.TextSub, Location = new Point(UiStyle.S(16), UiStyle.S(12)), AutoSize = true, BackColor = UiStyle.CardBg };
            toolCard.Controls.Add(toolTitle);

            var flow = new FlowLayoutPanel { Location = new Point(UiStyle.S(14), UiStyle.S(40)), Size = new Size(UiStyle.S(516), UiStyle.S(42)), BackColor = UiStyle.CardBg, WrapContents = false };
            var checkBtn = MakeToolBtn("启动前自检", onCheck, false);
            gameBox.TextChanged += (s, e) => {
                checkBtn.Enabled = String.Equals(GamePath, (initialGame ?? "").Trim(), StringComparison.OrdinalIgnoreCase);
                checkBtn.Text = checkBtn.Enabled ? "启动前自检" : "请先保存设置";
                checkBtn.FitWidth(72, 20);
            };
            flow.Controls.Add(checkBtn);
            flow.Controls.Add(MakeToolBtn("窗口快捷键", onHotkey, false));
            var integrationBtn = MakeToolBtn("接入启动器", onIntegrate, false);
            Action updateIntegration = () => {
                string path = LauncherPath.Trim('"');
                string fileName = path.Substring(path.LastIndexOfAny(new[] {'\\', '/'}) + 1);
                bool isJapaneseLauncher = String.Equals(fileName, "AZUPRO_JP_Gamelauncher.exe", StringComparison.OrdinalIgnoreCase);
                integrationBtn.Enabled = !isJapaneseLauncher;
                integrationBtn.Text = isJapaneseLauncher ? "日服不支持接入" : "接入启动器";
                integrationBtn.FitWidth(72, 20);
            };
            launcherBox.TextChanged += (s, e) => updateIntegration();
            updateIntegration();
            flow.Controls.Add(integrationBtn);
            flow.Controls.Add(MakeToolBtn("运行日志", onLogs, false));
            flow.Controls.Add(MakeToolBtn("卸载 AzurLua", onUninstall, true));
            toolCard.Controls.Add(flow);
            Controls.Add(toolCard);

            var saveBtn = new SoftButton { Text = "保存设置", Location = new Point(UiStyle.S(366), UiStyle.S(272)), Size = new Size(UiStyle.S(98), UiStyle.S(36)), Font = new Font(Font.FontFamily, 9.5f, FontStyle.Bold) };
            saveBtn.ApplyPalette(UiStyle.Accent, UiStyle.AccentHover, Color.White, false, Color.Empty);
            saveBtn.Click += (s, e) => { DialogResult = DialogResult.OK; Close(); };
            Controls.Add(saveBtn);

            var cancelBtn = new SoftButton { Text = "关闭", Location = new Point(UiStyle.S(474), UiStyle.S(272)), Size = new Size(UiStyle.S(88), UiStyle.S(36)) };
            cancelBtn.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(cancelBtn);
        }

        void AddPathRow(Control parent, int y, string label, TextBox box, string initial) {
            parent.Controls.Add(new Label { Text = label, Location = new Point(UiStyle.S(16), y + UiStyle.S(6)), Width = UiStyle.S(104), ForeColor = UiStyle.TextSub, BackColor = UiStyle.CardBg });
            box.Text = initial ?? "";
            box.Location = new Point(UiStyle.S(124), y + UiStyle.S(4));
            box.Width = UiStyle.S(322);
            box.BackColor = UiStyle.CanvasBg;
            box.ForeColor = UiStyle.TextMain;
            box.BorderStyle = BorderStyle.FixedSingle;
            parent.Controls.Add(box);

            var browse = new SoftButton { Text = "浏览", Location = new Point(UiStyle.S(456), y), Size = new Size(UiStyle.S(70), UiStyle.S(30)) };
            browse.Click += (s, e) => {
                using (var d = new OpenFileDialog { Filter = "程序|*.exe", CheckFileExists = true }) {
                    if (d.ShowDialog(this) == DialogResult.OK) box.Text = d.FileName;
                }
            };
            parent.Controls.Add(browse);
        }

        SoftButton MakeToolBtn(string text, Action action, bool danger) {
            var btn = new SoftButton { Text = text, Height = UiStyle.S(32), Margin = new Padding(0, 0, UiStyle.S(8), 0) };
            btn.FitWidth(72, 20);
            if (danger) btn.ApplyPalette(UiStyle.RedSoft, Color.FromArgb(254, 202, 202), UiStyle.RedText, false, Color.Empty);
            else btn.ApplyPalette(UiStyle.GraySoft, UiStyle.Border, UiStyle.TextMain, false, Color.Empty);
            btn.Click += (s, e) => { if (action != null) action(); };
            return btn;
        }
    }

    internal enum SoftMessageKind {
        Info,
        Success,
        Warning
    }

    internal sealed class SoftMessageBox : Form {
        sealed class IconBadge : Control {
            readonly SoftMessageKind kind;
            public IconBadge(SoftMessageKind k) {
                kind = k;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
                BackColor = Color.Transparent;
                Size = new Size(UiStyle.S(38), UiStyle.S(38));
            }
            protected override void OnPaint(PaintEventArgs e) {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
                Color bg = kind == SoftMessageKind.Success ? UiStyle.GreenSoft : (kind == SoftMessageKind.Warning ? UiStyle.AmberSoft : UiStyle.AccentSoft);
                Color fg = kind == SoftMessageKind.Success ? UiStyle.GreenText : (kind == SoftMessageKind.Warning ? UiStyle.AmberText : UiStyle.Accent);
                string glyph = kind == SoftMessageKind.Success ? "✓" : (kind == SoftMessageKind.Warning ? "!" : "i");
                using (var b = new SolidBrush(bg))
                    g.FillEllipse(b, 0, 0, Width - 1, Height - 1);
                using (var f = new Font("Microsoft YaHei UI", 13f, FontStyle.Bold))
                    TextRenderer.DrawText(g, glyph, f, new Rectangle(0, 0, Width, Height), fg,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            }
        }

        SoftMessageBox(string title, string message, SoftMessageKind kind, string okText, string cancelText, bool danger) {
            Text = title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = UiStyle.CanvasBg;
            ForeColor = UiStyle.TextMain;
            Font = new Font("Microsoft YaHei UI", 9.5f);
            KeyPreview = true;
            KeyDown += (s, e) => {
                if (e.KeyCode == Keys.Escape) { DialogResult = string.IsNullOrEmpty(cancelText) ? DialogResult.OK : DialogResult.Cancel; Close(); }
                else if (e.KeyCode == Keys.Enter && string.IsNullOrEmpty(cancelText)) { DialogResult = DialogResult.OK; Close(); }
            };

            int w = UiStyle.S(440);
            int textW = w - UiStyle.S(112);
            var measured = TextRenderer.MeasureText(message ?? "", Font, new Size(textW, int.MaxValue), TextFormatFlags.WordBreak);
            int cardH = Math.Max(UiStyle.S(92), measured.Height + UiStyle.S(44));
            ClientSize = new Size(w, cardH + UiStyle.S(76));

            var card = new CardPanel { Location = new Point(UiStyle.S(16), UiStyle.S(14)), Size = new Size(w - UiStyle.S(32), cardH) };
            var icon = new IconBadge(kind) { Location = new Point(UiStyle.S(18), UiStyle.S(22)) };
            card.Controls.Add(icon);

            var msg = new Label {
                Text = message ?? "",
                Location = new Point(UiStyle.S(70), UiStyle.S(20)),
                Size = new Size(textW, cardH - UiStyle.S(32)),
                ForeColor = UiStyle.TextMain,
                BackColor = UiStyle.CardBg,
                Font = Font
            };
            card.Controls.Add(msg);
            Controls.Add(card);

            var ok = new SoftButton {
                Text = okText,
                Size = new Size(UiStyle.S(96), UiStyle.S(34)),
                Location = new Point(w - UiStyle.S(112), cardH + UiStyle.S(26)),
                Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold)
            };
            if (danger) ok.ApplyPalette(UiStyle.RedText, Color.FromArgb(185, 28, 28), Color.White, false, Color.Empty);
            else ok.ApplyPalette(UiStyle.Accent, UiStyle.AccentHover, Color.White, false, Color.Empty);
            ok.Click += (s, e) => { DialogResult = DialogResult.OK; Close(); };
            Controls.Add(ok);

            if (!string.IsNullOrEmpty(cancelText)) {
                var cancel = new SoftButton {
                    Text = cancelText,
                    Size = new Size(UiStyle.S(84), UiStyle.S(34)),
                    Location = new Point(ok.Left - UiStyle.S(94), cardH + UiStyle.S(26)),
                    Font = new Font("Microsoft YaHei UI", 9.5f)
                };
                cancel.ApplyPalette(Color.White, UiStyle.HoverBg, UiStyle.TextMain, true, UiStyle.Border);
                cancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
                Controls.Add(cancel);
            }
        }

        public static void Show(IWin32Window owner, string message, string title, SoftMessageKind kind = SoftMessageKind.Info) {
            using (var box = new SoftMessageBox(title, message, kind, "我知道了", null, false)) {
                if (owner != null) box.ShowDialog(owner);
                else box.ShowDialog();
            }
        }

        public static bool Confirm(IWin32Window owner, string message, string title, string confirmText = "确认删除", bool danger = true) {
            using (var box = new SoftMessageBox(title, message, danger ? SoftMessageKind.Warning : SoftMessageKind.Info, confirmText, "取消", danger)) {
                return (owner != null ? box.ShowDialog(owner) : box.ShowDialog()) == DialogResult.OK;
            }
        }
    }
}
