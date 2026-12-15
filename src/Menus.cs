using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace X14FanControl
{
    /// <summary>Menu bar colours for the classic (light), the gaming (dark) and the forest layout.</summary>
    internal sealed class MenuColors : ProfessionalColorTable
    {
        public readonly Color Bar, Drop, Hover, Border, Text, Muted, Check;

        public MenuColors(ViewLayout layout)
        {
            UseSystemColors = false;
            if (layout == ViewLayout.Forest)
            {
                Bar = Skin.Bar; Drop = Skin.Drop; Hover = Skin.DropHover; Border = Skin.Wood;
                Text = Skin.Text; Muted = Skin.Muted; Check = Skin.Amber;
            }
            else if (layout == ViewLayout.Gaming)
            {
                Bar = G.Back; Drop = G.Panel; Hover = G.PanelHi; Border = G.Line;
                Text = G.Text; Muted = G.Dim; Check = G.Accent;
            }
            else
            {
                Bar = Palette.Panel; Drop = Palette.Panel; Hover = Palette.Hover; Border = Palette.Border;
                Text = Palette.Text; Muted = Palette.Muted; Check = Palette.Accent;
            }
        }

        public override Color MenuStripGradientBegin { get { return Bar; } }
        public override Color MenuStripGradientEnd { get { return Bar; } }
        public override Color ToolStripDropDownBackground { get { return Drop; } }
        public override Color ImageMarginGradientBegin { get { return Drop; } }
        public override Color ImageMarginGradientMiddle { get { return Drop; } }
        public override Color ImageMarginGradientEnd { get { return Drop; } }
        public override Color MenuItemSelected { get { return Hover; } }
        public override Color MenuItemSelectedGradientBegin { get { return Hover; } }
        public override Color MenuItemSelectedGradientEnd { get { return Hover; } }
        public override Color MenuItemPressedGradientBegin { get { return Drop; } }
        public override Color MenuItemPressedGradientMiddle { get { return Drop; } }
        public override Color MenuItemPressedGradientEnd { get { return Drop; } }
        public override Color MenuItemBorder { get { return Hover; } }
        public override Color MenuBorder { get { return Border; } }
        public override Color SeparatorDark { get { return Border; } }
        public override Color SeparatorLight { get { return Drop; } }
        public override Color CheckBackground { get { return Drop; } }
        public override Color CheckSelectedBackground { get { return Hover; } }
        public override Color CheckPressedBackground { get { return Hover; } }
        public override Color ButtonSelectedBorder { get { return Hover; } }
    }

    /// <summary>Draws text, arrows and check marks in the colours of the layout.</summary>
    internal sealed class MenuRenderer : ToolStripProfessionalRenderer
    {
        private readonly MenuColors colors;

        public MenuRenderer(ViewLayout layout) : this(new MenuColors(layout)) { }

        private MenuRenderer(MenuColors colors) : base(colors)
        {
            this.colors = colors;
            RoundedEdges = false;
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? colors.Text : colors.Muted;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = colors.Text;
            base.OnRenderArrow(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            Graphics g = e.Graphics;
            Rectangle r = e.ImageRectangle;
            float k = g.DpiX / 96f;
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var pen = new Pen(colors.Check, 2f * k) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                float x = r.X + r.Width * 0.2f, y = r.Y + r.Height * 0.52f;
                g.DrawLines(pen, new[]
                {
                    new PointF(x, y),
                    new PointF(r.X + r.Width * 0.42f, r.Y + r.Height * 0.74f),
                    new PointF(r.X + r.Width * 0.8f, r.Y + r.Height * 0.28f)
                });
            }
            g.SmoothingMode = old;
        }
    }

    /// <summary>Simple question with one button per answer (button texts in the app's own language).</summary>
    internal static class ChoiceDialog
    {
        /// <summary>Index of the chosen button, or -1 when the dialog was closed.</summary>
        public static int Show(string title, string text, string[] buttons)
        {
            using (var f = new Form())
            {
                f.Text = title;
                f.Font = new Font("Segoe UI", 9.5f);
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.MaximizeBox = false;
                f.MinimizeBox = false;
                f.ShowInTaskbar = true;
                f.StartPosition = FormStartPosition.CenterScreen;
                f.AutoScaleDimensions = new SizeF(96F, 96F);
                f.AutoScaleMode = AutoScaleMode.Dpi;
                f.AutoSize = true;
                f.AutoSizeMode = AutoSizeMode.GrowAndShrink;
                f.Padding = new Padding(18);
                f.Icon = SystemIcons.Warning;

                var flow = new FlowLayoutPanel
                {
                    FlowDirection = FlowDirection.TopDown,
                    AutoSize = true,
                    AutoSizeMode = AutoSizeMode.GrowAndShrink,
                    WrapContents = false
                };
                var label = new Label { Text = text, AutoSize = true, MaximumSize = new Size(520, 0), Margin = new Padding(0, 0, 0, 14) };
                flow.Controls.Add(label);

                int result = -1;
                for (int i = 0; i < buttons.Length; i++)
                {
                    int index = i;
                    var b = new Button
                    {
                        Text = buttons[i],
                        AutoSize = true,
                        MinimumSize = new Size(520, 34),
                        Margin = new Padding(0, 0, 0, 6),
                        TextAlign = ContentAlignment.MiddleLeft,
                        Padding = new Padding(8, 0, 8, 0)
                    };
                    b.Click += delegate { result = index; f.Close(); };
                    flow.Controls.Add(b);
                    if (i == 0) f.AcceptButton = b;
                }
                f.Controls.Add(flow);
                f.ShowDialog();
                return result;
            }
        }
    }
}
