using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Runtime.InteropServices;

namespace CourseStudentRegistration.UI
{
    internal static class UiColors
    {
        public static readonly Color Navy = ColorTranslator.FromHtml("#0D3E7C");
        public static readonly Color Blue = ColorTranslator.FromHtml("#1579E6");
        public static readonly Color Cyan = ColorTranslator.FromHtml("#5BAFF9");
        public static readonly Color Background = ColorTranslator.FromHtml("#071B33");
        public static readonly Color Surface = ColorTranslator.FromHtml("#102B4A");
        public static readonly Color SurfaceRaised = ColorTranslator.FromHtml("#17385C");
        public static readonly Color Border = ColorTranslator.FromHtml("#31577C");
        public static readonly Color Text = ColorTranslator.FromHtml("#F3F7FC");
        public static readonly Color Muted = ColorTranslator.FromHtml("#A9BCD2");
        public static readonly Color Green = ColorTranslator.FromHtml("#38C995");
        public static readonly Color Amber = ColorTranslator.FromHtml("#F5B84B");
        public static readonly Color Red = ColorTranslator.FromHtml("#F07878");
    }

    internal sealed class BackdropPanel : Panel
    {
        public BackdropPanel()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Rectangle bounds = ClientRectangle;
            if (bounds.Width <= 0 || bounds.Height <= 0) return;

            using (LinearGradientBrush brush = new LinearGradientBrush(bounds,
                ColorTranslator.FromHtml("#06172B"), ColorTranslator.FromHtml("#0B2A4C"), 35f))
            {
                e.Graphics.FillRectangle(brush, bounds);
            }

            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath glow = new GraphicsPath())
            {
                Rectangle topGlow = new Rectangle(Math.Max(0, bounds.Width - 560), -190, 640, 440);
                glow.AddEllipse(topGlow);
                using (PathGradientBrush light = new PathGradientBrush(glow))
                {
                    light.CenterColor = Color.FromArgb(48, UiColors.Blue);
                    light.SurroundColors = new[] { Color.FromArgb(0, UiColors.Blue) };
                    e.Graphics.FillEllipse(light, topGlow);
                }
            }

            using (SolidBrush soft = new SolidBrush(Color.FromArgb(13, UiColors.Cyan)))
            {
                e.Graphics.FillEllipse(soft, -210, bounds.Height - 300, 430, 430);
            }
        }
    }

    internal sealed class GlassSurface : Panel
    {
        public int CornerRadius { get; set; }
        public Color SurfaceColor { get; set; }
        public Color BorderColor { get; set; }

        public GlassSurface()
        {
            CornerRadius = 16;
            SurfaceColor = UiColors.Surface;
            BorderColor = UiColors.Border;
            DoubleBuffered = true;
            Padding = new Padding(16);
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Rectangle rect = ClientRectangle;
            rect.Width -= 1;
            rect.Height -= 1;
            if (rect.Width <= 0 || rect.Height <= 0) return;

            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = Rounded(rect, CornerRadius))
            using (LinearGradientBrush fill = new LinearGradientBrush(rect,
                ControlPaint.Light(SurfaceColor, 0.06f), SurfaceColor, 90f))
            using (Pen outline = new Pen(BorderColor, 1f))
            {
                e.Graphics.FillPath(fill, path);
                e.Graphics.DrawPath(outline, path);
            }

            using (Pen gloss = new Pen(Color.FromArgb(42, Color.White), 1f))
            {
                e.Graphics.DrawLine(gloss, CornerRadius, 1, Math.Max(CornerRadius, Width - CornerRadius), 1);
            }
        }

        internal static GraphicsPath Rounded(Rectangle rect, int radius)
        {
            int d = Math.Max(2, radius * 2);
            GraphicsPath path = new GraphicsPath();
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    internal sealed class ActionButton : Button
    {
        private bool _hovered;
        private bool _pressed;

        public Color AccentColor { get; set; }
        public bool Quiet { get; set; }

        public ActionButton()
        {
            AccentColor = UiColors.Blue;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            BackColor = UiColors.Blue;
            ForeColor = Color.White;
            Font = new Font("Vazirmatn", 9.5f, FontStyle.Bold);
            Height = 42;
            Cursor = Cursors.Hand;
            Padding = new Padding(14, 0, 14, 0);
            UseVisualStyleBackColor = false;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        }

        protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { _pressed = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle rect = ClientRectangle;
            rect.Inflate(-1, -1);
            Color start = Quiet ? UiColors.SurfaceRaised : AccentColor;
            Color end = Quiet ? UiColors.Surface : ControlPaint.Dark(AccentColor, 0.15f);

            if (!Enabled)
            {
                start = Color.FromArgb(72, 91, 111);
                end = Color.FromArgb(57, 73, 91);
            }
            else if (_pressed)
            {
                start = ControlPaint.Dark(start, 0.16f);
                end = ControlPaint.Dark(end, 0.18f);
            }
            else if (_hovered)
            {
                start = ControlPaint.Light(start, 0.10f);
                end = ControlPaint.Light(end, 0.06f);
            }

            using (GraphicsPath path = GlassSurface.Rounded(rect, 10))
            using (LinearGradientBrush brush = new LinearGradientBrush(rect, start, end, 0f))
            using (Pen border = new Pen(Quiet ? UiColors.Border : Color.FromArgb(100, UiColors.Cyan), 1f))
            {
                e.Graphics.FillPath(brush, path);
                e.Graphics.DrawPath(border, path);
            }

            TextFormatFlags flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding;
            if (RightToLeft == RightToLeft.Yes) flags |= TextFormatFlags.RightToLeft;
            TextRenderer.DrawText(e.Graphics, Text, Font, rect, Enabled ? ForeColor : Color.FromArgb(180, ForeColor), flags);

            if (Focused)
            {
                Rectangle focus = rect;
                focus.Inflate(-4, -4);
                using (GraphicsPath path = GlassSurface.Rounded(focus, 7))
                using (Pen pen = new Pen(Color.FromArgb(190, UiColors.Cyan), 1f) { DashStyle = DashStyle.Dot })
                    e.Graphics.DrawPath(pen, path);
            }
        }
    }


    internal sealed class CueTextBox : TextBox
    {
        private string _cueText;
        private const int EM_SETCUEBANNER = 0x1501;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int message, IntPtr wParam, string lParam);

        public string CueText
        {
            get { return _cueText; }
            set { _cueText = value; if (IsHandleCreated) SendCue(); }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            SendCue();
        }

        private void SendCue()
        {
            if (!string.IsNullOrEmpty(_cueText)) SendMessage(Handle, EM_SETCUEBANNER, (IntPtr)1, _cueText);
        }
    }

    internal sealed class StatValueLabel : Label
    {
        public StatValueLabel()
        {
            AutoSize = false;
            TextAlign = ContentAlignment.MiddleRight;
            ForeColor = UiColors.Text;
            Font = new Font("Vazirmatn", 18f, FontStyle.Bold);
            Dock = DockStyle.Fill;
        }
    }
}
