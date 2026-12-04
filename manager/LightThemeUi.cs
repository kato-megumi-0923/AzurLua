using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace AzLua {
    internal static class AppIconBank {
        static Icon cachedIcon;

        [DllImport("user32.dll", SetLastError = true)]
        static extern bool DestroyIcon(IntPtr hIcon);

        internal static Icon GetIcon() {
            if (cachedIcon != null) return cachedIcon;
            try {
                using (var bitmap = new Bitmap(64, 64, PixelFormat.Format32bppPArgb)) {
                    using (var graphics = Graphics.FromImage(bitmap))
                        BrandMark.Draw(graphics, 63, 15);
                    IntPtr hIcon = bitmap.GetHicon();
                    try {
                        cachedIcon = (Icon)Icon.FromHandle(hIcon).Clone();
                        return cachedIcon;
                    } finally {
                        DestroyIcon(hIcon);
                    }
                }
            } catch {
                try { return Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
                catch { return null; }
            }
        }
    }

    public class MonitorDpiForm : Form {
        internal int WindowDpi { get; private set; }
        readonly UiTransition entrance = new UiTransition();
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
                if(list!=null)list.ItemHeight=UiStyle.Pixels(list,ModListBox.RowHeight);
                if(child.HasChildren)UpdateListMetrics(child);
            }
        }
        protected override void OnShown(EventArgs e){
            using(var graphics=CreateGraphics())ApplyDpi((int)Math.Round(graphics.DpiX));
            base.OnShown(e);
            if (Modal && UiStyle.MotionEnabled && !IsDisposed)
                entrance.Start(UiStyle.PaneDuration, progress => Opacity = 0.70 + 0.30 * progress);
            else if (!IsDisposed && Opacity < 1) Opacity = 1;
        }
        protected override void OnLoad(EventArgs e){
            if (Modal && UiStyle.MotionEnabled) Opacity = 0.70;
            base.OnLoad(e);
        }
        protected override void OnHandleCreated(EventArgs e){
            base.OnHandleCreated(e);
            UiStyle.ApplyWindowChrome(this);
        }
        protected override void Dispose(bool disposing){
            if(disposing) entrance.Dispose();
            base.Dispose(disposing);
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

    public class ThemedDialog : MonitorDpiForm {
        internal Button PrimaryAction { get; set; }
        public ThemedDialog() {
            BackColor = UiStyle.CanvasBg;
            ForeColor = UiStyle.TextMain;
            Font = new Font(UiStyle.FontFamily, 9.5f);
            Icon = AppIconBank.GetIcon();
        }
        protected override void OnLoad(EventArgs e) {
            StyleChildren(this);
            base.OnLoad(e);
        }
        void StyleChildren(Control parent) {
            foreach (Control control in parent.Controls) {
                var button = control as Button;
                var grid = control as DataGridView;
                var input = control as TextBoxBase;
                var list = control as ListControl;
                var numeric = control as NumericUpDown;
                if (button != null) {
                    bool primary = button == PrimaryAction || button == AcceptButton;
                    button.UseVisualStyleBackColor = false;
                    button.BackColor = primary ? UiStyle.AccentButton : UiStyle.GraySoft;
                    button.ForeColor = primary ? UiStyle.OnAccent : UiStyle.TextMain;
                    button.FlatStyle = FlatStyle.Flat;
                    button.FlatAppearance.BorderSize = 0;
                    button.FlatAppearance.MouseOverBackColor = primary ? UiStyle.AccentButtonHover : UiStyle.HoverBg;
                    button.FlatAppearance.MouseDownBackColor = primary ? UiStyle.AccentButtonHover : UiStyle.PressBg;
                } else if (grid != null) {
                    grid.EnableHeadersVisualStyles = false;
                    grid.BackgroundColor = UiStyle.CardBg;
                    grid.GridColor = UiStyle.Divider;
                    grid.DefaultCellStyle.BackColor = UiStyle.CardBg;
                    grid.DefaultCellStyle.ForeColor = UiStyle.TextMain;
                    grid.DefaultCellStyle.SelectionBackColor = UiStyle.SelectedBg;
                    grid.DefaultCellStyle.SelectionForeColor = UiStyle.AccentInk;
                    grid.ColumnHeadersDefaultCellStyle.BackColor = UiStyle.Sidebar;
                    grid.ColumnHeadersDefaultCellStyle.ForeColor = UiStyle.TextMuted;
                    grid.RowHeadersDefaultCellStyle = grid.ColumnHeadersDefaultCellStyle;
                } else if (input != null || list != null || numeric != null) {
                    control.BackColor = UiStyle.CardBg;
                    control.ForeColor = UiStyle.TextMain;
                    if (input != null) input.BorderStyle = BorderStyle.FixedSingle;
                    var combo = control as ComboBox;
                    if (combo != null) combo.FlatStyle = FlatStyle.Flat;
                    UiStyle.ThemeScrollbars(control);
                }
                if (control.HasChildren) StyleChildren(control);
            }
        }
    }

    internal static class UiStyle {
        internal const int HoverDuration = 150, PressDuration = 105, PaneDuration = 280;
        internal const int SmallRadius = 8, RowRadius = 14, PaneRadius = 20, DialogRadius = 26;
        internal static readonly bool Dark = ReadDarkAppearance();
        internal static readonly string FontFamily = PickFontFamily();

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
        [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action, uint param, out int value, uint flags);
        [DllImport("uxtheme.dll", CharSet=CharSet.Unicode)] static extern int SetWindowTheme(IntPtr window, string application, string id);

        static bool ReadDarkAppearance() {
            if (SystemInformation.HighContrast) return false;
            try {
                var value = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                    "AppsUseLightTheme", 1);
                return value is int && (int)value == 0;
            } catch (System.Security.SecurityException) { return false; }
        }

        static string PickFontFamily() {
            using (var candidate = new Font("Noto Sans SC", 10f))
                return String.Equals(candidate.Name, "Noto Sans SC", StringComparison.OrdinalIgnoreCase)
                    ? candidate.Name : "Microsoft YaHei UI";
        }

        internal static bool MotionEnabled {
            get { int enable; return !SystemInformation.HighContrast &&
                (!SystemParametersInfo(0x1042, 0, out enable, 0) || enable != 0); }
        }

        internal static void ApplyWindowChrome(Form form) {
            if (!Dark) return;
            int enabled = 1;
            try {
                if (DwmSetWindowAttribute(form.Handle, 20, ref enabled, sizeof(int)) != 0)
                    DwmSetWindowAttribute(form.Handle, 19, ref enabled, sizeof(int));
            } catch (DllNotFoundException) { }
        }

        internal static void ThemeScrollbars(Control control) {
            if (!Dark) return;
            control.HandleCreated += (s, e) => SetWindowTheme(control.Handle, "DarkMode_Explorer", null);
            if (control.IsHandleCreated) SetWindowTheme(control.Handle, "DarkMode_Explorer", null);
        }
        internal static float Scale {
            get { using(var g=Graphics.FromHwnd(IntPtr.Zero))return g.DpiX/96f; }
        }
        internal static int S(int px) { return (int)Math.Round(px * Scale); }
        internal static int Pixels(Control control,int px) {
            var form=control.FindForm() as MonitorDpiForm;
            return form==null?S(px):(int)Math.Round(px*form.WindowDpi/96f);
        }

        static Color Tone(int light, int dark) { return Color.FromArgb(unchecked((int)0xff000000) | (Dark ? dark : light)); }
        internal static Color Mix(Color from, Color to, float amount) {
            return Color.FromArgb(
                (int)Math.Round(from.R + (to.R - from.R) * amount),
                (int)Math.Round(from.G + (to.G - from.G) * amount),
                (int)Math.Round(from.B + (to.B - from.B) * amount));
        }

        // Cloudy uses neutral surfaces, quiet secondary ink and a warm red accent.
        internal static readonly Color CanvasBg = Tone(0xf8f7f8, 0x141416);
        internal static readonly Color CardBg = Tone(0xffffff, 0x202023);
        internal static readonly Color Sidebar = Tone(0xf4f4f6, 0x1c1c1f);
        internal static readonly Color Border = Tone(0xe9e8eb, 0x353538);
        internal static readonly Color Divider = Tone(0xefedf0, 0x303033);
        internal static readonly Color HoverBg = Tone(0xf4f3f5, 0x2c2b30);
        internal static readonly Color PressBg = Tone(0xebe9ed, 0x39383d);
        // 开关轨道关态：比卡片白明显一档，否则浅色主题下只剩一个"洞"。
        internal static readonly Color TrackOff = Tone(0xd7d3db, 0x4a4950);
        internal static readonly Color FocusMark = Tone(0x797981, 0xb4b4bf);
        internal static readonly Color TextMain = Tone(0x1d1d1f, 0xf5f5f7);
        internal static readonly Color TextSub = Tone(0x505057, 0xcbc9d0);
        internal static readonly Color TextMuted = Tone(0x66666e, 0xa7a5b0);
        internal static readonly Color Accent = Tone(0xd93243, 0xf25260);
        internal static readonly Color AccentButton = Tone(0xd93243, 0xbb2b40);
        internal static readonly Color AccentButtonHover = Tone(0xc7263a, 0xc83249);
        internal static readonly Color AccentInk = Tone(0xb9223a, 0xff8993);
        internal static readonly Color OnAccent = Color.White;
        internal static readonly Color AccentSoft = Tone(0xfdecef, 0x40252b);
        internal static readonly Color SelectedBg = Tone(0xfcedf0, 0x38252c);
        internal static readonly Color GreenSoft = Tone(0xe8f5ed, 0x21372e);
        internal static readonly Color GreenText = Tone(0x226d47, 0x91d9aa);
        internal static readonly Color AmberSoft = Tone(0xfaf0e5, 0x3a2d24);
        internal static readonly Color AmberText = Tone(0x915019, 0xf0bf89);
        internal static readonly Color RedSolid = Tone(0xe5484d, 0xe5484d);
        internal static readonly Color RedHover = Tone(0xc73443, 0xd83e49);
        internal static readonly Color RedSoft = Tone(0xfcebed, 0x3f252b);
        internal static readonly Color RedText = Tone(0xb4233b, 0xff939e);
        internal static readonly Color GraySoft = Tone(0xf2f1f4, 0x2b2b30);
        internal static readonly Color Shadow = Color.Black;

        internal static GraphicsPath RoundedRect(Rectangle rect, int radius) {
            var path = new GraphicsPath();
            if (rect.Width <= 0 || rect.Height <= 0) return path;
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

    internal sealed class UiTransition : IDisposable {
        readonly Stopwatch clock = new Stopwatch();
        Timer timer;
        Action<float> paint;
        int duration;
        internal void Start(int milliseconds, Action<float> frame) {
            Stop();
            if (!UiStyle.MotionEnabled) { frame(1f); return; }
            if (timer == null) {
                timer = new Timer { Interval = 15 };
                timer.Tick += Tick;
            }
            paint = frame;
            duration = milliseconds;
            clock.Restart();
            timer.Start();
            frame(0f);
        }
        void Tick(object sender, EventArgs e) {
            float t = Math.Min(1f, (float)clock.Elapsed.TotalMilliseconds / duration);
            var frame = paint;
            if (t >= 1f) Stop();
            if (frame != null) frame(1f - (1f - t) * (1f - t) * (1f - t));
        }
        internal void Stop() {
            if (timer != null) timer.Stop();
            clock.Stop();
            paint = null;
        }
        public void Dispose() {
            Stop();
            if (timer != null) timer.Dispose();
        }
    }

    internal class CardPanel : Panel {
        public int Radius { get; set; }
        public Color FillColor { get; set; }
        public Color StrokeColor { get; set; }

        public CardPanel() {
            Radius = UiStyle.PaneRadius;
            FillColor = UiStyle.CardBg;
            StrokeColor = UiStyle.Border;
            DoubleBuffered = true;
            BackColor = UiStyle.CanvasBg;
            SetStyle(ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e) {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = UiStyle.RoundedRect(rect, UiStyle.Pixels(this, Radius)))
            using (var brush = new SolidBrush(FillColor)) {
                e.Graphics.FillPath(brush, path);
                if (!StrokeColor.IsEmpty)
                    using (var pen = new Pen(StrokeColor))
                        e.Graphics.DrawPath(pen, path);
            }
        }
    }

    internal class InputSurface : CardPanel {
        protected readonly Control Input;
        internal InputSurface(Control input) {
            Input = input;
            Radius = UiStyle.SmallRadius;
            FillColor = UiStyle.GraySoft;
            StrokeColor = Color.Empty;
            Padding = new Padding(UiStyle.S(10), 0, UiStyle.S(10), 0);
            Height = UiStyle.S(36);
            input.BackColor = FillColor;
            input.ForeColor = UiStyle.TextMain;
            var text = input as TextBoxBase;
            if (text != null) text.BorderStyle = BorderStyle.None;
            var number = input as UpDownBase;
            if (number != null) {
                number.BorderStyle = BorderStyle.None;
                foreach (Control child in number.Controls) UiStyle.ThemeScrollbars(child);
            }
            input.Enter += (s, e) => SetFocusSurface(true);
            input.Leave += (s, e) => SetFocusSurface(false);
            Controls.Add(input);
        }
        void SetFocusSurface(bool focused) {
            FillColor = focused ? UiStyle.Mix(UiStyle.GraySoft, UiStyle.PressBg, .55f) : UiStyle.GraySoft;
            Input.BackColor = FillColor;
            Invalidate();
        }
        protected override void OnLayout(LayoutEventArgs e) {
            base.OnLayout(e);
            if (Input == null) return;
            int height = Input.GetPreferredSize(ClientSize).Height;
            Input.SetBounds(Padding.Left, (ClientSize.Height - height) / 2,
                Math.Max(0, ClientSize.Width - Padding.Horizontal), height);
        }
        protected override void OnClick(EventArgs e) { Input.Focus(); base.OnClick(e); }
    }

    internal sealed class SearchField : InputSurface {
        readonly Label placeholder;
        internal SearchField(TextBox input, string cue) : base(input) {
            Radius = UiStyle.RowRadius;
            Padding = new Padding(UiStyle.S(35), 0, UiStyle.S(12), 0);
            input.AccessibleName = cue;
            placeholder = new Label { Text = cue, ForeColor = UiStyle.TextMuted, BackColor = FillColor,
                AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft };
            placeholder.Click += (s, e) => input.Focus();
            input.GotFocus += (s, e) => UpdatePlaceholder();
            input.LostFocus += (s, e) => UpdatePlaceholder();
            input.TextChanged += (s, e) => UpdatePlaceholder();
            Controls.Add(placeholder);
            placeholder.BringToFront();
            UpdatePlaceholder();
        }
        void UpdatePlaceholder() { placeholder.Visible = !Input.Focused && String.IsNullOrEmpty(Input.Text); }
        protected override void OnLayout(LayoutEventArgs e) {
            base.OnLayout(e);
            if (placeholder != null) placeholder.Bounds = Input.Bounds;
        }
        protected override void OnPaint(PaintEventArgs e) {
            base.OnPaint(e);
            int diameter = UiStyle.Pixels(this, 10);
            int x = UiStyle.Pixels(this, 13), y = (Height - diameter) / 2 - 1;
            using (var pen = new Pen(UiStyle.TextMuted, UiStyle.Pixels(this, 1))) {
                e.Graphics.DrawEllipse(pen, x, y, diameter, diameter);
                int tip = UiStyle.Pixels(this, 3);
                e.Graphics.DrawLine(pen, x + diameter - 1, y + diameter - 1, x + diameter + tip, y + diameter + tip);
            }
        }
    }

    internal sealed class BrandMark : Control {
        internal BrandMark() {
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
            BackColor = Color.Transparent;
        }
        protected override void OnPaint(PaintEventArgs e) {
            int side = Math.Min(Width, Height) - 1;
            if (side < 4) return;
            Draw(e.Graphics, side, UiStyle.Pixels(this, UiStyle.SmallRadius));
        }
        internal static void Draw(Graphics g, int side, int radius) { Draw(g, side, radius, UiStyle.AccentButton); }
        // accent 显式传入时用固定色，导出的图标不随构建机的深/浅色主题漂移。
        internal static void Draw(Graphics g, int side, int radius, Color accent) {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = UiStyle.RoundedRect(new Rectangle(0, 0, side, side), radius))
            using (var fill = new SolidBrush(accent))
                g.FillPath(fill, path);
            // AzurLua's angular monogram, redrawn to read at the mark's smaller size.
            using (var pen = new Pen(UiStyle.OnAccent, side * .075f) {
                StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round
            })
                g.DrawLines(pen, new[] {new PointF(side * .24f, side * .70f), new PointF(side * .24f, side * .34f),
                    new PointF(side * .50f, side * .57f), new PointF(side * .76f, side * .34f), new PointF(side * .76f, side * .70f)});
        }
    }

    internal sealed class StatusLine : Label {
        readonly UiTransition hint = new UiTransition();
        protected override void OnTextChanged(EventArgs e) {
            base.OnTextChanged(e);
            if (!IsHandleCreated || !Visible) return;
            hint.Start(UiStyle.PaneDuration, progress =>
                BackColor = UiStyle.Mix(UiStyle.CanvasBg, UiStyle.AccentSoft, .45f * (1f - progress)));
        }
        protected override void Dispose(bool disposing) {
            if (disposing) hint.Dispose();
            base.Dispose(disposing);
        }
    }

    internal sealed class CloudyMenuRenderer : ToolStripProfessionalRenderer {
        sealed class MenuColors : ProfessionalColorTable {
            public MenuColors() { UseSystemColors = false; }
            public override Color ToolStripDropDownBackground { get { return UiStyle.CardBg; } }
            public override Color MenuBorder { get { return UiStyle.Border; } }
            public override Color ImageMarginGradientBegin { get { return UiStyle.CardBg; } }
            public override Color ImageMarginGradientMiddle { get { return UiStyle.CardBg; } }
            public override Color ImageMarginGradientEnd { get { return UiStyle.CardBg; } }
        }
        internal CloudyMenuRenderer() : base(new MenuColors()) {}
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e) {
            if (!e.Item.Selected) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(2, 1, e.Item.Width - 4, e.Item.Height - 2);
            using (var path = UiStyle.RoundedRect(rect, UiStyle.S(UiStyle.SmallRadius)))
            using (var brush = new SolidBrush(UiStyle.HoverBg)) e.Graphics.FillPath(brush, path);
        }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) {
            e.TextColor = e.Item.Enabled ? UiStyle.TextMain : UiStyle.TextMuted;
            base.OnRenderItemText(e);
        }
    }

    internal sealed class ToggleSwitch : CheckBox {
        float position;
        readonly UiTransition motion = new UiTransition();
        internal ToggleSwitch() {
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
        }
        public override Size GetPreferredSize(Size proposedSize) {
            var text = String.IsNullOrEmpty(Text) ? Size.Empty : TextRenderer.MeasureText(Text, Font);
            return new Size(UiStyle.Pixels(this, 34) + (text.IsEmpty ? 0 : UiStyle.Pixels(this, 8) + text.Width),
                Math.Max(UiStyle.Pixels(this, 24), text.Height));
        }
        protected override void OnCheckedChanged(EventArgs e) {
            float from = position;
            float to = Checked ? 1f : 0f;
            if (IsHandleCreated) motion.Start(UiStyle.HoverDuration, t => { position = from + (to - from) * t; Invalidate(); });
            else position = to;
            base.OnCheckedChanged(e);
        }
        protected override void OnPaint(PaintEventArgs e) {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            // 自绘控件不填满整个客户区时，必须先清背景，否则状态切换会留下上一帧的残影。
            using (var background = new SolidBrush(BackColor)) g.FillRectangle(background, ClientRectangle);

            int w = UiStyle.Pixels(this, 34), h = UiStyle.Pixels(this, 20), inset = UiStyle.Pixels(this, 3);
            var track = new Rectangle(0, (Height - h) / 2, w, h);
            using (var path = UiStyle.RoundedRect(track, h / 2)) {
                using (var fill = new SolidBrush(Enabled ? UiStyle.Mix(UiStyle.TrackOff, UiStyle.AccentButton, position) : UiStyle.GraySoft))
                    g.FillPath(fill, path);
                // 关态底色接近卡片白，加一圈浅描边才看得出开关的边界。
                using (var pen = new Pen(Color.FromArgb(Enabled ? 40 : 34, 15, 23, 42), Math.Max(1f, g.DpiX / 96f)))
                    g.DrawPath(pen, path);
                if (Focused && ShowFocusCues)
                    using (var pen = new Pen(UiStyle.FocusMark)) g.DrawPath(pen, path);
            }
            int knob = h - 2 * inset;
            int left = track.X + inset + (int)Math.Round((w - h) * position);
            var knobRect = new Rectangle(left, track.Y + inset, knob, knob);
            using (var shadow = new SolidBrush(Color.FromArgb(28, 15, 23, 42)))
                g.FillEllipse(shadow, knobRect.X, knobRect.Y + Math.Max(1, UiStyle.Pixels(this, 1)), knob, knob);
            using (var brush = new SolidBrush(UiStyle.OnAccent))
                g.FillEllipse(brush, knobRect);
            using (var pen = new Pen(Color.FromArgb(20, 15, 23, 42), Math.Max(1f, g.DpiX / 96f)))
                g.DrawEllipse(pen, knobRect);
            if (!String.IsNullOrEmpty(Text)) {
                int textLeft = w + UiStyle.Pixels(this, 8);
                TextRenderer.DrawText(g, Text, Font, new Rectangle(textLeft, 0, Math.Max(0, Width - textLeft), Height),
                    Enabled ? ForeColor : UiStyle.TextMuted, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
        }
        protected override void Dispose(bool disposing) {
            if (disposing) motion.Dispose();
            base.Dispose(disposing);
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
            Font = new Font(UiStyle.FontFamily, 9f, FontStyle.Bold);
            Height = UiStyle.S(28);
        }

        public void SetPill(string text, Color bg, Color fg) {
            if(Text==text&&PillBackColor==bg&&PillTextColor==fg)return;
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
        bool hovered, pressed, keyboardPressed;
        float hoverAmount, pressAmount;
        readonly UiTransition hoverMotion = new UiTransition(), pressMotion = new UiTransition();

        public SoftButton() {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            SetStyle(ControlStyles.Selectable, true);
            AccessibleRole = AccessibleRole.PushButton;
            TabStop = true;
            NormalBg = UiStyle.GraySoft;
            HoverBg = UiStyle.PressBg;
            NormalFg = UiStyle.TextMain;
            BorderColor = UiStyle.Border;
            Radius = 999;
            Height = UiStyle.S(36);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            Font = new Font(UiStyle.FontFamily, 9.5f, FontStyle.Regular);
        }

        public void ApplyPalette(Color bg, Color hover, Color fg, bool border, Color borderCol) {
            NormalBg = bg;
            HoverBg = hover;
            NormalFg = fg;
            ShowBorder = border;
            BorderColor = borderCol;
            Invalidate();
        }

        internal void UsePrimary() { ApplyPalette(UiStyle.AccentButton, UiStyle.AccentButtonHover, UiStyle.OnAccent, false, Color.Empty); }
        internal void UseSecondary() { ApplyPalette(UiStyle.GraySoft, UiStyle.PressBg, UiStyle.TextMain, false, Color.Empty); }
        internal void UseQuiet() { ApplyPalette(Color.Transparent, UiStyle.HoverBg, UiStyle.TextMain, false, Color.Empty); }

        public void FitWidth(int minWidth = 76, int padX = 24) {
            var sz = TextRenderer.MeasureText(Text ?? "", Font);
            Width = Math.Max(UiStyle.S(minWidth), sz.Width + UiStyle.S(padX));
        }

        void Hover(bool value) {
            if (hovered == value) return;
            hovered = value;
            float from = hoverAmount;
            hoverMotion.Start(UiStyle.HoverDuration, t => { hoverAmount = from + ((value ? 1f : 0f) - from) * t; Invalidate(); });
        }
        void Press(bool value) {
            if (pressed == value) return;
            pressed = value;
            float from = pressAmount;
            pressMotion.Start(UiStyle.PressDuration, t => { pressAmount = from + ((value ? 1f : 0f) - from) * t; Invalidate(); });
        }
        protected override void OnMouseEnter(EventArgs e) { Hover(true); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { Hover(false); Press(false); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) Press(true); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { Press(false); base.OnMouseUp(e); }
        protected override void OnMouseCaptureChanged(EventArgs e) { if (!Capture) Press(false); base.OnMouseCaptureChanged(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { keyboardPressed = false; Press(false); Invalidate(); base.OnLostFocus(e); }
        protected override bool IsInputKey(Keys keyData) {
            return keyData == Keys.Enter || keyData == Keys.Space || base.IsInputKey(keyData);
        }
        protected override void OnKeyDown(KeyEventArgs e) {
            if (e.KeyData == Keys.Space || e.KeyData == Keys.Enter) {
                keyboardPressed = true;
                Press(true);
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }
        protected override void OnKeyPress(KeyPressEventArgs e) {
            if (keyboardPressed && (e.KeyChar == ' ' || e.KeyChar == '\r')) e.Handled = true;
            base.OnKeyPress(e);
        }
        protected override void OnKeyUp(KeyEventArgs e) {
            if (keyboardPressed && (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)) {
                keyboardPressed = false;
                Press(false);
                e.Handled = true;
                OnClick(EventArgs.Empty);
            }
            base.OnKeyUp(e);
        }
        protected override void Dispose(bool disposing) {
            if (disposing) { hoverMotion.Dispose(); pressMotion.Dispose(); }
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e) {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            // 按下时整体内缩，先清背景，避免边缘残留上一帧的颜色。
            using (var background = new SolidBrush(Parent != null ? Parent.BackColor : BackColor))
                e.Graphics.FillRectangle(background, ClientRectangle);
            float press = UiStyle.MotionEnabled ? pressAmount : 0f;
            int x = (int)Math.Round(Width * .02f * press), y = (int)Math.Round(Height * .02f * press);
            var rect = new Rectangle(x, y, Width - 2 * x - 1, Height - 2 * y - 1);
            if (rect.Width <= 0 || rect.Height <= 0) return;
            Color surface = Parent == null ? UiStyle.CardBg : Parent.BackColor;
            Color bg = !Enabled ? UiStyle.GraySoft : UiStyle.Mix(
                NormalBg.A == 0 ? surface : NormalBg, HoverBg, Math.Max(hoverAmount, pressAmount));
            Color fg = !Enabled ? UiStyle.TextMuted : NormalFg;
            using (var path = UiStyle.RoundedRect(rect, Math.Min(rect.Height / 2, UiStyle.Pixels(this, Math.Min(Radius, UiStyle.DialogRadius)))))
            using (var brush = new SolidBrush(bg)) {
                e.Graphics.FillPath(brush, path);
                if (ShowBorder || (Focused && ShowFocusCues)) {
                    using (var pen = new Pen(Focused && ShowFocusCues ? UiStyle.FocusMark : BorderColor, 1f))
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
        internal const int RowHeight = 56;
        const int MouseMoveMessage = 0x0200;
        const int LeftButtonUpMessage = 0x0202;
        const int LeftButtonFlag = 0x0001;
        [StructLayout(LayoutKind.Sequential)]
        struct NativeRect { public int Left, Top, Right, Bottom; }
        [DllImport("user32.dll")]
        static extern bool InvalidateRect(IntPtr window, ref NativeRect bounds, bool erase);
        public event Action<Mod, bool> ModToggled;
        public event Action<int, int> ModMoved;
        public bool AllowReorder = true;
        int hoverIndex = -1;
        int departingHover = -1;
        float hoverLevel, departingLevel;
        int dragFrom = -1, dragTo = -1;
        Point dragStart, dragPointer, previewAnchor;
        bool dragging;
        DragCardWindow dragCard;
        readonly Timer scrollTimer = new Timer { Interval = 90 };
        readonly UiTransition hoverMotion = new UiTransition();
        readonly Font titleFont = new Font(UiStyle.FontFamily, 10f, FontStyle.Bold);
        readonly Font subFont = new Font(UiStyle.FontFamily, 8.5f, FontStyle.Regular);
        readonly Font pillFont = new Font(UiStyle.FontFamily, 8.5f, FontStyle.Bold);

        public ModListBox() {
            DrawMode = DrawMode.OwnerDrawFixed;
            ItemHeight = UiStyle.Pixels(this,RowHeight);
            BorderStyle = BorderStyle.None;
            BackColor = UiStyle.CardBg;
            IntegralHeight = false;
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            scrollTimer.Tick += (s, e) => ScrollDuringDrag();
            UiStyle.ThemeScrollbars(this);
        }

        internal void CancelDrag() {
            if (dragFrom < 0) return;
            int source = dragFrom, target = dragTo;
            scrollTimer.Stop();
            if (dragCard != null) {
                dragCard.DestroyHandle();
                dragCard = null;
            }
            dragFrom = -1; dragTo = -1; dragging = false; Cursor = Cursors.Default;
            SetHoverIndex(-1);
            InvalidateRow(source);
            InvalidateRow(target);
        }

        protected override void WndProc(ref Message m) {
            if (dragFrom >= 0 && m.Msg == LeftButtonUpMessage) {
                // 原生 ListBox 会在 OnMouseUp 之前释放捕获，先记录落点。
                int from = dragFrom;
                int to = dragging ? DropIndex(MousePoint(m.LParam).Y) : from;
                CancelDrag();
                if (to >= 0 && to != from) RaiseMove(from, to);
            } else if (dragFrom >= 0 && m.Msg == MouseMoveMessage &&
                       (m.WParam.ToInt64() & LeftButtonFlag) != 0) {
                dragPointer = MousePoint(m.LParam);
                Size threshold = SystemInformation.DragSize;
                if (!dragging && (Math.Abs(dragPointer.Y - dragStart.Y) >= Math.Max(4, threshold.Height / 2) ||
                                  Math.Abs(dragPointer.X - dragStart.X) >= Math.Max(4, threshold.Width / 2))) {
                    dragging = true;
                    ShowDragCard();
                    scrollTimer.Start();
                    SetHoverIndex(-1);
                    InvalidateRow(dragFrom);
                }
                if (dragging) {
                    if (dragCard != null) dragCard.Move(PointToScreen(Point.Subtract(dragPointer, (Size)previewAnchor)));
                    UpdateDropIndex(dragPointer.Y);
                    return;
                }
            }
            base.WndProc(ref m);
        }

        static Point MousePoint(IntPtr lParam) {
            long position = lParam.ToInt64();
            return new Point(unchecked((short)position), unchecked((short)(position >> 16)));
        }

        int DropIndex(int y) {
            if (Items.Count == 0 || ClientSize.Height == 0) return -1;
            y = Math.Max(0, Math.Min(ClientSize.Height - 1, y));
            int index = IndexFromPoint(new Point(0, y));
            return index < 0 ? Items.Count - 1 : index;
        }

        void UpdateDropIndex(int y) {
            int target = DropIndex(y);
            if (target == dragTo) return;
            int previous = dragTo;
            dragTo = target;
            InvalidateRow(previous);
            InvalidateRow(target);
        }

        void ScrollDuringDrag() {
            int edge = Math.Min(ItemHeight / 2, ClientSize.Height / 3);
            if (dragPointer.Y < edge && TopIndex > 0) TopIndex--;
            else if (dragPointer.Y >= ClientSize.Height - edge && GetItemRectangle(Items.Count - 1).Top >= ClientSize.Height)
                TopIndex++;
            UpdateDropIndex(dragPointer.Y);
        }

        protected override void OnMouseMove(MouseEventArgs e) {
            SetHoverIndex(IndexFromPoint(e.Location));
            base.OnMouseMove(e);
        }

        void SetHoverIndex(int index) {
            if (index == hoverIndex) return;
            int previous = hoverIndex;
            int stale = departingHover;
            float startIn = index == stale ? departingLevel : 0f;
            float startOut = hoverLevel;
            departingHover = previous;
            hoverIndex = index;
            if (stale != index && stale != previous) InvalidateRow(stale);
            hoverMotion.Start(UiStyle.HoverDuration, t => {
                hoverLevel = startIn + (1f - startIn) * t;
                departingLevel = startOut * (1f - t);
                InvalidateRow(previous);
                InvalidateRow(index);
                if (t >= 1f) departingHover = -1;
            });
        }

        internal void ResetRowHover() {
            hoverMotion.Stop();
            hoverIndex = departingHover = -1;
            hoverLevel = departingLevel = 0f;
        }

        void InvalidateRow(int index) {
            if (!IsHandleCreated || index < 0 || index >= Items.Count) return;
            Rectangle bounds = Rectangle.Intersect(ClientRectangle, GetItemRectangle(index));
            if (bounds.Width <= 0 || bounds.Height <= 0) return;
            var native = new NativeRect { Left = bounds.Left, Top = bounds.Top, Right = bounds.Right, Bottom = bounds.Bottom };
            InvalidateRect(Handle, ref native, false);
        }

        // 交给消息队列处理：移动会重建列表项，不能在鼠标/键盘消息里直接改。
        void RaiseMove(int from, int to) {
            if (!IsHandleCreated) return;
            object source = Items[from], target = Items[to];
            BeginInvoke(new Action(() => {
                if (ModMoved != null && AllowReorder && from < Items.Count && to < Items.Count &&
                    ReferenceEquals(source, Items[from]) && ReferenceEquals(target, Items[to]))
                    ModMoved(from, to);
            }));
        }

        protected override void OnKeyDown(KeyEventArgs e) {
            if (e.KeyCode == Keys.Escape && dragFrom >= 0) { CancelDrag(); e.SuppressKeyPress = true; return; }
            if (ModMoved != null && AllowReorder && e.Control && (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down)) {
                int from = SelectedIndex, to = from + (e.KeyCode == Keys.Up ? -1 : 1);
                if (from >= 0 && to >= 0 && to < Items.Count) {
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    RaiseMove(from, to);
                    return;
                }
            }
            base.OnKeyDown(e);
        }

        protected override void OnMouseCaptureChanged(EventArgs e) {
            if (!Capture) CancelDrag();
            base.OnMouseCaptureChanged(e);
        }

        protected override void OnVisibleChanged(EventArgs e) {
            if (!Visible) CancelDrag();
            base.OnVisibleChanged(e);
        }

        protected override void Dispose(bool disposing) {
            if (disposing) {
                CancelDrag();
                hoverMotion.Dispose();
                scrollTimer.Dispose();
                titleFont.Dispose();
                subFont.Dispose();
                pillFont.Dispose();
            }
            base.Dispose(disposing);
        }

        protected override void OnMouseLeave(EventArgs e) {
            SetHoverIndex(-1);
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e) {
            int idx = IndexFromPoint(e.Location);
            if (idx >= 0 && idx < Items.Count && e.Button == MouseButtons.Left) {
                SelectedIndex = idx;
                if (CheckBoxBounds(GetItemRectangle(idx)).Contains(e.Location)) {
                    var row = Items[idx] as ModRowItem;
                    if (row != null && ModToggled != null)
                        ModToggled(row.Mod, !row.Mod.Enabled);
                    return;
                }
                // 勾选框以外的区域按下即进入「可能拖动」状态，移动超过阈值才算真正拖动。
                dragFrom = AllowReorder ? idx : -1;
                dragStart = e.Location;
                dragTo = -1;
                dragging = false;
            }
            base.OnMouseDown(e);
        }

        protected override void OnDrawItem(DrawItemEventArgs e) {
            if (e.Index < 0 || e.Index >= Items.Count || e.Bounds.Width <= 0 || e.Bounds.Height <= 0) return;
            var row = Items[e.Index] as ModRowItem;
            if (row == null) return;

            // Windows owner-draw 的列表不会使用 WinForms 控件自身的双缓冲。
            using (var buffer = BufferedGraphicsManager.Current.Allocate(e.Graphics, e.Bounds)) {
                buffer.Graphics.ResetTransform();
                DrawItemRow(buffer.Graphics, row, e.Index, e.State, new Rectangle(Point.Empty, e.Bounds.Size));
                buffer.Render(e.Graphics);
            }
        }

        void DrawItemRow(Graphics g, ModRowItem row, int index, DrawItemState state, Rectangle bounds) {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            bool selected = (state & DrawItemState.Selected) == DrawItemState.Selected;
            bool lifted = dragging && dragCard != null && index == dragFrom;
            float hover = dragging ? 0f : index == hoverIndex ? hoverLevel : index == departingHover ? departingLevel : 0f;
            g.Clear(UiStyle.CardBg);
            var rowSurface = Rectangle.Inflate(bounds, -UiStyle.Pixels(this, 2), -UiStyle.Pixels(this, 2));
            if (lifted || selected || hover > 0f)
                using (var path = UiStyle.RoundedRect(rowSurface, UiStyle.Pixels(this, UiStyle.RowRadius)))
                using (var brush = new SolidBrush(lifted ? UiStyle.GraySoft : selected ? UiStyle.SelectedBg : UiStyle.Mix(UiStyle.CardBg, UiStyle.HoverBg, hover)))
                    g.FillPath(brush, path);
            if (lifted) return;

            DrawRowContent(g, row, bounds, selected);

            // 落点：目标行上沿或下沿的细强调线，两端加小方块收头。
            if (dragging && dragTo == index && dragTo != dragFrom) {
                bool below = dragTo > dragFrom;
                int y = below ? bounds.Bottom - UiStyle.Pixels(this, 3) : bounds.Y + 1;
                int lw = Math.Max(1, bounds.Width - UiStyle.Pixels(this, 24));
                int x = bounds.X + UiStyle.Pixels(this, 12);
                int d = Math.Max(3, UiStyle.Pixels(this, 5));
                using (var line = new SolidBrush(Color.FromArgb(235, UiStyle.Accent))) {
                    g.FillRectangle(line, x, y, lw, Math.Max(2, UiStyle.Pixels(this, 2)));
                    g.FillEllipse(line, x, y - (d - 2) / 2, d, d);
                }
            }
        }

        void ShowDragCard() {
            var owner = FindForm();
            var row = Items[dragFrom] as ModRowItem;
            Rectangle source = GetItemRectangle(dragFrom);
            if (owner == null || row == null || source.Width < 2 || source.Height < 2) return;

            const float scale = 1.04f;
            int padding = UiStyle.Pixels(this, 16);
            int radius = UiStyle.Pixels(this, UiStyle.RowRadius);
            var card = new Rectangle(padding, padding, (int)Math.Round(source.Width * scale), (int)Math.Round(source.Height * scale));
            // 右移一小段，让浮层下方的插入线在列表左缘仍然可见。
            previewAnchor = new Point(card.X + (int)Math.Round((dragStart.X - source.X) * scale) - UiStyle.Pixels(this, 38),
                                      card.Y + (int)Math.Round((dragStart.Y - source.Y) * scale));

            using (var display = CreateGraphics())
            using (var preview = new Bitmap(card.Width + padding * 2, card.Height + padding * 2, PixelFormat.Format32bppPArgb)) {
                preview.SetResolution(display.DpiX, display.DpiY);
                using (var graphics = Graphics.FromImage(preview))
                    if (!DrawDragCard(graphics, display, row, source.Size, card, radius)) return;
                dragCard = DragCardWindow.Show(owner.Handle, preview, PointToScreen(Point.Subtract(dragPointer, (Size)previewAnchor)));
            }
        }

        bool DrawDragCard(Graphics graphics, Graphics display, ModRowItem row, Size source, Rectangle card, int radius) {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var shadow = card;
            shadow.Offset(0, UiStyle.Pixels(this, 4));
            int darkSpread = UiStyle.Pixels(this, 4);
            for (int spread = UiStyle.Pixels(this, 10); spread >= 0; spread--) {
                using (var path = UiStyle.RoundedRect(Rectangle.Inflate(shadow, spread, spread), radius + spread))
                using (var brush = new SolidBrush(Color.FromArgb(spread < darkSpread ? 10 : 3, UiStyle.Shadow)))
                    graphics.FillPath(brush, path);
            }
            using (var path = UiStyle.RoundedRect(card, radius))
            using (var fill = new SolidBrush(UiStyle.CardBg))
            using (var border = new Pen(UiStyle.Border)) {
                graphics.FillPath(fill, path);
                var contentBounds = new Rectangle(card.X + (card.Width - source.Width) / 2,
                    card.Y + (card.Height - source.Height) / 2, source.Width, source.Height);
                // 用与列表兼容的 GDI 表面绘制 ClearType，再按原像素复制到浮层。
                using (var content = DragCardWindow.RenderOpaque(display, source, rowGraphics => {
                    rowGraphics.Clear(UiStyle.CardBg);
                    rowGraphics.SmoothingMode = SmoothingMode.AntiAlias;
                    rowGraphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
                    DrawRowContent(rowGraphics, row, new Rectangle(Point.Empty, source));
                })) {
                    if (content == null) return false;
                    content.SetResolution(graphics.DpiX, graphics.DpiY);
                    var state = graphics.Save();
                    graphics.SetClip(path);
                    graphics.DrawImageUnscaled(content, contentBounds.Location);
                    graphics.Restore(state);
                }
                graphics.DrawPath(border, path);
            }
            return true;
        }

        Rectangle CheckBoxBounds(Rectangle row) {
            int cbSize = UiStyle.Pixels(this,18);
            return new Rectangle(row.X + UiStyle.Pixels(this,18), row.Y + (row.Height - cbSize) / 2, cbSize, cbSize);
        }

        void DrawRowContent(Graphics g, ModRowItem row, Rectangle b, bool selected = false) {
            // 自定义圆角复选框
            var cbRect = CheckBoxBounds(b);
            using (var cbPath = UiStyle.RoundedRect(cbRect, UiStyle.Pixels(this, UiStyle.SmallRadius))) {
                if (row.Mod.Enabled) {
                    using (var fill = new SolidBrush(UiStyle.AccentButton))
                        g.FillPath(fill, cbPath);
                    using (var pen = new Pen(UiStyle.OnAccent, 1.7f * g.DpiX / 96f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }) {
                        g.DrawLines(pen, new[] {
                            new Point(cbRect.X + UiStyle.Pixels(this,5), cbRect.Y + UiStyle.Pixels(this,10)),
                            new Point(cbRect.X + UiStyle.Pixels(this,9), cbRect.Y + UiStyle.Pixels(this,14)),
                            new Point(cbRect.X + UiStyle.Pixels(this,15), cbRect.Y + UiStyle.Pixels(this,6))
                        });
                    }
                } else {
                    using (var fill = new SolidBrush(selected ? UiStyle.SelectedBg : UiStyle.CardBg))
                        g.FillPath(fill, cbPath);
                    using (var pen = new Pen(UiStyle.Mix(UiStyle.Border, UiStyle.TextMuted, .45f), 1.15f))
                        g.DrawPath(pen, cbPath);
                }
            }

            // 右侧状态胶囊
            string st = row.StatusText ?? "等待运行时";
            Color pillFg = UiStyle.TextMuted;
            if (row.RawState == "active" || row.RawState == "ready" || row.RawState == "running") {
                pillFg = UiStyle.GreenText;
            } else if (row.RawState == "failed" || row.RawState == "stop_failed" || row.RawState == "blocked") {
                pillFg = UiStyle.RedText;
            } else if (!String.IsNullOrEmpty(row.RawState) && row.RawState != "disabled") {
                pillFg = UiStyle.AccentInk;
            }
            var stSize = TextRenderer.MeasureText(st, pillFont);
            int pillW = Math.Max(UiStyle.Pixels(this,68), stSize.Width + UiStyle.Pixels(this,18));
            int pillH = UiStyle.Pixels(this,24);
            var pillRect = new Rectangle(b.Right - pillW - UiStyle.Pixels(this,16), b.Y + (b.Height - pillH) / 2, pillW, pillH);
            TextRenderer.DrawText(g, st, pillFont, pillRect, pillFg,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);

            // 中间文字区
            int textX = b.X + UiStyle.Pixels(this,49);
            int textW = Math.Max(UiStyle.Pixels(this,80), pillRect.X - textX - UiStyle.Pixels(this,12));
            var titleRect = new Rectangle(textX, b.Y + UiStyle.Pixels(this,7), textW, UiStyle.Pixels(this,23));
            var subRect = new Rectangle(textX, b.Y + UiStyle.Pixels(this,30), textW, UiStyle.Pixels(this,18));
            TextRenderer.DrawText(g, row.Mod.Name, titleFont, titleRect, selected ? UiStyle.AccentInk : UiStyle.TextMain,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
            string subText = row.Mod.Id + "  ·  v" + row.Mod.Version;
            TextRenderer.DrawText(g, subText, subFont, subRect, UiStyle.TextMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        }
    }

    internal sealed class DragCardWindow : NativeWindow {
        internal const string WindowCaption = "AzurLua Drag Preview";
        const int Popup = unchecked((int)0x80000000);
        const int Layered = 0x80000, Transparent = 0x20, ToolWindow = 0x80, NoActivate = 0x08000000;
        const uint NoSize = 0x0001, NoZOrder = 0x0004, NoActivatePosition = 0x0010, ShowWindow = 0x0040;

        [StructLayout(LayoutKind.Sequential)]
        struct Blend {
            public byte Operation, Flags, Opacity, AlphaFormat;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct BitmapHeader {
            public uint Size;
            public int Width, Height;
            public ushort Planes, BitsPerPixel;
            public uint Compression, ImageSize;
            public int XPixelsPerMeter, YPixelsPerMeter;
            public uint ColorsUsed, ImportantColors;
        }

        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleBitmap(IntPtr dc, int width, int height);
        [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapHeader header,
            uint usage, out IntPtr pixels, IntPtr section, uint offset);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr bitmap);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr bitmap);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr window, IntPtr destination,
            ref Point position, ref Size size, IntPtr source, ref Point origin, int colorKey, ref Blend blend, uint flags);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window, IntPtr insertAfter,
            int x, int y, int width, int height, uint flags);

        internal static Bitmap RenderOpaque(Graphics display, Size size, Action<Graphics> draw) {
            IntPtr screen = display.GetHdc();
            IntPtr dc = IntPtr.Zero, bitmap = IntPtr.Zero, previous = IntPtr.Zero;
            try {
                dc = CreateCompatibleDC(screen);
                bitmap = CreateCompatibleBitmap(screen, size.Width, size.Height);
                if (dc == IntPtr.Zero || bitmap == IntPtr.Zero) return null;
                previous = SelectObject(dc, bitmap);
                if (previous == IntPtr.Zero) return null;
                using (var surface = Graphics.FromHdc(dc))
                    draw(surface);
                SelectObject(dc, previous);
                previous = IntPtr.Zero;
                return Image.FromHbitmap(bitmap);
            } finally {
                if (previous != IntPtr.Zero) SelectObject(dc, previous);
                if (bitmap != IntPtr.Zero) DeleteObject(bitmap);
                if (dc != IntPtr.Zero) DeleteDC(dc);
                display.ReleaseHdc(screen);
            }
        }

        internal static DragCardWindow Show(IntPtr owner, Bitmap image, Point position) {
            var card = new DragCardWindow();
            card.CreateHandle(new CreateParams {
                Caption = WindowCaption, Parent = owner,
                Style = Popup, ExStyle = Layered | Transparent | ToolWindow | NoActivate
            });
            bool shown = false;
            try {
                shown = card.SetImage(image, position);
                if (shown) return card;
                return null;
            } finally {
                if (!shown) card.DestroyHandle();
            }
        }

        bool SetImage(Bitmap image, Point position) {
            IntPtr dc = CreateCompatibleDC(IntPtr.Zero);
            if (dc == IntPtr.Zero) return false;
            IntPtr bitmap = IntPtr.Zero, previous = IntPtr.Zero;
            try {
                // UpdateLayeredWindow 需要预乘 alpha。直接复制像素，保留圆角和阴影的透明度。
                var header = new BitmapHeader {
                    Size = (uint)Marshal.SizeOf(typeof(BitmapHeader)), Width = image.Width, Height = -image.Height,
                    Planes = 1, BitsPerPixel = 32
                };
                IntPtr pixels;
                bitmap = CreateDIBSection(dc, ref header, 0, out pixels, IntPtr.Zero, 0);
                if (bitmap == IntPtr.Zero) return false;
                var bounds = new Rectangle(Point.Empty, image.Size);
                BitmapData data = image.LockBits(bounds, ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
                try {
                    var row = new byte[image.Width * 4];
                    for (int y = 0; y < image.Height; y++) {
                        Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), row, 0, row.Length);
                        Marshal.Copy(row, 0, IntPtr.Add(pixels, y * row.Length), row.Length);
                    }
                } finally {
                    image.UnlockBits(data);
                }
                previous = SelectObject(dc, bitmap);
                if (previous == IntPtr.Zero) return false;
                var size = image.Size;
                var origin = Point.Empty;
                var blend = new Blend { Opacity = 255, AlphaFormat = 1 };
                const uint usePerPixelAlpha = 2;
                return UpdateLayeredWindow(Handle, IntPtr.Zero, ref position, ref size, dc, ref origin, 0, ref blend, usePerPixelAlpha)
                    && SetWindowPos(Handle, IntPtr.Zero, position.X, position.Y, 0, 0, NoSize | NoActivatePosition | ShowWindow);
            } finally {
                if (previous != IntPtr.Zero) SelectObject(dc, previous);
                if (bitmap != IntPtr.Zero) DeleteObject(bitmap);
                DeleteDC(dc);
            }
        }

        internal void Move(Point position) {
            SetWindowPos(Handle, IntPtr.Zero, position.X, position.Y, 0, 0, NoSize | NoZOrder | NoActivatePosition);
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
            ClientSize = new Size(UiStyle.S(604), UiStyle.S(352));
            BackColor = UiStyle.CanvasBg;
            ForeColor = UiStyle.TextMain;
            Font = new Font(UiStyle.FontFamily, 9.5f);

            var heading = new Label { Text = "设置与工具", Location = new Point(UiStyle.S(25), UiStyle.S(16)), AutoSize = true,
                Font = new Font(UiStyle.FontFamily, 15f, FontStyle.Bold) };
            Controls.Add(heading);
            var card = new CardPanel { Location = new Point(UiStyle.S(18), UiStyle.S(52)), Size = new Size(UiStyle.S(568), UiStyle.S(116)),
                Radius = UiStyle.DialogRadius, Padding = new Padding(UiStyle.S(16)) };
            AddPathRow(card, UiStyle.S(17), "游戏 EXE", gameBox, initialGame);
            AddPathRow(card, UiStyle.S(66), "启动器（选填）", launcherBox, initialLauncher);
            Controls.Add(card);

            var toolCard = new CardPanel { Location = new Point(UiStyle.S(18), UiStyle.S(181)), Size = new Size(UiStyle.S(568), UiStyle.S(95)),
                Radius = UiStyle.DialogRadius };
            var toolTitle = new Label { Text = "维护与系统工具", Font = new Font(Font.FontFamily, 9f, FontStyle.Bold), ForeColor = UiStyle.TextSub, Location = new Point(UiStyle.S(16), UiStyle.S(12)), AutoSize = true, BackColor = UiStyle.CardBg };
            toolCard.Controls.Add(toolTitle);

            var flow = new FlowLayoutPanel { Location = new Point(UiStyle.S(14), UiStyle.S(39)), Size = new Size(UiStyle.S(540), UiStyle.S(42)), BackColor = UiStyle.CardBg, WrapContents = false };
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

            var saveBtn = new SoftButton { Text = "保存设置", Location = new Point(UiStyle.S(488), UiStyle.S(292)), Size = new Size(UiStyle.S(98), UiStyle.S(36)), Font = new Font(Font.FontFamily, 9.5f, FontStyle.Bold) };
            saveBtn.UsePrimary();
            saveBtn.Click += (s, e) => { DialogResult = DialogResult.OK; Close(); };
            Controls.Add(saveBtn);

            var cancelBtn = new SoftButton { Text = "关闭", Location = new Point(UiStyle.S(390), UiStyle.S(292)), Size = new Size(UiStyle.S(88), UiStyle.S(36)) };
            cancelBtn.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(cancelBtn);
        }

        void AddPathRow(Control parent, int y, string label, TextBox box, string initial) {
            parent.Controls.Add(new Label { Text = label, Location = new Point(UiStyle.S(16), y + UiStyle.S(6)), Width = UiStyle.S(104), ForeColor = UiStyle.TextSub, BackColor = UiStyle.CardBg });
            box.Text = initial ?? "";
            box.AccessibleName = label;
            parent.Controls.Add(new InputSurface(box) { Location = new Point(UiStyle.S(124), y), Size = new Size(UiStyle.S(338), UiStyle.S(32)), BackColor = UiStyle.CardBg });

            var browse = new SoftButton { Text = "浏览", Location = new Point(UiStyle.S(476), y), Size = new Size(UiStyle.S(72), UiStyle.S(32)) };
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
            if (danger) btn.ApplyPalette(Color.Transparent, UiStyle.RedSoft, UiStyle.RedText, false, Color.Empty);
            else btn.UseQuiet();
            btn.Click += (s, e) => { if (action != null) action(); };
            return btn;
        }
    }

    internal enum SoftMessageKind {
        Info,
        Success,
        Warning
    }

    internal sealed class SoftMessageBox : MonitorDpiForm {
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
                Color fg = kind == SoftMessageKind.Success ? UiStyle.GreenText : (kind == SoftMessageKind.Warning ? UiStyle.AmberText : UiStyle.AccentInk);
                string glyph = kind == SoftMessageKind.Success ? "✓" : (kind == SoftMessageKind.Warning ? "!" : "i");
                using (var b = new SolidBrush(bg))
                    g.FillEllipse(b, 0, 0, Width - 1, Height - 1);
                using (var f = new Font(UiStyle.FontFamily, 13f, FontStyle.Bold))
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
            Font = new Font(UiStyle.FontFamily, 9.5f);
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

            var card = new CardPanel { Location = new Point(UiStyle.S(16), UiStyle.S(14)), Size = new Size(w - UiStyle.S(32), cardH), Radius = UiStyle.DialogRadius };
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
                Font = new Font(UiStyle.FontFamily, 9.5f, FontStyle.Bold)
            };
            if (danger) ok.ApplyPalette(UiStyle.RedSolid, UiStyle.RedHover, UiStyle.OnAccent, false, Color.Empty);
            else ok.UsePrimary();
            ok.Click += (s, e) => { DialogResult = DialogResult.OK; Close(); };
            Controls.Add(ok);

            if (!string.IsNullOrEmpty(cancelText)) {
                var cancel = new SoftButton {
                    Text = cancelText,
                    Size = new Size(UiStyle.S(84), UiStyle.S(34)),
                    Location = new Point(ok.Left - UiStyle.S(94), cardH + UiStyle.S(26)),
                    Font = new Font(UiStyle.FontFamily, 9.5f)
                };
                cancel.UseSecondary();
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
