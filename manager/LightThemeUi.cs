using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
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
        int dragFrom = -1, dragTo = -1;
        Point dragStart, dragPointer, previewAnchor;
        bool dragging;
        DragCardWindow dragCard;
        readonly Timer scrollTimer = new Timer { Interval = 90 };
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
            scrollTimer.Tick += (s, e) => ScrollDuringDrag();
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
            hoverIndex = index;
            InvalidateRow(previous);
            InvalidateRow(index);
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
                scrollTimer.Dispose();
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
            bool hovered = index == hoverIndex && !dragging;
            bool lifted = dragging && dragCard != null && index == dragFrom;
            Color bg = lifted ? UiStyle.CanvasBg : (selected ? UiStyle.SelectedBg : (hovered ? UiStyle.HoverBg : UiStyle.CardBg));
            g.Clear(bg);

            if (lifted) return;

            if (selected) {
                using (var bar = new SolidBrush(UiStyle.Accent))
                    g.FillRectangle(bar, bounds.X, bounds.Y + UiStyle.Pixels(this, 8), UiStyle.Pixels(this, 3), bounds.Height - UiStyle.Pixels(this, 16));
            }

            using (var sep = new Pen(UiStyle.Divider, 1f))
                g.DrawLine(sep, bounds.X + UiStyle.Pixels(this, 16), bounds.Bottom - 1, bounds.Right - UiStyle.Pixels(this, 16), bounds.Bottom - 1);

            DrawRowContent(g, row, bounds);

            // 落点：目标行上沿或下沿的细强调线，两端加小方块收头。
            if (dragging && dragTo == index && dragTo != dragFrom) {
                bool below = dragTo > dragFrom;
                int y = below ? bounds.Bottom - UiStyle.Pixels(this, 3) : bounds.Y + 1;
                int lw = Math.Max(1, bounds.Width - UiStyle.Pixels(this, 24));
                int x = bounds.X + UiStyle.Pixels(this, 12);
                int d = Math.Max(2, UiStyle.Pixels(this, 2));
                using (var line = new SolidBrush(Color.FromArgb(235, UiStyle.Accent))) {
                    g.FillRectangle(line, x, y, lw, Math.Max(2, UiStyle.Pixels(this, 2)));
                    g.FillRectangle(line, x, y - (d - 2) / 2, d, d);
                    g.FillRectangle(line, x + lw - d, y - (d - 2) / 2, d, d);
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
            int radius = UiStyle.Pixels(this, 9);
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
                using (var brush = new SolidBrush(Color.FromArgb(spread < darkSpread ? 14 : 5, UiStyle.TextMain)))
                    graphics.FillPath(brush, path);
            }
            using (var path = UiStyle.RoundedRect(card, radius))
            using (var fill = new SolidBrush(UiStyle.CardBg))
            using (var border = new Pen(Color.FromArgb(125, UiStyle.Accent))) {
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
            int cbSize = UiStyle.Pixels(this,20);
            return new Rectangle(row.X + UiStyle.Pixels(this,18), row.Y + (row.Height - cbSize) / 2, cbSize, cbSize);
        }

        void DrawRowContent(Graphics g, ModRowItem row, Rectangle b) {
            // 自定义圆角复选框
            var cbRect = CheckBoxBounds(b);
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
            var pillRect = new Rectangle(b.Right - pillW - UiStyle.Pixels(this,16), b.Y + (b.Height - pillH) / 2, pillW, pillH);
            using (var pPath = UiStyle.RoundedRect(pillRect, pillH / 2))
            using (var pBrush = new SolidBrush(pillBg))
                g.FillPath(pBrush, pPath);
            TextRenderer.DrawText(g, st, pillFont, pillRect, pillFg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);

            // 中间文字区
            int textX = b.X + UiStyle.Pixels(this,52);
            int textW = Math.Max(UiStyle.Pixels(this,80), pillRect.X - textX - UiStyle.Pixels(this,12));
            var titleRect = new Rectangle(textX, b.Y + UiStyle.Pixels(this,10), textW, UiStyle.Pixels(this,24));
            var subRect = new Rectangle(textX, b.Y + UiStyle.Pixels(this,35), textW, UiStyle.Pixels(this,20));
            TextRenderer.DrawText(g, row.Mod.Name, titleFont, titleRect, UiStyle.TextMain,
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
