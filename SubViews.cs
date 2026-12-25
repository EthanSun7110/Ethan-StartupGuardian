using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace StartupGuardianUI
{
    public sealed class LogViewPanel : Panel
    {
        private readonly GuardianEngine _engine;
        private readonly LogListCanvas _canvas;
        private readonly Label _lblTitle;
        private readonly Label _lblSub;
        private readonly ModernButton _btnOpenFile;
        private readonly ModernButton _btnClear;
        private ThemePalette _theme = ThemePalette.Light;

        public LogViewPanel(GuardianEngine engine)
        {
            _engine = engine;
            Dock = DockStyle.Fill;
            Padding = new Padding(26, 22, 26, 20);

            Panel top = new Panel { Dock = DockStyle.Top, Height = 54, BackColor = Color.Transparent };

            _lblTitle = new Label
            {
                Text = "运行日志",
                Font = new Font("Microsoft YaHei UI", 14.5f, FontStyle.Bold),
                Location = new Point(0, 0),
                AutoSize = true
            };
            _lblSub = new Label
            {
                Text = "实时记录程序拉起、权限识别与状态变更",
                Font = new Font("Microsoft YaHei UI", 8.5f),
                Location = new Point(1, 30),
                AutoSize = true
            };

            _btnClear = new ModernButton { Text = "清空", Size = new Size(72, 32), Anchor = AnchorStyles.Top | AnchorStyles.Right };
            _btnClear.Click += delegate { _engine.ClearMemoryLogs(); RefreshLogs(); };

            _btnOpenFile = new ModernButton { Text = "打开日志文件", IconType = VectorIcon.Folder, Size = new Size(124, 32), Anchor = AnchorStyles.Top | AnchorStyles.Right };
            _btnOpenFile.Click += delegate
            {
                try
                {
                    if (File.Exists(_engine.LogPath)) Process.Start(_engine.LogPath);
                    else Process.Start("explorer.exe", "\"" + _engine.DataDir + "\"");
                }
                catch { }
            };

            top.Controls.Add(_lblTitle);
            top.Controls.Add(_lblSub);
            top.Controls.Add(_btnOpenFile);
            top.Controls.Add(_btnClear);
            top.Resize += delegate
            {
                _btnClear.Location = new Point(top.Width - _btnClear.Width, 6);
                _btnOpenFile.Location = new Point(_btnClear.Left - _btnOpenFile.Width - 8, 6);
            };

            Panel spacer = new Panel { Dock = DockStyle.Top, Height = 12, BackColor = Color.Transparent };

            _canvas = new LogListCanvas { Dock = DockStyle.Fill };

            Controls.Add(_canvas);
            Controls.Add(spacer);
            Controls.Add(top);
        }

        public void SetTheme(ThemePalette theme)
        {
            _theme = theme ?? ThemePalette.Light;
            BackColor = _theme.CanvasBg;
            _lblTitle.ForeColor = _theme.TextPrimary;
            _lblSub.ForeColor = _theme.TextSecondary;
            _btnOpenFile.SetColors(_theme.SecondaryBtnBg, _theme.SecondaryBtnHover, _theme.SecondaryBtnText, _theme.SecondaryBtnBorder, true);
            _btnClear.SetColors(_theme.SecondaryBtnBg, _theme.SecondaryBtnHover, _theme.SecondaryBtnText, _theme.SecondaryBtnBorder, true);
            _canvas.SetTheme(_theme);
        }

        public void RefreshLogs()
        {
            _canvas.SetLogs(_engine.GetRecentLogs());
        }

        private sealed class LogListCanvas : Control
        {
            private ThemePalette _theme = ThemePalette.Light;
            private List<LogItem> _logs = new List<LogItem>();
            private int _scrollY;
            private const int RowH = 34;

            public LogListCanvas()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            }

            public void SetTheme(ThemePalette theme) { _theme = theme; Invalidate(); }

            public void SetLogs(List<LogItem> logs)
            {
                _logs = logs ?? new List<LogItem>();
                int max = Math.Max(0, _logs.Count * RowH - Math.Max(1, ClientSize.Height - 16));
                if (_scrollY > max) _scrollY = max;
                Invalidate();
            }

            protected override void OnMouseWheel(MouseEventArgs e)
            {
                base.OnMouseWheel(e);
                int max = Math.Max(0, _logs.Count * RowH - Math.Max(1, ClientSize.Height - 16));
                if (max <= 0) return;
                _scrollY = Math.Max(0, Math.Min(max, _scrollY - (e.Delta / 120) * RowH * 2));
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

                Rectangle frame = new Rectangle(0, 0, Width - 1, Height - 1);
                using (GraphicsPath fp = ThemeHelper.CreateRoundedRect(frame, 12))
                using (SolidBrush fbr = new SolidBrush(_theme.CardBg))
                using (Pen fpen = new Pen(_theme.BorderSubtle))
                {
                    g.FillPath(fbr, fp);
                    g.DrawPath(fpen, fp);
                }

                if (_logs.Count == 0)
                {
                    using (Font f = new Font("Microsoft YaHei UI", 9.5f))
                        TextRenderer.DrawText(g, "暂无运行日志", f, frame, _theme.TextMuted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                    return;
                }

                g.SetClip(new Rectangle(4, 6, Width - 8, Height - 12));
                using (Font timeFont = new Font("Consolas", 8.5f))
                using (Font lvlFont = new Font("Segoe UI", 7.5f, FontStyle.Bold))
                using (Font msgFont = new Font("Microsoft YaHei UI", 9f))
                {
                    int total = _logs.Count;
                    for (int idx = 0; idx < total; idx++)
                    {
                        LogItem item = _logs[total - 1 - idx];
                        int y = 8 + idx * RowH - _scrollY;
                        if (y + RowH < 0 || y > Height) continue;

                        if (idx > 0)
                        {
                            using (Pen sep = new Pen(_theme.Divider))
                                g.DrawLine(sep, 16, y, Width - 16, y);
                        }

                        TextRenderer.DrawText(g, item.Time.ToString("HH:mm:ss"), timeFont, new Rectangle(16, y, 64, RowH), _theme.TextMuted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);

                        Color lbg = _theme.InfoBg, lfg = _theme.InfoFg;
                        if (item.Level == "WARN") { lbg = _theme.WarningBg; lfg = _theme.WarningFg; }
                        else if (item.Level == "ERROR") { lbg = _theme.DangerBg; lfg = _theme.DangerFg; }

                        Rectangle pill = new Rectangle(84, y + (RowH - 18) / 2, 46, 18);
                        using (GraphicsPath pp = ThemeHelper.CreateRoundedRect(pill, 5))
                        using (SolidBrush pbr = new SolidBrush(lbg))
                            g.FillPath(pbr, pp);
                        TextRenderer.DrawText(g, item.Level, lvlFont, pill, lfg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

                        Rectangle msgRect = new Rectangle(140, y, Math.Max(60, Width - 156), RowH);
                        TextRenderer.DrawText(g, item.Message, msgFont, msgRect, _theme.TextPrimary, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                    }
                }
                g.ResetClip();
            }
        }
    }

    public sealed class SettingsViewPanel : Panel
    {
        private readonly GuardianEngine _engine;
        private readonly Action _onSettingsChanged;
        private readonly Action _onRequestRestartElevated;
        private ThemePalette _theme = ThemePalette.Light;

        private readonly Label _lblTitle;
        private readonly Label _lblSub;

        private readonly RoundedCard _cardStrategy;
        private readonly Label _lblSec1;
        private readonly Label _lblIntervalTitle;
        private readonly Label _lblIntervalVal;
        private readonly ModernButton _btnIntMinus;
        private readonly ModernButton _btnIntPlus;
        private readonly Label _lblRetryTitle;
        private readonly Label _lblRetryVal;
        private readonly ModernButton _btnRetryMinus;
        private readonly ModernButton _btnRetryPlus;
        private readonly Label _lblTrayTitle;
        private readonly ModernToggle _tglMinToTray;

        private readonly RoundedCard _cardAutostart;
        private readonly Label _lblSec2;
        private readonly Label _lblAutostartState;
        private readonly ModernButton _btnTaskAutostart;
        private readonly ModernButton _btnRegAutostart;
        private readonly ModernButton _btnDisableAutostart;

        private readonly RoundedCard _cardPrivilege;
        private readonly Label _lblSec3;
        private readonly Label _lblAdminTitle;
        private readonly Label _lblAdminDesc;
        private readonly ModernToggle _tglAdminMode;

        private bool _suppressEvents;

        public SettingsViewPanel(GuardianEngine engine, Action onSettingsChanged, Action onRequestRestartElevated)
        {
            _engine = engine;
            _onSettingsChanged = onSettingsChanged;
            _onRequestRestartElevated = onRequestRestartElevated;

            Dock = DockStyle.Fill;
            Padding = new Padding(26, 22, 26, 20);
            AutoScroll = true;

            _lblTitle = new Label
            {
                Text = "守护设置",
                Font = new Font("Microsoft YaHei UI", 14.5f, FontStyle.Bold),
                Location = new Point(26, 22),
                AutoSize = true
            };
            _lblSub = new Label
            {
                Text = "配置检查频率、托盘行为、开机自启与默认权限模式",
                Font = new Font("Microsoft YaHei UI", 8.5f),
                Location = new Point(27, 52),
                AutoSize = true
            };
            Controls.Add(_lblTitle);
            Controls.Add(_lblSub);

            // --- Card 1: Strategy ---
            _cardStrategy = new RoundedCard { Location = new Point(26, 84), Size = new Size(560, 166), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            _lblSec1 = new Label { Text = "检测与守护策略", Font = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold), Location = new Point(18, 14), AutoSize = true };

            _lblIntervalTitle = new Label { Text = "后台检查间隔（秒）", Font = new Font("Microsoft YaHei UI", 9.5f), Location = new Point(18, 48), AutoSize = true };
            _btnIntMinus = new ModernButton { Text = "−", Size = new Size(30, 28), Anchor = AnchorStyles.Top | AnchorStyles.Right };
            _lblIntervalVal = new Label { Text = "15s", Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), Size = new Size(46, 28), TextAlign = ContentAlignment.MiddleCenter, Anchor = AnchorStyles.Top | AnchorStyles.Right };
            _btnIntPlus = new ModernButton { Text = "+", Size = new Size(30, 28), Anchor = AnchorStyles.Top | AnchorStyles.Right };
            _btnIntMinus.Click += delegate { AdjustInterval(-5); };
            _btnIntPlus.Click += delegate { AdjustInterval(5); };

            _lblRetryTitle = new Label { Text = "拉起失败重试冷却（秒）", Font = new Font("Microsoft YaHei UI", 9.5f), Location = new Point(18, 88), AutoSize = true };
            _btnRetryMinus = new ModernButton { Text = "−", Size = new Size(30, 28), Anchor = AnchorStyles.Top | AnchorStyles.Right };
            _lblRetryVal = new Label { Text = "60s", Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), Size = new Size(46, 28), TextAlign = ContentAlignment.MiddleCenter, Anchor = AnchorStyles.Top | AnchorStyles.Right };
            _btnRetryPlus = new ModernButton { Text = "+", Size = new Size(30, 28), Anchor = AnchorStyles.Top | AnchorStyles.Right };
            _btnRetryMinus.Click += delegate { AdjustRetry(-15); };
            _btnRetryPlus.Click += delegate { AdjustRetry(15); };

            _lblTrayTitle = new Label { Text = "关闭窗口时最小化到系统托盘", Font = new Font("Microsoft YaHei UI", 9.5f), Location = new Point(18, 128), AutoSize = true };
            _tglMinToTray = new ModernToggle { Anchor = AnchorStyles.Top | AnchorStyles.Right };
            _tglMinToTray.CheckedChanged += delegate
            {
                if (_suppressEvents) return;
                _engine.UpdateSettings(_engine.Config.IntervalSeconds, _engine.Config.RetrySeconds, _tglMinToTray.Checked);
                if (_onSettingsChanged != null) _onSettingsChanged();
            };

            _cardStrategy.Controls.AddRange(new Control[]
            {
                _lblSec1, _lblIntervalTitle, _btnIntMinus, _lblIntervalVal, _btnIntPlus,
                _lblRetryTitle, _btnRetryMinus, _lblRetryVal, _btnRetryPlus,
                _lblTrayTitle, _tglMinToTray
            });
            _cardStrategy.Resize += delegate { LayoutStrategyCard(); };
            Controls.Add(_cardStrategy);

            // --- Card 2: Autostart ---
            _cardAutostart = new RoundedCard { Location = new Point(26, 264), Size = new Size(560, 114), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            _lblSec2 = new Label { Text = "开机自启管理", Font = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold), Location = new Point(18, 14), AutoSize = true };
            _lblAutostartState = new Label { Text = "", Font = new Font("Microsoft YaHei UI", 8.5f), Location = new Point(18, 38), Size = new Size(520, 20) };

            _btnTaskAutostart = new ModernButton { Text = "管理员计划任务 (推荐)", Location = new Point(18, 66), Size = new Size(168, 34) };
            _btnTaskAutostart.Click += OnEnableTaskAutostart;

            _btnRegAutostart = new ModernButton { Text = "普通开机自启", Location = new Point(196, 66), Size = new Size(116, 34) };
            _btnRegAutostart.Click += OnEnableRegAutostart;

            _btnDisableAutostart = new ModernButton { Text = "关闭自启", Location = new Point(322, 66), Size = new Size(92, 34) };
            _btnDisableAutostart.Click += OnDisableAutostart;

            _cardAutostart.Controls.AddRange(new Control[] { _lblSec2, _lblAutostartState, _btnTaskAutostart, _btnRegAutostart, _btnDisableAutostart });
            Controls.Add(_cardAutostart);

            // --- Card 3: Admin Mode ---
            _cardPrivilege = new RoundedCard { Location = new Point(26, 392), Size = new Size(560, 96), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            _lblSec3 = new Label { Text = "智能权限引擎", Font = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold), Location = new Point(18, 14), AutoSize = true };
            _lblAdminTitle = new Label { Text = "默认以管理员模式运行守护程序", Font = new Font("Microsoft YaHei UI", 9.5f), Location = new Point(18, 42), AutoSize = true };
            _lblAdminDesc = new Label { Text = "开启后可免 UAC 静默拉起高权限工具，同时自动降权启动 QQ 等普通软件", Font = new Font("Microsoft YaHei UI", 8f), Location = new Point(18, 65), Size = new Size(460, 18) };
            _tglAdminMode = new ModernToggle { Anchor = AnchorStyles.Top | AnchorStyles.Right };
            _tglAdminMode.CheckedChanged += OnToggleAdminMode;

            _cardPrivilege.Controls.AddRange(new Control[] { _lblSec3, _lblAdminTitle, _lblAdminDesc, _tglAdminMode });
            _cardPrivilege.Resize += delegate { _tglAdminMode.Location = new Point(_cardPrivilege.Width - 60, 46); };
            Controls.Add(_cardPrivilege);

            Resize += delegate
            {
                int cardW = Math.Max(380, ClientSize.Width - 52);
                _cardStrategy.Width = cardW;
                _cardAutostart.Width = cardW;
                _cardPrivilege.Width = cardW;
                LayoutStrategyCard();
                _tglAdminMode.Location = new Point(_cardPrivilege.Width - 60, 46);
            };
        }

        private void LayoutStrategyCard()
        {
            int right = _cardStrategy.Width - 18;
            _btnIntPlus.Location = new Point(right - 30, 44);
            _lblIntervalVal.Location = new Point(_btnIntPlus.Left - 48, 44);
            _btnIntMinus.Location = new Point(_lblIntervalVal.Left - 32, 44);

            _btnRetryPlus.Location = new Point(right - 30, 84);
            _lblRetryVal.Location = new Point(_btnRetryPlus.Left - 48, 84);
            _btnRetryMinus.Location = new Point(_lblRetryVal.Left - 32, 84);

            _tglMinToTray.Location = new Point(right - 42, 126);
        }

        public void SetTheme(ThemePalette theme)
        {
            _theme = theme ?? ThemePalette.Light;
            BackColor = _theme.CanvasBg;
            _lblTitle.ForeColor = _theme.TextPrimary;
            _lblSub.ForeColor = _theme.TextSecondary;

            _cardStrategy.SetTheme(_theme);
            _cardAutostart.SetTheme(_theme);
            _cardPrivilege.SetTheme(_theme);

            _lblSec1.ForeColor = _theme.TextPrimary;
            _lblIntervalTitle.ForeColor = _theme.TextSecondary;
            _lblIntervalVal.ForeColor = _theme.TextPrimary;
            _lblRetryTitle.ForeColor = _theme.TextSecondary;
            _lblRetryVal.ForeColor = _theme.TextPrimary;
            _lblTrayTitle.ForeColor = _theme.TextSecondary;
            _tglMinToTray.SetTheme(_theme);

            _btnIntMinus.SetColors(_theme.SecondaryBtnBg, _theme.SecondaryBtnHover, _theme.SecondaryBtnText, _theme.SecondaryBtnBorder, true);
            _btnIntPlus.SetColors(_theme.SecondaryBtnBg, _theme.SecondaryBtnHover, _theme.SecondaryBtnText, _theme.SecondaryBtnBorder, true);
            _btnRetryMinus.SetColors(_theme.SecondaryBtnBg, _theme.SecondaryBtnHover, _theme.SecondaryBtnText, _theme.SecondaryBtnBorder, true);
            _btnRetryPlus.SetColors(_theme.SecondaryBtnBg, _theme.SecondaryBtnHover, _theme.SecondaryBtnText, _theme.SecondaryBtnBorder, true);

            _lblSec2.ForeColor = _theme.TextPrimary;
            _lblAutostartState.ForeColor = _theme.TextSecondary;
            _btnTaskAutostart.SetColors(_theme.Accent, _theme.AccentHover, _theme.AccentText, Color.Transparent, false);
            _btnRegAutostart.SetColors(_theme.SecondaryBtnBg, _theme.SecondaryBtnHover, _theme.SecondaryBtnText, _theme.SecondaryBtnBorder, true);
            _btnDisableAutostart.SetColors(_theme.DangerBg, _theme.DangerBg, _theme.DangerFg, Color.Transparent, false);

            _lblSec3.ForeColor = _theme.TextPrimary;
            _lblAdminTitle.ForeColor = _theme.TextSecondary;
            _lblAdminDesc.ForeColor = _theme.TextMuted;
            _tglAdminMode.SetTheme(_theme);
        }

        public void RefreshState()
        {
            _suppressEvents = true;
            try
            {
                _lblIntervalVal.Text = _engine.Config.IntervalSeconds + "s";
                _lblRetryVal.Text = _engine.Config.RetrySeconds + "s";
                _tglMinToTray.Checked = _engine.Config.MinimizeToTrayOnClose;
                _tglAdminMode.Checked = AutostartHelper.IsRunAsAdminEnabled(_engine.SelfPath);

                string taskTarget = AutostartHelper.GetScheduledTaskTarget();
                bool isTaskThis = !string.IsNullOrEmpty(taskTarget) &&
                    String.Equals(Path.GetFullPath(taskTarget), Path.GetFullPath(_engine.SelfPath), StringComparison.OrdinalIgnoreCase);
                bool isReg = AutostartHelper.IsRegistryAutostartEnabled(_engine.SelfPath);

                if (isTaskThis)
                    _lblAutostartState.Text = "当前状态：已开启管理员计划任务（推荐 · 登录静默隐藏到托盘）";
                else if (isReg)
                    _lblAutostartState.Text = "当前状态：已开启注册表普通权限自启";
                else if (!string.IsNullOrEmpty(taskTarget))
                    _lblAutostartState.Text = "当前状态：检测到旧版计划任务，建议点击“管理员计划任务”替换";
                else
                    _lblAutostartState.Text = "当前状态：未开启开机自启";
            }
            finally
            {
                _suppressEvents = false;
            }
        }

        private void AdjustInterval(int delta)
        {
            int next = Math.Max(5, Math.Min(3600, _engine.Config.IntervalSeconds + delta));
            int retry = Math.Max(next, _engine.Config.RetrySeconds);
            _engine.UpdateSettings(next, retry, _engine.Config.MinimizeToTrayOnClose);
            RefreshState();
            if (_onSettingsChanged != null) _onSettingsChanged();
        }

        private void AdjustRetry(int delta)
        {
            int next = Math.Max(_engine.Config.IntervalSeconds, Math.Min(3600, _engine.Config.RetrySeconds + delta));
            _engine.UpdateSettings(_engine.Config.IntervalSeconds, next, _engine.Config.MinimizeToTrayOnClose);
            RefreshState();
            if (_onSettingsChanged != null) _onSettingsChanged();
        }

        private void OnEnableTaskAutostart(object sender, EventArgs e)
        {
            string err;
            if (AutostartHelper.RunElevatedAction(_engine.SelfPath, "--install-task", out err))
            {
                _engine.AddLog("INFO", "已配置管理员计划任务开机自启");
                RefreshState();
                MessageBox.Show(FindForm(), "已成功开启管理员计划任务开机自启！", "设置成功", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                MessageBox.Show(FindForm(), "设置计划任务失败：" + err, "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void OnEnableRegAutostart(object sender, EventArgs e)
        {
            try
            {
                AutostartHelper.SetRegistryAutostart(_engine.SelfPath, true);
                _engine.AddLog("INFO", "已开启普通权限开机自启（注册表）");
                RefreshState();
                MessageBox.Show(FindForm(), "已开启普通开机自启。", "设置成功", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(FindForm(), "写入注册表失败：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OnDisableAutostart(object sender, EventArgs e)
        {
            try { AutostartHelper.SetRegistryAutostart(_engine.SelfPath, false); } catch { }
            string taskTarget = AutostartHelper.GetScheduledTaskTarget();
            if (!string.IsNullOrEmpty(taskTarget))
            {
                string err;
                if (!AutostartHelper.RunElevatedAction(_engine.SelfPath, "--remove-task", out err))
                    MessageBox.Show(FindForm(), "移除计划任务失败：" + err, "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            _engine.AddLog("INFO", "已关闭开机自启");
            RefreshState();
        }

        private void OnToggleAdminMode(object sender, EventArgs e)
        {
            if (_suppressEvents) return;
            bool enable = _tglAdminMode.Checked;
            try
            {
                AutostartHelper.SetRunAsAdmin(_engine.SelfPath, enable);
                _engine.AddLog("INFO", enable ? "已开启默认管理员模式启动" : "已关闭默认管理员模式启动");
                if (enable && !AutostartHelper.IsElevated())
                {
                    if (_onRequestRestartElevated != null) _onRequestRestartElevated();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(FindForm(), "设置失败：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                RefreshState();
            }
        }
    }

    public sealed class AboutViewPanel : Panel
    {
        private ThemePalette _theme = ThemePalette.Light;
        private readonly Label _lblTitle;
        private readonly Label _lblSub;
        private readonly RoundedCard _card1;
        private readonly RoundedCard _card2;
        private readonly Label _c1Title;
        private readonly Label _c1Body;
        private readonly Label _c2Title;
        private readonly Label _c2Body;
        private readonly Label _lblFooter;

        public AboutViewPanel()
        {
            Dock = DockStyle.Fill;
            Padding = new Padding(26, 22, 26, 20);

            _lblTitle = new Label { Text = "使用说明", Font = new Font("Microsoft YaHei UI", 14.5f, FontStyle.Bold), Location = new Point(26, 22), AutoSize = true };
            _lblSub = new Label { Text = "开机自启守护 v2.0 · 智能权限与现代守护体验", Font = new Font("Microsoft YaHei UI", 8.5f), Location = new Point(27, 52), AutoSize = true };

            _card1 = new RoundedCard { Location = new Point(26, 86), Size = new Size(560, 122), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            _c1Title = new Label { Text = "智能权限识别与防拖放失效", Font = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold), Location = new Point(18, 16), AutoSize = true };
            _c1Body = new Label
            {
                Text = "程序会自动解析每个软件的 PE 清单与兼容性标记：\n• 普通软件（如 QQ、浏览器等）将通过系统资源管理器令牌降权为普通权限拉起，彻底避免 Windows UIPI 导致的无法拖放图片/文件问题。\n• 系统工具（如 MSI Afterburner、Mem Reduct、Process Lasso 等）继续静默以管理员权限拉起，无需反复点 UAC。",
                Font = new Font("Microsoft YaHei UI", 9f),
                Location = new Point(18, 42),
                Size = new Size(524, 68)
            };
            _card1.Controls.Add(_c1Title);
            _card1.Controls.Add(_c1Body);

            _card2 = new RoundedCard { Location = new Point(26, 222), Size = new Size(560, 152), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            _c2Title = new Label { Text = "快捷操作技巧", Font = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold), Location = new Point(18, 16), AutoSize = true };
            _c2Body = new Label
            {
                Text = "1. 将任意 .exe 或桌面快捷方式直接拖入窗口，即可加入守护列表。\n" +
                       "2. 鼠标悬停在软件卡片上，可直接点击右侧快捷按钮（启动 / 暂停 / 打开目录 / 移除）。\n" +
                       "3. 右键软件卡片，可手动覆盖该应用的启动权限（自动识别 / 普通权限 / 管理员权限）。\n" +
                       "4. 左侧栏底部可一键切换日间 / 夜间主题，或控制全局守护总开关。",
                Font = new Font("Microsoft YaHei UI", 9f),
                Location = new Point(18, 44),
                Size = new Size(524, 96)
            };
            _card2.Controls.Add(_c2Title);
            _card2.Controls.Add(_c2Body);

            _lblFooter = new Label { Text = "作者：EthanSun  ·  纯单文件绿色运行，无需安装依赖", Font = new Font("Microsoft YaHei UI", 8.5f), Location = new Point(28, 390), AutoSize = true };

            Controls.AddRange(new Control[] { _lblTitle, _lblSub, _card1, _card2, _lblFooter });

            Resize += delegate
            {
                int w = Math.Max(380, ClientSize.Width - 52);
                _card1.Width = w;
                _c1Body.Width = w - 36;
                _card2.Width = w;
                _c2Body.Width = w - 36;
            };
        }

        public void SetTheme(ThemePalette theme)
        {
            _theme = theme ?? ThemePalette.Light;
            BackColor = _theme.CanvasBg;
            _lblTitle.ForeColor = _theme.TextPrimary;
            _lblSub.ForeColor = _theme.TextSecondary;
            _card1.SetTheme(_theme);
            _card2.SetTheme(_theme);
            _c1Title.ForeColor = _theme.Accent;
            _c1Body.ForeColor = _theme.TextSecondary;
            _c2Title.ForeColor = _theme.Accent;
            _c2Body.ForeColor = _theme.TextSecondary;
            _lblFooter.ForeColor = _theme.TextMuted;
        }
    }

    public sealed class RoundedCard : Panel
    {
        private ThemePalette _theme = ThemePalette.Light;

        public RoundedCard()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        public void SetTheme(ThemePalette theme)
        {
            _theme = theme ?? ThemePalette.Light;
            BackColor = _theme.CardBg;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush outer = new SolidBrush(_theme.CanvasBg))
                g.FillRectangle(outer, ClientRectangle);

            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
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
                    g.DrawLine(topPen, 12, 1, Width - 13, 1);
            }
        }
    }
}
