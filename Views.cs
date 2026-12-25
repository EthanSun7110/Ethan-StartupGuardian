using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace StartupGuardianUI
{
    public sealed class StatStripPanel : Control
    {
        private ThemePalette _theme = ThemePalette.Light;
        private int _total;
        private int _running;
        private int _elevated;
        private int _missing;

        public StatStripPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = 76;
        }

        public void SetTheme(ThemePalette theme)
        {
            _theme = theme ?? ThemePalette.Light;
            Invalidate();
        }

        public void SetStats(int total, int running, int elevated, int missing)
        {
            if (_total == total && _running == running && _elevated == elevated && _missing == missing) return;
            _total = total;
            _running = running;
            _elevated = elevated;
            _missing = missing;
            Invalidate();
        }

        protected override void OnPaintBackground(PaintEventArgs pevent) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            using (SolidBrush bg = new SolidBrush(_theme.CanvasBg))
                g.FillRectangle(bg, ClientRectangle);

            int gap = 12;
            int cardW = Math.Max(100, (Width - gap * 2) / 3);
            int cardH = Height - 2;

            DrawStatCard(g, new Rectangle(0, 1, cardW, cardH), "守护总数", _total.ToString(), "已托管程序", _theme.Accent, _theme.AccentSoftBg);
            DrawStatCard(g, new Rectangle(cardW + gap, 1, cardW, cardH), "正常运行", _running.ToString(), string.Format("其中高权 {0} 项", _elevated), _theme.SuccessFg, _theme.SuccessBg);
            int thirdX = (cardW + gap) * 2;
            int thirdW = Width - thirdX - 1;
            DrawStatCard(g, new Rectangle(thirdX, 1, thirdW, cardH), "待拉起 / 异常", _missing.ToString(), _missing == 0 ? "全部健康运行" : "等待自动拉起", _missing == 0 ? _theme.TextSecondary : _theme.DangerFg, _missing == 0 ? _theme.NeutralBg : _theme.DangerBg);
        }

        private void DrawStatCard(Graphics g, Rectangle rect, string label, string value, string sub, Color accentFg, Color pillBg)
        {
            using (GraphicsPath path = ThemeHelper.CreateRoundedRect(rect, 12))
            using (SolidBrush br = new SolidBrush(_theme.CardBg))
            using (Pen pen = new Pen(_theme.BorderSubtle))
            {
                g.FillPath(br, path);
                g.DrawPath(pen, path);
            }

            if (_theme.IsDark)
            {
                using (Pen topPen = new Pen(_theme.CardHighlightTop))
                    g.DrawLine(topPen, rect.X + 12, rect.Y + 1, rect.Right - 12, rect.Y + 1);
            }

            using (Font fLabel = new Font("Microsoft YaHei UI", 8.5f))
            using (Font fVal = new Font("Segoe UI", 18f, FontStyle.Bold))
            using (Font fSub = new Font("Microsoft YaHei UI", 8f))
            {
                TextRenderer.DrawText(g, label, fLabel, new Rectangle(rect.X + 16, rect.Y + 11, rect.Width - 32, 18), _theme.TextSecondary, TextFormatFlags.Left | TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(g, value, fVal, new Rectangle(rect.X + 15, rect.Y + 30, 72, 34), _theme.TextPrimary, TextFormatFlags.Left | TextFormatFlags.NoPrefix);

                Size subSz = TextRenderer.MeasureText(sub, fSub);
                int pw = Math.Min(rect.Width - 96, subSz.Width + 12);
                if (pw > 36)
                {
                    Rectangle pill = new Rectangle(rect.Right - pw - 14, rect.Bottom - 31, pw, 20);
                    using (GraphicsPath pp = ThemeHelper.CreateRoundedRect(pill, 10))
                    using (SolidBrush pbr = new SolidBrush(pillBg))
                    {
                        g.FillPath(pbr, pp);
                    }
                    TextRenderer.DrawText(g, sub, fSub, pill, accentFg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                }
            }
        }
    }

    public sealed class AppListPanel : Control
    {
        private readonly Func<string, Icon> _iconProvider;
        private ThemePalette _theme = ThemePalette.Light;
        private List<GuardedEntry> _entries = new List<GuardedEntry>();
        private int _selectedIndex = -1;
        private int _hoverIndex = -1;
        private int _hoverActionIndex = -1; // 0=launch, 1=pause, 2=folder, 3=remove
        private bool _dragHover;
        private int _scrollY;
        private bool _draggingThumb;
        private int _dragStartMouseY;
        private int _dragStartScrollY;
        private bool _hoverScroll;
        private const int ItemHeight = 76;

        public event Action<GuardedEntry> ItemRightClicked;
        public event Action<GuardedEntry> ItemDoubleClicked;
        public event Action<GuardedEntry> QuickLaunchClicked;
        public event Action<GuardedEntry> QuickTogglePauseClicked;
        public event Action<GuardedEntry> QuickOpenFolderClicked;
        public event Action<GuardedEntry> QuickRemoveClicked;

        public GuardedEntry SelectedEntry
        {
            get
            {
                if (_selectedIndex >= 0 && _selectedIndex < _entries.Count)
                    return _entries[_selectedIndex];
                return null;
            }
        }

        public AppListPanel(Func<string, Icon> iconProvider)
        {
            _iconProvider = iconProvider;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            UpdateStyles();
        }

        public void SetTheme(ThemePalette theme)
        {
            _theme = theme ?? ThemePalette.Light;
            Invalidate();
        }

        public void SetDragHover(bool hovering)
        {
            if (_dragHover != hovering)
            {
                _dragHover = hovering;
                Invalidate();
            }
        }

        public void SetEntries(List<GuardedEntry> entries)
        {
            _entries = entries ?? new List<GuardedEntry>();
            if (_selectedIndex >= _entries.Count) _selectedIndex = _entries.Count - 1;
            if (_hoverIndex >= _entries.Count) { _hoverIndex = -1; _hoverActionIndex = -1; }
            ClampScroll();
            Invalidate();
        }

        private int MaxScroll
        {
            get { return Math.Max(0, _entries.Count * ItemHeight - Math.Max(1, ClientSize.Height)); }
        }

        private void ClampScroll()
        {
            int max = MaxScroll;
            if (_scrollY < 0) _scrollY = 0;
            if (_scrollY > max) _scrollY = max;
        }

        private Rectangle GetScrollThumbRect()
        {
            int max = MaxScroll;
            if (max <= 0) return Rectangle.Empty;
            int totalH = _entries.Count * ItemHeight;
            int viewH = Math.Max(1, ClientSize.Height);
            int thumbH = Math.Max(32, (int)((double)viewH * viewH / totalH));
            int trackH = Math.Max(1, viewH - thumbH - 8);
            int thumbY = 4 + (int)((double)_scrollY / max * trackH);
            return new Rectangle(Width - 9, thumbY, 6, thumbH);
        }

        private Rectangle[] GetQuickActionRects(Rectangle card)
        {
            int btnSize = 28;
            int gap = 6;
            int right = card.Right - 14;
            int top = card.Y + (card.Height - btnSize) / 2;
            Rectangle[] rects = new Rectangle[4];
            for (int i = 3; i >= 0; i--)
            {
                rects[i] = new Rectangle(right - btnSize, top, btnSize, btnSize);
                right -= (btnSize + gap);
            }
            return rects;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            ClampScroll();
            Invalidate();
        }

        protected override void OnPaintBackground(PaintEventArgs pevent) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            using (SolidBrush bg = new SolidBrush(_theme.CanvasBg))
                g.FillRectangle(bg, ClientRectangle);

            if (_entries.Count == 0)
            {
                Rectangle emptyBox = new Rectangle(4, 4, Width - 8, Height - 8);
                using (GraphicsPath emptyPath = ThemeHelper.CreateRoundedRect(emptyBox, 14))
                using (Pen dashPen = new Pen(_dragHover ? _theme.Accent : _theme.BorderSubtle, _dragHover ? 2f : 1.2f))
                {
                    dashPen.DashStyle = DashStyle.Dash;
                    g.DrawPath(dashPen, emptyPath);
                }
                using (Font emptyFont = new Font("Microsoft YaHei UI", 10f))
                {
                    TextRenderer.DrawText(
                        g,
                        _dragHover ? "松开鼠标以添加守护项" : "暂无守护项\n直接拖入 .exe 或快捷方式，或点击右上角「添加程序」",
                        emptyFont,
                        ClientRectangle,
                        _dragHover ? _theme.Accent : _theme.TextSecondary,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
                return;
            }

            bool hasScroll = MaxScroll > 0;
            int contentWidth = ClientSize.Width - (hasScroll ? 14 : 0);

            using (Font nameFont = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold))
            using (Font subFont = new Font("Microsoft YaHei UI", 8.5f))
            using (Font badgeFont = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Bold))
            using (Font privFont = new Font("Microsoft YaHei UI", 8f))
            {
                for (int i = 0; i < _entries.Count; i++)
                {
                    int y = i * ItemHeight - _scrollY;
                    if (y + ItemHeight < 0 || y > ClientSize.Height) continue;

                    GuardedEntry entry = _entries[i];
                    Rectangle card = new Rectangle(1, y + 4, contentWidth - 3, ItemHeight - 8);
                    bool isSelected = (i == _selectedIndex);
                    bool isHover = (i == _hoverIndex);

                    Color cardBg = isSelected ? _theme.CardSelectedBg : (isHover ? _theme.CardHoverBg : _theme.CardBg);
                    Color borderColor = isSelected ? _theme.BorderSelected : (isHover ? _theme.BorderHover : _theme.BorderSubtle);

                    using (GraphicsPath path = ThemeHelper.CreateRoundedRect(card, 12))
                    using (SolidBrush cardBrush = new SolidBrush(cardBg))
                    using (Pen borderPen = new Pen(borderColor, isSelected ? 1.4f : 1f))
                    {
                        g.FillPath(cardBrush, path);
                        g.DrawPath(borderPen, path);
                    }

                    if (_theme.IsDark && !isSelected)
                    {
                        using (Pen topPen = new Pen(_theme.CardHighlightTop))
                            g.DrawLine(topPen, card.X + 12, card.Y + 1, card.Right - 12, card.Y + 1);
                    }

                    // Squircle icon container
                    Rectangle iconBox = new Rectangle(card.X + 14, card.Y + (card.Height - 42) / 2, 42, 42);
                    using (GraphicsPath iconPath = ThemeHelper.CreateRoundedRect(iconBox, 10))
                    using (SolidBrush iconBg = new SolidBrush(_theme.IconBackdrop))
                    {
                        g.FillPath(iconBg, iconPath);
                    }
                    Icon appIcon = _iconProvider(entry.TargetPath);
                    if (appIcon != null)
                    {
                        g.DrawIcon(appIcon, new Rectangle(iconBox.X + 7, iconBox.Y + 7, 28, 28));
                    }

                    int rightOccupiedLeft;

                    if (isHover)
                    {
                        // Inline Quick Action Buttons on hover
                        Rectangle[] actions = GetQuickActionRects(card);
                        VectorIcon[] icons = new VectorIcon[]
                        {
                            VectorIcon.Play,
                            entry.IsPaused ? VectorIcon.Play : VectorIcon.Pause,
                            VectorIcon.Folder,
                            VectorIcon.Trash
                        };

                        for (int a = 0; a < 4; a++)
                        {
                            bool aHover = (_hoverActionIndex == a);
                            Color abg = aHover
                                ? (a == 3 ? _theme.DangerBg : _theme.AccentSoftBg)
                                : _theme.SecondaryBtnBg;
                            Color afg = aHover
                                ? (a == 3 ? _theme.DangerFg : _theme.Accent)
                                : _theme.TextSecondary;
                            using (GraphicsPath ap = ThemeHelper.CreateRoundedRect(actions[a], 7))
                            using (SolidBrush abr = new SolidBrush(abg))
                            using (Pen apen = new Pen(_theme.BorderSubtle))
                            {
                                g.FillPath(abr, ap);
                                if (!aHover) g.DrawPath(apen, ap);
                            }
                            ThemeHelper.DrawIcon(g, icons[a], new RectangleF(actions[a].X + 7, actions[a].Y + 7, 14, 14), afg, 1.6f);
                        }
                        rightOccupiedLeft = actions[0].Left - 10;
                    }
                    else
                    {
                        // Status pill + Privilege tag
                        string badgeText;
                        Color badgeFg, badgeBg;
                        GetBadgeStyle(entry.Status, out badgeText, out badgeFg, out badgeBg);

                        Size badgeSize = TextRenderer.MeasureText(badgeText, badgeFont);
                        int pillW = badgeSize.Width + 24;
                        int pillH = 26;
                        Rectangle pillRect = new Rectangle(card.Right - pillW - 14, card.Y + (card.Height - pillH) / 2, pillW, pillH);

                        using (GraphicsPath pillPath = ThemeHelper.CreateRoundedRect(pillRect, pillH / 2))
                        using (SolidBrush pillBrush = new SolidBrush(badgeBg))
                        {
                            g.FillPath(pillBrush, pillPath);
                        }
                        using (SolidBrush dotBrush = new SolidBrush(badgeFg))
                        {
                            g.FillEllipse(dotBrush, pillRect.X + 9, pillRect.Y + (pillH - 6) / 2, 6, 6);
                        }
                        Rectangle badgeTextRect = new Rectangle(pillRect.X + 16, pillRect.Y, pillRect.Width - 20, pillRect.Height);
                        TextRenderer.DrawText(g, badgeText, badgeFont, badgeTextRect, badgeFg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

                        bool effAdmin = entry.EffectiveRequiresAdmin;
                        string privLabel = effAdmin ? "管理员" : "普通权限";
                        if (entry.PrivilegeMode != LaunchPrivilegeMode.Auto) privLabel += "·手动";

                        Size privSize = TextRenderer.MeasureText(privLabel, privFont);
                        int privW = privSize.Width + 14;
                        int privH = 22;
                        Rectangle privRect = new Rectangle(pillRect.Left - privW - 8, card.Y + (card.Height - privH) / 2, privW, privH);
                        Color privBg = effAdmin ? _theme.PrivAdminBg : _theme.PrivStdBg;
                        Color privFg = effAdmin ? _theme.PrivAdminFg : _theme.PrivStdFg;

                        using (GraphicsPath privPath = ThemeHelper.CreateRoundedRect(privRect, 6))
                        using (SolidBrush privBrush = new SolidBrush(privBg))
                        {
                            g.FillPath(privBrush, privPath);
                        }
                        TextRenderer.DrawText(g, privLabel, privFont, privRect, privFg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

                        rightOccupiedLeft = privRect.Left - 12;
                    }

                    int textLeft = iconBox.Right + 14;
                    int textWidth = Math.Max(80, rightOccupiedLeft - textLeft);

                    Rectangle nameRect = new Rectangle(textLeft, card.Y + 12, textWidth, 22);
                    TextRenderer.DrawText(g, entry.DisplayName, nameFont, nameRect, _theme.TextPrimary, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                    string subText = entry.StatusDetail;
                    if (!string.IsNullOrEmpty(entry.TargetPath))
                    {
                        subText = Path.GetFileName(entry.TargetPath) + "  ·  " + entry.StatusDetail;
                    }
                    Rectangle subRect = new Rectangle(textLeft, card.Y + 37, textWidth, 19);
                    Color subColor = (entry.Status == EntryStatus.LauncherWarning) ? _theme.WarningFg : _theme.TextSecondary;
                    TextRenderer.DrawText(g, subText, subFont, subRect, subColor, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                }
            }

            // Custom slim scrollbar thumb
            if (hasScroll)
            {
                Rectangle thumb = GetScrollThumbRect();
                if (!thumb.IsEmpty)
                {
                    using (GraphicsPath tp = ThemeHelper.CreateRoundedRect(thumb, 3))
                    using (SolidBrush tbr = new SolidBrush((_hoverScroll || _draggingThumb) ? _theme.ScrollThumbHover : _theme.ScrollThumb))
                    {
                        g.FillPath(tbr, tp);
                    }
                }
            }

            if (_dragHover)
            {
                Rectangle overlay = new Rectangle(2, 2, Width - 5, Height - 5);
                using (GraphicsPath path = ThemeHelper.CreateRoundedRect(overlay, 12))
                using (Pen pen = new Pen(_theme.Accent, 2f))
                {
                    pen.DashStyle = DashStyle.Dash;
                    g.DrawPath(pen, path);
                }
            }
        }

        private int HitTest(Point pt)
        {
            if (MaxScroll > 0 && pt.X >= Width - 14) return -1;
            int idx = (pt.Y + _scrollY) / ItemHeight;
            if (idx >= 0 && idx < _entries.Count) return idx;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_draggingThumb)
            {
                int max = MaxScroll;
                Rectangle thumb = GetScrollThumbRect();
                int trackH = Math.Max(1, ClientSize.Height - thumb.Height - 8);
                int deltaY = e.Y - _dragStartMouseY;
                _scrollY = _dragStartScrollY + (int)((double)deltaY / trackH * max);
                ClampScroll();
                Invalidate();
                return;
            }

            bool onScroll = MaxScroll > 0 && e.X >= Width - 14;
            int idx = HitTest(e.Location);
            int actionIdx = -1;

            if (idx >= 0)
            {
                int contentWidth = ClientSize.Width - (MaxScroll > 0 ? 14 : 0);
                int y = idx * ItemHeight - _scrollY;
                Rectangle card = new Rectangle(1, y + 4, contentWidth - 3, ItemHeight - 8);
                Rectangle[] rects = GetQuickActionRects(card);
                for (int a = 0; a < 4; a++)
                {
                    if (rects[a].Contains(e.Location))
                    {
                        actionIdx = a;
                        break;
                    }
                }
            }

            if (onScroll != _hoverScroll || idx != _hoverIndex || actionIdx != _hoverActionIndex)
            {
                _hoverScroll = onScroll;
                _hoverIndex = idx;
                _hoverActionIndex = actionIdx;
                Cursor = (actionIdx >= 0 || onScroll) ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (!_draggingThumb && (_hoverIndex != -1 || _hoverScroll || _hoverActionIndex != -1))
            {
                _hoverIndex = -1;
                _hoverActionIndex = -1;
                _hoverScroll = false;
                Cursor = Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && MaxScroll > 0 && e.X >= Width - 14)
            {
                _draggingThumb = true;
                _dragStartMouseY = e.Y;
                _dragStartScrollY = _scrollY;
                Capture = true;
                return;
            }

            int idx = HitTest(e.Location);
            if (idx != _selectedIndex)
            {
                _selectedIndex = idx;
                Invalidate();
            }

            if (e.Button == MouseButtons.Left && idx >= 0 && _hoverActionIndex >= 0)
            {
                GuardedEntry entry = _entries[idx];
                if (_hoverActionIndex == 0 && QuickLaunchClicked != null) QuickLaunchClicked(entry);
                else if (_hoverActionIndex == 1 && QuickTogglePauseClicked != null) QuickTogglePauseClicked(entry);
                else if (_hoverActionIndex == 2 && QuickOpenFolderClicked != null) QuickOpenFolderClicked(entry);
                else if (_hoverActionIndex == 3 && QuickRemoveClicked != null) QuickRemoveClicked(entry);
                return;
            }

            if (e.Button == MouseButtons.Right && idx >= 0)
            {
                Action<GuardedEntry> handler = ItemRightClicked;
                if (handler != null) handler(_entries[idx]);
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_draggingThumb)
            {
                _draggingThumb = false;
                Capture = false;
                Invalidate();
            }
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (_hoverActionIndex >= 0) return;
            int idx = HitTest(e.Location);
            if (idx >= 0)
            {
                Action<GuardedEntry> handler = ItemDoubleClicked;
                if (handler != null) handler(_entries[idx]);
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (MaxScroll <= 0) return;
            _scrollY -= (e.Delta / 120) * (ItemHeight / 2);
            ClampScroll();
            Invalidate();
        }

        private void GetBadgeStyle(EntryStatus status, out string text, out Color fg, out Color bg)
        {
            switch (status)
            {
                case EntryStatus.Running:
                    text = "运行中";
                    fg = _theme.SuccessFg;
                    bg = _theme.SuccessBg;
                    break;
                case EntryStatus.RunningElevated:
                    text = "运行中 · 高权";
                    fg = _theme.InfoFg;
                    bg = _theme.InfoBg;
                    break;
                case EntryStatus.Missing:
                    text = "未运行";
                    fg = _theme.DangerFg;
                    bg = _theme.DangerBg;
                    break;
                case EntryStatus.Paused:
                    text = "已暂停";
                    fg = _theme.NeutralFg;
                    bg = _theme.NeutralBg;
                    break;
                case EntryStatus.LauncherWarning:
                    text = "疑似启动器";
                    fg = _theme.WarningFg;
                    bg = _theme.WarningBg;
                    break;
                default:
                    text = "不支持";
                    fg = _theme.NeutralFg;
                    bg = _theme.NeutralBg;
                    break;
            }
        }
    }
}
