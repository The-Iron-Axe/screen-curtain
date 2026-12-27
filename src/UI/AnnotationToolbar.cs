using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace ScreenCurtain
{
    internal enum AnnotationTool { Arrow, Box, Pen, Text }

    internal sealed class AnnotationToolbar : Form
    {
        private readonly FlowLayoutPanel layout = new() { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        private readonly Dictionary<AnnotationTool, Button> tools = new();
        private readonly Button undo;
        private readonly Label hint = new() { AutoSize = true, ForeColor = Color.FromArgb(66, 85, 110) };
        internal readonly TextBox Input = new() { AccessibleName = "标注文字", MaxLength = 256, Visible = false };
        private readonly Action undoStroke;
        internal AnnotationTool Tool { get; private set; }
        internal Color Ink { get; private set; } = Color.FromArgb(238, 55, 63);
        internal void EnableUndo(bool enabled) => undo.Enabled = enabled;

        internal AnnotationToolbar(Rectangle frame, Action undoStroke)
        {
            this.undoStroke = undoStroke;
            Text = "冻结画面标注";
            FormBorderStyle = FormBorderStyle.FixedToolWindow;
            ShowInTaskbar = false;
            TopMost = KeyPreview = true;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            BackColor = Color.White;
            var work = Screen.FromRectangle(frame).WorkingArea;
            float scale = Native.PixelsAt(new Point(frame.Left + frame.Width / 2, frame.Top + frame.Height / 2), 96, 96) / 96f;
            int Px(int n) => (int)Math.Round(n * scale);
            Location = work.Location;
            Padding = new Padding(Px(6));
            layout.MaximumSize = new Size(Math.Max(180, work.Width - Px(48)), 0);
            layout.Margin = Padding.Empty;
            Controls.Add(layout);

            Button Add(string label, Action action)
            {
                var b = new Button { Text = label, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                    FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(239, 243, 249), ForeColor = Color.FromArgb(31, 49, 73),
                    Padding = new Padding(Px(6), Px(3), Px(6), Px(3)), Margin = new Padding(Px(2)) };
                b.FlatAppearance.BorderSize = 0;
                b.Click += (_, _) => action();
                layout.Controls.Add(b);
                return b;
            }
            foreach (var (mode, label) in new[] { (AnnotationTool.Arrow, "箭头"), (AnnotationTool.Box, "矩形"),
                (AnnotationTool.Pen, "画笔"), (AnnotationTool.Text, "文字") })
                tools[mode] = Add(label, () => Choose(mode));

            var colors = new List<Button>();
            foreach (var (color, name) in new[] { (Ink, "红色"), (Color.Gold, "黄色"), (Color.DeepSkyBlue, "蓝色"),
                (Color.White, "白色"), (Color.Black, "黑色") })
            {
                void SelectColor()
                {
                    Ink = color;
                    foreach (var button in colors) button.FlatAppearance.BorderSize = button.BackColor == color ? Px(3) : 1;
                }
                var swatch = Add("", SelectColor);
                swatch.AutoSize = false;
                swatch.AccessibleName = name;
                swatch.BackColor = color;
                swatch.FlatAppearance.BorderColor = Color.FromArgb(83, 113, 153);
                swatch.FlatAppearance.BorderSize = color == Ink ? Px(3) : 1;
                swatch.Size = new Size(Px(22), Px(22));
                swatch.Margin = new Padding(Px(3), Px(6), Px(3), 0);
                colors.Add(swatch);
            }
            undo = Add("撤销", undoStroke);
            var done = Add("完成", Close);
            layout.SetFlowBreak(done, true);
            Input.Width = Px(175);
            Input.PlaceholderText = "输入文字后单击画面";
            hint.Margin = new Padding(Px(5), Px(6), Px(2), Px(3));
            layout.Controls.Add(Input);
            layout.Controls.Add(hint);
            Choose(AnnotationTool.Arrow);
            Shown += (_, _) =>
            {
                int top = frame.Bottom + Px(6);
                if (top + Height > work.Bottom) top = frame.Top - Height - Px(6);
                Location = new Point(Math.Clamp(frame.Left, work.Left, Math.Max(work.Left, work.Right - Width)),
                    Math.Clamp(top, work.Top, Math.Max(work.Top, work.Bottom - Height)));
            };
        }

        internal void Choose(AnnotationTool mode)
        {
            Tool = mode;
            foreach (var (key, button) in tools)
            {
                button.BackColor = key == mode ? Color.FromArgb(26, 105, 199) : Color.FromArgb(239, 243, 249);
                button.ForeColor = key == mode ? Color.White : Color.FromArgb(31, 49, 73);
            }
            Input.Visible = mode == AnnotationTool.Text;
            hint.Text = mode == AnnotationTool.Text ? "单击画面放置文字" : "在画面上拖动绘制    Ctrl+Z 撤销    Esc 完成";
            if (mode == AnnotationTool.Text) Input.Focus();
        }

        private bool HandleCommand(Keys keys)
        {
            if (keys == Keys.Escape) { Close(); return true; }
            if (keys == (Keys.Control | Keys.Z) && (!Input.Focused || Input.TextLength == 0))
            { undoStroke(); return true; }
            return false;
        }
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData) =>
            HandleCommand(keyData) || base.ProcessCmdKey(ref msg, keyData);
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (HandleCommand(e.KeyData)) e.SuppressKeyPress = true;
            else base.OnKeyDown(e);
        }
    }
}
