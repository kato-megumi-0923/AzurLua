using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Globalization;
using System.Collections.Generic;
using System.Windows.Forms;

namespace AzLua {
    public class ModUiForm : MonitorDpiForm {
        readonly Store store;
        readonly Mod mod;
        readonly ModUiSchema schema;
        readonly Dictionary<string, Control> editors = new Dictionary<string, Control>();
        readonly Dictionary<string, TrialHotkey> bindings = new Dictionary<string, TrialHotkey>();
        readonly Label status = new Label();
        readonly ToolTip tips = new ToolTip();
        readonly Timer timer = new Timer();
        bool loading;
        string lastMessage = "";

        public ModUiForm(Store value, Mod item, ModUiSchema definition) {
            store = value;
            mod = item;
            schema = definition;
            ModUi.Validate(schema);

            Text = String.IsNullOrEmpty(schema.title) ? mod.Name + " · 配置" : schema.title;
            Icon = AppIconBank.GetIcon();
            Size = new Size(UiStyle.S(620), UiStyle.S(500));
            MinimumSize = new Size(UiStyle.S(520), UiStyle.S(360));
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font(UiStyle.FontFamily, 9.5f);
            BackColor = UiStyle.CanvasBg;
            ForeColor = UiStyle.TextMain;
            AutoScaleMode = AutoScaleMode.None;

            var root = new TableLayoutPanel {
                Dock = DockStyle.Fill,
                Padding = new Padding(UiStyle.S(18), UiStyle.S(16), UiStyle.S(18), UiStyle.S(14)),
                ColumnCount = 1,
                RowCount = 3,
                BackColor = UiStyle.CanvasBg
            };
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, UiStyle.S(46)));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, UiStyle.S(44)));
            Controls.Add(root);

            var card = new CardPanel { Dock = DockStyle.Fill, Radius = UiStyle.DialogRadius, Padding = new Padding(UiStyle.S(20), UiStyle.S(16), UiStyle.S(20), UiStyle.S(14)), Margin = new Padding(0, 0, 0, UiStyle.S(10)) };
            var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = UiStyle.CardBg };
            UiStyle.ThemeScrollbars(scroll);
            var grid = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, Margin = new Padding(0), BackColor = UiStyle.CardBg };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UiStyle.S(190)));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            int row = 0;
            string group = null;
            var headingText = new Label { Text = Text, AutoSize = true, Font = new Font(Font.FontFamily, 15f, FontStyle.Bold),
                ForeColor = UiStyle.TextMain, Margin = new Padding(0, 0, 0, UiStyle.S(10)) };
            grid.Controls.Add(headingText, 0, row++);
            grid.SetColumnSpan(headingText, 2);
            if (!String.IsNullOrEmpty(schema.description)) {
                var hint = new Label {
                    Text = schema.description,
                    AutoSize = true,
                    MaximumSize = new Size(UiStyle.S(520), 0),
                    ForeColor = UiStyle.TextSub,
                    BackColor = UiStyle.CardBg,
                    Padding = new Padding(0, 0, 0, UiStyle.S(14))
                };
                grid.Controls.Add(hint, 0, row++);
                grid.SetColumnSpan(hint, 2);
            }

            foreach (var f in schema.fields) {
                if (!String.IsNullOrEmpty(f.group) && f.group != group) {
                    group = f.group;
                    var heading = new Label {
                        Text = group,
                        AutoSize = true,
                        Font = new Font(Font, FontStyle.Bold),
                        ForeColor = UiStyle.TextMain,
                        BackColor = UiStyle.CardBg,
                        Margin = new Padding(0, UiStyle.S(10), 0, UiStyle.S(8))
                    };
                    grid.Controls.Add(heading, 0, row++);
                    grid.SetColumnSpan(heading, 2);
                }

                var label = new Label {
                    Text = f.label ?? f.key,
                    AutoSize = true,
                    MaximumSize = new Size(UiStyle.S(180), 0),
                    ForeColor = UiStyle.TextMain,
                    BackColor = UiStyle.CardBg,
                    Margin = new Padding(0, UiStyle.S(9), UiStyle.S(8), UiStyle.S(8))
                };

                Control editor;
                if (f.type == "checkbox") {
                    editor = new ToggleSwitch { AutoSize = true, BackColor = UiStyle.CardBg, ForeColor = UiStyle.TextMain, AccessibleName = label.Text };
                } else if (f.type == "number" || f.type == "integer") {
                    string step = f.step.Value.ToString("0.######", CultureInfo.InvariantCulture);
                    int at = step.IndexOf('.');
                    editor = new NumericUpDown {
                        Minimum = (decimal)f.min.Value,
                        Maximum = (decimal)f.max.Value,
                        Increment = (decimal)f.step.Value,
                        DecimalPlaces = f.type == "integer" ? 0 : (at < 0 ? 0 : step.Length - at - 1),
                        Width = UiStyle.S(200),
                        BackColor = UiStyle.CanvasBg,
                        ForeColor = UiStyle.TextMain,
                        BorderStyle = BorderStyle.FixedSingle
                    };
                } else if (f.type == "select") {
                    var select = new ComboBox {
                        DropDownStyle = ComboBoxStyle.DropDownList,
                        Width = UiStyle.S(240),
                        BackColor = UiStyle.CanvasBg,
                        ForeColor = UiStyle.TextMain,
                        FlatStyle = FlatStyle.Flat
                    };
                    select.Items.AddRange(f.options.Cast<object>().ToArray());
                    editor = select;
                } else if (f.type == "hotkey") {
                    var box = new TextBox {
                        ReadOnly = true,
                        ShortcutsEnabled = false,
                        Width = UiStyle.S(240),
                        BackColor = UiStyle.CanvasBg,
                        ForeColor = UiStyle.TextMain,
                        BorderStyle = BorderStyle.FixedSingle
                    };
                    var field = f;
                    box.PreviewKeyDown += (s, e) => e.IsInputKey = true;
                    box.KeyDown += (s, e) => {
                        e.Handled = true;
                        e.SuppressKeyPress = true;
                        if (e.KeyCode == Keys.ControlKey || e.KeyCode == Keys.ShiftKey || e.KeyCode == Keys.Menu ||
                            e.KeyCode == Keys.LWin || e.KeyCode == Keys.RWin) return;
                        try {
                            var key = new TrialHotkey {
                                key = (int)(e.KeyData & Keys.KeyCode),
                                control = (e.KeyData & Keys.Control) != 0,
                                alt = (e.KeyData & Keys.Alt) != 0,
                                shift = (e.KeyData & Keys.Shift) != 0
                            };
                            key.Validate();
                            bindings[field.key] = key;
                            box.Text = key.ToString();
                        } catch (Exception error) { status.Text = error.Message; }
                    };
                    editor = box;
                } else {
                    editor = new TextBox {
                        MaxLength = f.max_length,
                        Width = UiStyle.S(240),
                        BackColor = UiStyle.CanvasBg,
                        ForeColor = UiStyle.TextMain,
                        BorderStyle = BorderStyle.FixedSingle
                    };
                }

                editor.Margin = new Padding(0, UiStyle.S(9), 0, UiStyle.S(8));
                while (grid.RowStyles.Count <= row) grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                grid.RowStyles[row] = new RowStyle(SizeType.Absolute, UiStyle.S(48));
                editors.Add(f.key, editor);
                tips.SetToolTip(editor, f.description ?? f.key);
                tips.SetToolTip(label, f.description ?? f.key);
                grid.Controls.Add(label, 0, row);
                Control editorSurface = editor;
                int editorWidth = editor.Width;
                if (!(editor is ToggleSwitch))
                    editorSurface = new InputSurface(editor) {
                        BackColor = UiStyle.CardBg, Width = editorWidth, Margin = new Padding(0, UiStyle.S(5), 0, UiStyle.S(5))
                    };
                grid.Controls.Add(editorSurface, 1, row++);
            }

            scroll.Controls.Add(grid);
            card.Controls.Add(scroll);
            root.Controls.Add(card, 0, 0);

            status.Dock = DockStyle.Fill;
            status.ForeColor = UiStyle.TextMuted;
            status.Font = new Font(UiStyle.FontFamily, 8.8f);
            status.BackColor = UiStyle.CanvasBg;
            status.TextAlign = ContentAlignment.MiddleLeft;
            root.Controls.Add(status, 0, 1);

            var footer = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = new Padding(0), Padding = new Padding(0, UiStyle.S(4), 0, 0), BackColor = UiStyle.CanvasBg };
            footer.Controls.Add(MakeBtn("保存配置", () => Send(null), true));
            foreach (var action in schema.actions) {
                var captured = action;
                footer.Controls.Add(MakeBtn(captured.label ?? captured.id, () => Send(captured.id), false));
            }
            footer.Controls.Add(MakeBtn("重新读取", Reload, false));
            root.Controls.Add(footer, 0, 2);

            Reload();
            timer.Interval = 800;
            timer.Tick += (s, e) => UpdateState();
            timer.Start();
        }

        protected override void Dispose(bool disposing) {
            if (disposing) { timer.Dispose(); tips.Dispose(); }
            base.Dispose(disposing);
        }

        SoftButton MakeBtn(string text, Action action, bool primary) {
            var b = new SoftButton { Text = text, Height = UiStyle.S(34), Margin = new Padding(0, 0, UiStyle.S(8), 0) };
            b.Font = new Font(UiStyle.FontFamily, 9.5f, primary ? FontStyle.Bold : FontStyle.Regular);
            if (primary) b.UsePrimary();
            else b.UseSecondary();
            b.FitWidth(86, 24);
            b.Click += (s, e) => { try { action(); } catch (Exception error) { status.Text = error.Message; } };
            return b;
        }

        void Reload() {
            loading = true;
            try {
                bool repaired;
                var values = ModUi.Read(store, mod, schema, out repaired);
                foreach (var f in schema.fields) {
                    var editor = editors[f.key];
                    if (f.type == "checkbox") ((CheckBox)editor).Checked = values[f.key] == "true";
                    else if (f.type == "number" || f.type == "integer") ((NumericUpDown)editor).Value = Decimal.Parse(values[f.key], NumberStyles.Float, CultureInfo.InvariantCulture);
                    else if (f.type == "select") ((ComboBox)editor).SelectedItem = f.options.Single(o => o.value == values[f.key]);
                    else if (f.type == "hotkey") { bindings[f.key] = ModUi.ReadKey(values, f.key); editor.Text = bindings[f.key].ToString(); }
                    else editor.Text = values[f.key];
                }
                lastMessage = repaired ? "部分保存值无效，界面已显示默认值；尚未写入配置。" : "配置来自模组自带的 config.ui.json。";
                status.Text = lastMessage;
            } finally { loading = false; }
        }

        Dictionary<string, string> Values() {
            var values = new Dictionary<string, string>();
            foreach (var f in schema.fields) {
                var editor = editors[f.key];
                if (f.type == "checkbox") values[f.key] = ((CheckBox)editor).Checked ? "true" : "false";
                else if (f.type == "number" || f.type == "integer") values[f.key] = ((NumericUpDown)editor).Value.ToString(CultureInfo.InvariantCulture);
                else if (f.type == "select") {
                    var selected = (ModUiOption)((ComboBox)editor).SelectedItem;
                    if (selected == null) throw new Exception("请选择 " + f.label);
                    values[f.key] = selected.value;
                } else if (f.type == "hotkey") ModUi.PutKey(values, f.key, bindings[f.key]);
                else values[f.key] = editor.Text;
            }
            return values;
        }

        void Send(string actionId) {
            if (loading) return;
            var action = actionId == null ? null : schema.actions.Single(a => a.id == actionId);
            ModUi.Save(store, mod, schema, action != null && !action.save_fields ? new Dictionary<string, string>() : Values(), actionId);
            Reload();
            lastMessage = actionId == null ? "配置已保存；模组按原有机制读取。" : "操作已写入，等待模组读取。";
            UpdateState();
        }

        void UpdateState() {
            try {
                var live = store.LiveStatus();
                var entry = live == null || live.mods == null ? null : live.mods.FirstOrDefault(m => m.id == mod.Id);
                status.Text = lastMessage + (entry == null ? "" : "\n" + entry.message);
            } catch { }
        }
    }
}
