using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace StartupGuardianUI
{
    public sealed class ThemePalette
    {
        public bool IsDark;

        // Surfaces
        public Color SidebarBg;
        public Color CanvasBg;
        public Color SurfaceBg;
        public Color CardBg;
        public Color CardHoverBg;
        public Color CardSelectedBg;
        public Color CardHighlightTop;
        public Color IconBackdrop;
        public Color NavHoverBg;
        public Color NavActiveBg;
        public Color NavActiveFg;
        public Color SegmentedTrackBg;
        public Color SegmentedThumbBg;
        public Color ScrollTrack;
        public Color ScrollThumb;
        public Color ScrollThumbHover;

        // Borders
        public Color BorderSubtle;
        public Color BorderHover;
        public Color BorderSelected;
        public Color Divider;

        // Text
        public Color TextPrimary;
        public Color TextSecondary;
        public Color TextMuted;

        // Accent & Buttons
        public Color Accent;
        public Color AccentHover;
        public Color AccentText;
        public Color AccentSoftBg;
        public Color AccentSoftText;

        public Color SecondaryBtnBg;
        public Color SecondaryBtnHover;
        public Color SecondaryBtnText;
        public Color SecondaryBtnBorder;

        // Semantic
        public Color SuccessBg;
        public Color SuccessFg;
        public Color SuccessDot;
        public Color InfoBg;
        public Color InfoFg;
        public Color DangerBg;
        public Color DangerFg;
        public Color WarningBg;
        public Color WarningFg;
        public Color NeutralBg;
        public Color NeutralFg;

        // Banner
        public Color BannerBg;
        public Color BannerFg;

        // Privilege
        public Color PrivStdBg;
        public Color PrivStdFg;
        public Color PrivAdminBg;
        public Color PrivAdminFg;

        // Toggle
        public Color ToggleOffTrack;
        public Color ToggleOnTrack;
        public Color ToggleKnob;

        public static readonly ThemePalette Light = new ThemePalette
        {
            IsDark = false,
            SidebarBg = Color.FromArgb(247, 248, 250),
            CanvasBg = Color.FromArgb(255, 255, 255),
            SurfaceBg = Color.FromArgb(255, 255, 255),
            CardBg = Color.FromArgb(255, 255, 255),
            CardHoverBg = Color.FromArgb(248, 250, 252),
            CardSelectedBg = Color.FromArgb(240, 246, 255),
            CardHighlightTop = Color.FromArgb(255, 255, 255),
            IconBackdrop = Color.FromArgb(241, 245, 249),
            NavHoverBg = Color.FromArgb(237, 240, 245),
            NavActiveBg = Color.FromArgb(232, 240, 254),
            NavActiveFg = Color.FromArgb(37, 99, 235),
            SegmentedTrackBg = Color.FromArgb(234, 238, 244),
            SegmentedThumbBg = Color.FromArgb(255, 255, 255),
            ScrollTrack = Color.Transparent,
            ScrollThumb = Color.FromArgb(203, 213, 225),
            ScrollThumbHover = Color.FromArgb(148, 163, 184),

            BorderSubtle = Color.FromArgb(229, 234, 241),
            BorderHover = Color.FromArgb(203, 213, 225),
            BorderSelected = Color.FromArgb(59, 130, 246),
            Divider = Color.FromArgb(234, 238, 244),

            TextPrimary = Color.FromArgb(15, 23, 42),
            TextSecondary = Color.FromArgb(100, 116, 139),
            TextMuted = Color.FromArgb(148, 163, 184),

            Accent = Color.FromArgb(37, 99, 235),
            AccentHover = Color.FromArgb(29, 78, 216),
            AccentText = Color.White,
            AccentSoftBg = Color.FromArgb(239, 246, 255),
            AccentSoftText = Color.FromArgb(37, 99, 235),

            SecondaryBtnBg = Color.FromArgb(248, 250, 252),
            SecondaryBtnHover = Color.FromArgb(241, 245, 249),
            SecondaryBtnText = Color.FromArgb(30, 41, 59),
            SecondaryBtnBorder = Color.FromArgb(226, 232, 240),

            SuccessBg = Color.FromArgb(232, 251, 239),
            SuccessFg = Color.FromArgb(21, 128, 61),
            SuccessDot = Color.FromArgb(34, 197, 94),
            InfoBg = Color.FromArgb(232, 244, 254),
            InfoFg = Color.FromArgb(3, 105, 161),
            DangerBg = Color.FromArgb(254, 236, 236),
            DangerFg = Color.FromArgb(220, 38, 38),
            WarningBg = Color.FromArgb(254, 246, 218),
            WarningFg = Color.FromArgb(180, 83, 9),
            NeutralBg = Color.FromArgb(241, 245, 249),
            NeutralFg = Color.FromArgb(100, 116, 139),

            BannerBg = Color.FromArgb(254, 249, 224),
            BannerFg = Color.FromArgb(146, 64, 14),

            PrivStdBg = Color.FromArgb(241, 245, 249),
            PrivStdFg = Color.FromArgb(71, 85, 105),
            PrivAdminBg = Color.FromArgb(238, 242, 255),
            PrivAdminFg = Color.FromArgb(79, 70, 229),

            ToggleOffTrack = Color.FromArgb(203, 213, 225),
            ToggleOnTrack = Color.FromArgb(37, 99, 235),
            ToggleKnob = Color.White
        };

        public static readonly ThemePalette Dark = new ThemePalette
        {
            IsDark = true,
            SidebarBg = Color.FromArgb(17, 19, 26),
            CanvasBg = Color.FromArgb(12, 14, 19),
            SurfaceBg = Color.FromArgb(20, 23, 31),
            CardBg = Color.FromArgb(22, 25, 34),
            CardHoverBg = Color.FromArgb(28, 32, 44),
            CardSelectedBg = Color.FromArgb(26, 36, 56),
            CardHighlightTop = Color.FromArgb(44, 50, 66),
            IconBackdrop = Color.FromArgb(32, 37, 50),
            NavHoverBg = Color.FromArgb(28, 32, 44),
            NavActiveBg = Color.FromArgb(30, 44, 72),
            NavActiveFg = Color.FromArgb(96, 165, 250),
            SegmentedTrackBg = Color.FromArgb(26, 30, 41),
            SegmentedThumbBg = Color.FromArgb(44, 50, 68),
            ScrollTrack = Color.Transparent,
            ScrollThumb = Color.FromArgb(55, 63, 84),
            ScrollThumbHover = Color.FromArgb(82, 93, 122),

            BorderSubtle = Color.FromArgb(34, 39, 53),
            BorderHover = Color.FromArgb(52, 60, 82),
            BorderSelected = Color.FromArgb(59, 130, 246),
            Divider = Color.FromArgb(30, 35, 48),

            TextPrimary = Color.FromArgb(241, 245, 249),
            TextSecondary = Color.FromArgb(148, 163, 184),
            TextMuted = Color.FromArgb(100, 116, 139),

            Accent = Color.FromArgb(59, 130, 246),
            AccentHover = Color.FromArgb(37, 99, 235),
            AccentText = Color.White,
            AccentSoftBg = Color.FromArgb(28, 46, 84),
            AccentSoftText = Color.FromArgb(147, 197, 253),

            SecondaryBtnBg = Color.FromArgb(26, 30, 41),
            SecondaryBtnHover = Color.FromArgb(36, 42, 57),
            SecondaryBtnText = Color.FromArgb(226, 232, 240),
            SecondaryBtnBorder = Color.FromArgb(44, 51, 68),

            SuccessBg = Color.FromArgb(18, 48, 34),
            SuccessFg = Color.FromArgb(74, 222, 128),
            SuccessDot = Color.FromArgb(34, 197, 94),
            InfoBg = Color.FromArgb(17, 43, 66),
            InfoFg = Color.FromArgb(56, 189, 248),
            DangerBg = Color.FromArgb(58, 22, 28),
            DangerFg = Color.FromArgb(248, 113, 113),
            WarningBg = Color.FromArgb(56, 38, 14),
            WarningFg = Color.FromArgb(251, 191, 36),
            NeutralBg = Color.FromArgb(32, 37, 50),
            NeutralFg = Color.FromArgb(148, 163, 184),

            BannerBg = Color.FromArgb(54, 37, 14),
            BannerFg = Color.FromArgb(253, 224, 71),

            PrivStdBg = Color.FromArgb(32, 37, 50),
            PrivStdFg = Color.FromArgb(148, 163, 184),
            PrivAdminBg = Color.FromArgb(38, 34, 74),
            PrivAdminFg = Color.FromArgb(165, 180, 252),

            ToggleOffTrack = Color.FromArgb(51, 59, 78),
            ToggleOnTrack = Color.FromArgb(59, 130, 246),
            ToggleKnob = Color.White
        };

        public static ThemePalette Get(bool darkMode)
        {
            return darkMode ? Dark : Light;
        }
    }

    public enum VectorIcon
    {
        Shield,
        Apps,
        Terminal,
        Sliders,
        Info,
        Sun,
        Moon,
        Play,
        Pause,
        Refresh,
        Plus,
        Folder,
        Trash
    }

    public static class ThemeHelper
    {
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1 = 19;
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWCP_ROUND = 2;

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        public static void ApplyWindowChrome(Form form, bool dark)
        {
            if (form == null || !form.IsHandleCreated) return;
            try
            {
                int val = dark ? 1 : 0;
                if (DwmSetWindowAttribute(form.Handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref val, sizeof(int)) != 0)
                {
                    DwmSetWindowAttribute(form.Handle, DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1, ref val, sizeof(int));
                }
                int corner = DWMWCP_ROUND;
                DwmSetWindowAttribute(form.Handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref corner, sizeof(int));
            }
            catch { }
        }

        public static GraphicsPath CreateRoundedRect(Rectangle bounds, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            if (radius <= 0 || bounds.Width <= 0 || bounds.Height <= 0)
            {
                path.AddRectangle(bounds);
                return path;
            }
            int d = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void DrawBrandEmblem(Graphics g, Rectangle rect)
        {
            using (GraphicsPath bgPath = CreateRoundedRect(rect, 10))
            using (LinearGradientBrush grad = new LinearGradientBrush(
                rect,
                Color.FromArgb(59, 130, 246),
                Color.FromArgb(79, 70, 229),
                LinearGradientMode.ForwardDiagonal))
            {
                g.FillPath(grad, bgPath);
            }

            // Inner shield outline + checkmark
            float cx = rect.X + rect.Width / 2f;
            float cy = rect.Y + rect.Height / 2f;
            float s = rect.Width * 0.28f;
            using (Pen p = new Pen(Color.White, 2.2f))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                p.LineJoin = LineJoin.Round;
                g.DrawLines(p, new PointF[]
                {
                    new PointF(cx - s * 0.85f, cy + s * 0.05f),
                    new PointF(cx - s * 0.15f, cy + s * 0.72f),
                    new PointF(cx + s * 0.95f, cy - s * 0.65f)
                });
            }
        }

        public static void DrawIcon(Graphics g, VectorIcon icon, RectangleF r, Color color, float stroke = 1.6f)
        {
            using (Pen pen = new Pen(color, stroke))
            using (SolidBrush br = new SolidBrush(color))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;

                float x = r.X, y = r.Y, w = r.Width, h = r.Height;
                float cx = x + w / 2f, cy = y + h / 2f;

                switch (icon)
                {
                    case VectorIcon.Apps:
                        float box = w * 0.36f;
                        float gap = w * 0.14f;
                        float ox = x + (w - box * 2 - gap) / 2f;
                        float oy = y + (h - box * 2 - gap) / 2f;
                        g.DrawRectangle(pen, ox, oy, box, box);
                        g.DrawRectangle(pen, ox + box + gap, oy, box, box);
                        g.DrawRectangle(pen, ox, oy + box + gap, box, box);
                        g.DrawRectangle(pen, ox + box + gap, oy + box + gap, box, box);
                        break;

                    case VectorIcon.Terminal:
                        g.DrawRectangle(pen, x + 1, y + 2, w - 2, h - 4);
                        g.DrawLines(pen, new PointF[]
                        {
                            new PointF(x + w * 0.26f, cy - h * 0.16f),
                            new PointF(x + w * 0.44f, cy),
                            new PointF(x + w * 0.26f, cy + h * 0.16f)
                        });
                        g.DrawLine(pen, x + w * 0.54f, cy + h * 0.16f, x + w * 0.76f, cy + h * 0.16f);
                        break;

                    case VectorIcon.Sliders:
                        float y1 = y + h * 0.28f, y2 = y + h * 0.72f;
                        g.DrawLine(pen, x + 1, y1, x + w - 1, y1);
                        g.DrawLine(pen, x + 1, y2, x + w - 1, y2);
                        g.FillEllipse(br, x + w * 0.26f - 2.5f, y1 - 2.5f, 5f, 5f);
                        g.FillEllipse(br, x + w * 0.68f - 2.5f, y2 - 2.5f, 5f, 5f);
                        break;

                    case VectorIcon.Info:
                        g.DrawEllipse(pen, x + 1, y + 1, w - 2, h - 2);
                        g.FillEllipse(br, cx - 1f, y + h * 0.27f, 2f, 2f);
                        g.DrawLine(pen, cx, y + h * 0.46f, cx, y + h * 0.74f);
                        break;

                    case VectorIcon.Shield:
                        g.DrawPolygon(pen, new PointF[]
                        {
                            new PointF(cx, y + 1),
                            new PointF(x + w - 2, y + h * 0.25f),
                            new PointF(x + w - 2.5f, y + h * 0.58f),
                            new PointF(cx, y + h - 1),
                            new PointF(x + 2.5f, y + h * 0.58f),
                            new PointF(x + 2, y + h * 0.25f)
                        });
                        break;

                    case VectorIcon.Sun:
                        float sr = w * 0.22f;
                        g.DrawEllipse(pen, cx - sr, cy - sr, sr * 2, sr * 2);
                        for (int i = 0; i < 8; i++)
                        {
                            double ang = i * Math.PI / 4.0;
                            float r1 = w * 0.34f, r2 = w * 0.46f;
                            g.DrawLine(pen,
                                cx + (float)(Math.Cos(ang) * r1), cy + (float)(Math.Sin(ang) * r1),
                                cx + (float)(Math.Cos(ang) * r2), cy + (float)(Math.Sin(ang) * r2));
                        }
                        break;

                    case VectorIcon.Moon:
                        using (GraphicsPath mp = new GraphicsPath())
                        {
                            mp.AddArc(x + 1.5f, y + 1.5f, w - 3f, h - 3f, 45, 250);
                            g.DrawPath(pen, mp);
                        }
                        g.DrawArc(pen, cx - w * 0.05f, y + h * 0.05f, w * 0.55f, h * 0.55f, 95, 165);
                        break;

                    case VectorIcon.Play:
                        g.FillPolygon(br, new PointF[]
                        {
                            new PointF(x + w * 0.28f, y + h * 0.18f),
                            new PointF(x + w * 0.82f, cy),
                            new PointF(x + w * 0.28f, y + h * 0.82f)
                        });
                        break;

                    case VectorIcon.Pause:
                        g.DrawLine(pen, x + w * 0.34f, y + h * 0.22f, x + w * 0.34f, y + h * 0.78f);
                        g.DrawLine(pen, x + w * 0.66f, y + h * 0.22f, x + w * 0.66f, y + h * 0.78f);
                        break;

                    case VectorIcon.Refresh:
                        g.DrawArc(pen, x + 2, y + 2, w - 4, h - 4, 30, 290);
                        g.DrawLines(pen, new PointF[]
                        {
                            new PointF(x + w * 0.68f, y + h * 0.14f),
                            new PointF(x + w * 0.86f, y + h * 0.32f),
                            new PointF(x + w * 0.62f, y + h * 0.38f)
                        });
                        break;

                    case VectorIcon.Plus:
                        g.DrawLine(pen, cx, y + h * 0.2f, cx, y + h * 0.8f);
                        g.DrawLine(pen, x + w * 0.2f, cy, x + w * 0.8f, cy);
                        break;

                    case VectorIcon.Folder:
                        g.DrawPolygon(pen, new PointF[]
                        {
                            new PointF(x + 1.5f, y + h * 0.24f),
                            new PointF(x + w * 0.42f, y + h * 0.24f),
                            new PointF(x + w * 0.52f, y + h * 0.36f),
                            new PointF(x + w - 1.5f, y + h * 0.36f),
                            new PointF(x + w - 1.5f, y + h * 0.82f),
                            new PointF(x + 1.5f, y + h * 0.82f)
                        });
                        break;

                    case VectorIcon.Trash:
                        g.DrawLine(pen, x + 2, y + h * 0.26f, x + w - 2, y + h * 0.26f);
                        g.DrawLine(pen, x + w * 0.36f, y + h * 0.15f, x + w * 0.64f, y + h * 0.15f);
                        g.DrawRectangle(pen, x + w * 0.22f, y + h * 0.26f, w * 0.56f, h * 0.58f);
                        break;
                }
            }
        }
    }

    public sealed class ModernButton : Control
    {
        private bool _hover;
        private bool _pressed;

        public Color NormalBg { get; set; }
        public Color HoverBg { get; set; }
        public Color BorderColor { get; set; }
        public bool ShowBorder { get; set; }
        public int CornerRadius { get; set; }
        public VectorIcon? IconType { get; set; }

        public ModernButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            Cursor = Cursors.Hand;
            Font = new Font("Microsoft YaHei UI", 9f);
            CornerRadius = 8;
            Size = new Size(88, 34);
            BackColor = Color.Transparent;
        }

        public void SetColors(Color normalBg, Color hoverBg, Color foreColor, Color borderColor, bool showBorder)
        {
            NormalBg = normalBg;
            HoverBg = hoverBg;
            ForeColor = foreColor;
            BorderColor = borderColor;
            ShowBorder = showBorder;
            Invalidate();
        }

        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; _pressed = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { _pressed = true; Invalidate(); } }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _pressed = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            Color fill = _hover ? HoverBg : NormalBg;
            if (_pressed) fill = ControlPaint.Dark(fill, 0.05f);

            using (GraphicsPath path = ThemeHelper.CreateRoundedRect(rect, CornerRadius))
            using (SolidBrush br = new SolidBrush(fill))
            {
                g.FillPath(br, path);
                if (ShowBorder)
                {
                    using (Pen pen = new Pen(BorderColor))
                        g.DrawPath(pen, path);
                }
            }

            if (IconType.HasValue && !string.IsNullOrEmpty(Text))
            {
                Size txtSz = TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPadding);
                int iconSize = 14;
                int gap = 6;
                int totalW = iconSize + gap + txtSz.Width;
                int startX = Math.Max(8, (Width - totalW) / 2);
                ThemeHelper.DrawIcon(g, IconType.Value, new RectangleF(startX, (Height - iconSize) / 2f, iconSize, iconSize), ForeColor, 1.6f);
                Rectangle txtRect = new Rectangle(startX + iconSize + gap, 0, Width - (startX + iconSize + gap) - 4, Height);
                TextRenderer.DrawText(g, Text, Font, txtRect, ForeColor, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
            else if (IconType.HasValue)
            {
                int iconSize = 15;
                ThemeHelper.DrawIcon(g, IconType.Value, new RectangleF((Width - iconSize) / 2f, (Height - iconSize) / 2f, iconSize, iconSize), ForeColor, 1.7f);
            }
            else
            {
                TextRenderer.DrawText(g, Text, Font, ClientRectangle, ForeColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }
    }

    public sealed class ModernToggle : Control
    {
        private bool _checked;
        private ThemePalette _theme = ThemePalette.Light;

        public event EventHandler CheckedChanged;

        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked == value) return;
                _checked = value;
                Invalidate();
                EventHandler h = CheckedChanged;
                if (h != null) h(this, EventArgs.Empty);
            }
        }

        public ModernToggle()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
            Size = new Size(42, 24);
            Cursor = Cursors.Hand;
            BackColor = Color.Transparent;
        }

        public void SetTheme(ThemePalette theme)
        {
            _theme = theme ?? ThemePalette.Light;
            Invalidate();
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            Checked = !Checked;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle track = new Rectangle(0, 1, Width - 1, Height - 3);
            Color trackColor = _checked ? _theme.ToggleOnTrack : _theme.ToggleOffTrack;
            using (GraphicsPath path = ThemeHelper.CreateRoundedRect(track, track.Height / 2))
            using (SolidBrush br = new SolidBrush(trackColor))
            {
                g.FillPath(br, path);
            }

            int knobSize = track.Height - 6;
            int knobX = _checked ? (track.Right - knobSize - 3) : (track.X + 3);
            int knobY = track.Y + 3;
            using (SolidBrush kbr = new SolidBrush(_theme.ToggleKnob))
            {
                g.FillEllipse(kbr, knobX, knobY, knobSize, knobSize);
            }
        }
    }

    public sealed class ThemeSwitchControl : Control
    {
        private ThemePalette _theme = ThemePalette.Light;
        private int _hoverSide = -1; // 0 = Light, 1 = Dark

        public event Action<bool> DarkModeSelected;

        public ThemeSwitchControl()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
            Size = new Size(168, 34);
            Cursor = Cursors.Hand;
            BackColor = Color.Transparent;
            Font = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Bold);
        }

        public void SetTheme(ThemePalette theme)
        {
            _theme = theme ?? ThemePalette.Light;
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int side = e.X < Width / 2 ? 0 : 1;
            if (side != _hoverSide) { _hoverSide = side; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hoverSide != -1) { _hoverSide = -1; Invalidate(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            bool wantDark = e.X >= Width / 2;
            if (wantDark != _theme.IsDark)
            {
                Action<bool> h = DarkModeSelected;
                if (h != null) h(wantDark);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            Rectangle outer = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath p = ThemeHelper.CreateRoundedRect(outer, 9))
            using (SolidBrush br = new SolidBrush(_theme.SegmentedTrackBg))
            {
                g.FillPath(br, p);
            }

            int half = (Width - 6) / 2;
            Rectangle thumb = new Rectangle(_theme.IsDark ? (3 + half) : 3, 3, half, Height - 6);
            using (GraphicsPath tp = ThemeHelper.CreateRoundedRect(thumb, 7))
            using (SolidBrush tbr = new SolidBrush(_theme.SegmentedThumbBg))
            using (Pen pen = new Pen(_theme.BorderSubtle))
            {
                g.FillPath(tbr, tp);
                g.DrawPath(pen, tp);
            }

            // Light side
            Color lightFg = !_theme.IsDark ? _theme.TextPrimary : (_hoverSide == 0 ? _theme.TextPrimary : _theme.TextSecondary);
            int lx = 3 + (half - 46) / 2;
            ThemeHelper.DrawIcon(g, VectorIcon.Sun, new RectangleF(lx, (Height - 13) / 2f, 13, 13), lightFg, 1.5f);
            TextRenderer.DrawText(g, "日间", Font, new Rectangle(lx + 15, 0, 36, Height), lightFg, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);

            // Dark side
            Color darkFg = _theme.IsDark ? _theme.TextPrimary : (_hoverSide == 1 ? _theme.TextPrimary : _theme.TextSecondary);
            int dx = 3 + half + (half - 46) / 2;
            ThemeHelper.DrawIcon(g, VectorIcon.Moon, new RectangleF(dx, (Height - 13) / 2f, 13, 13), darkFg, 1.5f);
            TextRenderer.DrawText(g, "夜间", Font, new Rectangle(dx + 15, 0, 36, Height), darkFg, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        }
    }

    public sealed class NavItemButton : Control
    {
        private bool _hover;
        private bool _active;
        private ThemePalette _theme = ThemePalette.Light;

        public VectorIcon IconType { get; set; }
        public string BadgeText { get; set; }

        public bool Active
        {
            get { return _active; }
            set { if (_active != value) { _active = value; Invalidate(); } }
        }

        public NavItemButton(string text, VectorIcon icon)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
            Text = text;
            IconType = icon;
            Size = new Size(176, 38);
            Cursor = Cursors.Hand;
            Font = new Font("Microsoft YaHei UI", 9.5f);
            BackColor = Color.Transparent;
        }

        public void SetTheme(ThemePalette theme)
        {
            _theme = theme ?? ThemePalette.Light;
            Invalidate();
        }

        public void SetBadge(string text)
        {
            if (BadgeText != text)
            {
                BadgeText = text;
                Invalidate();
            }
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            if (_active || _hover)
            {
                Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
                using (GraphicsPath p = ThemeHelper.CreateRoundedRect(r, 9))
                using (SolidBrush br = new SolidBrush(_active ? _theme.NavActiveBg : _theme.NavHoverBg))
                {
                    g.FillPath(br, p);
                }
            }

            if (_active)
            {
                // Sleek left accent pill indicator
                Rectangle bar = new Rectangle(0, 9, 3, Height - 18);
                using (GraphicsPath bp = ThemeHelper.CreateRoundedRect(bar, 2))
                using (SolidBrush bbr = new SolidBrush(_theme.Accent))
                {
                    g.FillPath(bbr, bp);
                }
            }

            Color fg = _active ? _theme.NavActiveFg : (_hover ? _theme.TextPrimary : _theme.TextSecondary);
            ThemeHelper.DrawIcon(g, IconType, new RectangleF(14, (Height - 16) / 2f, 16, 16), fg, _active ? 1.8f : 1.5f);

            using (Font f = new Font("Microsoft YaHei UI", 9.5f, _active ? FontStyle.Bold : FontStyle.Regular))
            {
                TextRenderer.DrawText(g, Text, f, new Rectangle(38, 0, Width - 74, Height), fg, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }

            if (!string.IsNullOrEmpty(BadgeText))
            {
                using (Font bf = new Font("Microsoft YaHei UI", 8f, FontStyle.Bold))
                {
                    Size bsz = TextRenderer.MeasureText(BadgeText, bf);
                    int bw = Math.Max(22, bsz.Width + 8);
                    Rectangle br = new Rectangle(Width - bw - 10, (Height - 20) / 2, bw, 20);
                    using (GraphicsPath bp = ThemeHelper.CreateRoundedRect(br, 10))
                    using (SolidBrush bbr = new SolidBrush(_active ? _theme.Accent : _theme.NeutralBg))
                    {
                        g.FillPath(bbr, bp);
                    }
                    TextRenderer.DrawText(g, BadgeText, bf, br, _active ? Color.White : _theme.TextSecondary, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
            }
        }
    }

    public sealed class ThemedMenuRenderer : ToolStripProfessionalRenderer
    {
        private readonly ThemePalette _theme;

        public ThemedMenuRenderer(ThemePalette theme)
            : base(new ThemedColorTable(theme))
        {
            _theme = theme;
            RoundedEdges = false;
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? _theme.TextPrimary : _theme.TextMuted;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int y = e.Item.Height / 2;
            using (Pen pen = new Pen(_theme.Divider))
            {
                e.Graphics.DrawLine(pen, 10, y, e.Item.Width - 10, y);
            }
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = _theme.TextSecondary;
            base.OnRenderArrow(e);
        }

        private sealed class ThemedColorTable : ProfessionalColorTable
        {
            private readonly ThemePalette _t;
            public ThemedColorTable(ThemePalette t) { _t = t; }

            public override Color ToolStripDropDownBackground { get { return _t.SurfaceBg; } }
            public override Color ImageMarginGradientBegin { get { return _t.SurfaceBg; } }
            public override Color ImageMarginGradientMiddle { get { return _t.SurfaceBg; } }
            public override Color ImageMarginGradientEnd { get { return _t.SurfaceBg; } }
            public override Color MenuBorder { get { return _t.BorderSubtle; } }
            public override Color MenuItemBorder { get { return Color.Transparent; } }
            public override Color MenuItemSelected { get { return _t.CardHoverBg; } }
            public override Color MenuItemSelectedGradientBegin { get { return _t.CardHoverBg; } }
            public override Color MenuItemSelectedGradientEnd { get { return _t.CardHoverBg; } }
            public override Color CheckBackground { get { return _t.AccentSoftBg; } }
            public override Color CheckSelectedBackground { get { return _t.AccentSoftBg; } }
            public override Color CheckPressedBackground { get { return _t.AccentSoftBg; } }
        }
    }
}
