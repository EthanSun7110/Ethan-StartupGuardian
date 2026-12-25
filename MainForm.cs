using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace StartupGuardianUI
{
    public sealed class MainForm : Form
    {
        private readonly GuardianEngine _engine;
        private readonly EventWaitHandle _wakeupEvent;
        private readonly bool _startInTray;

        private readonly NotifyIcon _trayIcon;
        private readonly ContextMenuStrip _trayMenu;
        private readonly ToolStripMenuItem _trayToggleMenu;
        private readonly System.Windows.Forms.Timer _pollTimer;
        private readonly System.Windows.Forms.Timer _refreshFeedbackTimer;

        // Sidebar
        private readonly Panel _sidebar;
        private readonly NavItemButton _navApps;
        private readonly NavItemButton _navLogs;
        private readonly NavItemButton _navSettings;
        private readonly NavItemButton _navAbout;
        private readonly ThemeSwitchControl _themeSwitch;
        private readonly Panel _masterCard;
        private readonly Label _lblMasterTitle;
        private readonly Label _lblMasterSub;
        private readonly ModernToggle _tglMaster;

        // Content host
        private readonly Panel _contentHost;

        // Page 0: Dashboard
        private readonly Panel _pageApps;
        private readonly Label _lblAppsTitle;
        private readonly Label _lblAppsSub;
        private readonly ModernButton _btnAddApp;
        private readonly ModernButton _btnRefresh;
        private readonly StatStripPanel _statStrip;
        private readonly Panel _legacyBanner;
        private readonly Label _lblLegacy;
        private readonly ModernButton _btnMigrate;
        private readonly AppListPanel _appList;

        // Page 1..3: Embedded subviews
        private readonly LogViewPanel _pageLogs;
        private readonly SettingsViewPanel _pageSettings;
        private readonly AboutViewPanel _pageAbout;

        private readonly ContextMenuStrip _appContextMenu;
        private readonly ToolStripMenuItem _ctxLaunch;
        private readonly ToolStripMenuItem _ctxTogglePause;
        private readonly ToolStripMenuItem _ctxPrivMenu;
        private readonly ToolStripMenuItem _ctxPrivAuto;
        private readonly ToolStripMenuItem _ctxPrivStd;
        private readonly ToolStripMenuItem _ctxPrivAdmin;
        private readonly ToolStripMenuItem _ctxOpenTargetDir;
        private readonly ToolStripMenuItem _ctxRemove;

        private readonly Dictionary<string, Icon> _iconCache = new Dictionary<string, Icon>(StringComparer.OrdinalIgnoreCase);

        private ThemePalette _theme;
        private List<GuardedEntry> _currentEntries = new List<GuardedEntry>();
        private int _activeTab;
        private bool _isExiting;
        private bool _tickRunning;
        private bool _shownTrayTip;
        private bool _refreshJustClicked;
        private bool _suppressMasterToggle;
        private Thread _wakeupThread;

        public MainForm(GuardianEngine engine, bool startInTray, EventWaitHandle wakeupEvent)
        {
            _engine = engine;
            _startInTray = startInTray;
            _wakeupEvent = wakeupEvent;
            _theme = ThemePalette.Get(_engine.Config.DarkMode);

            Text = "开机自启守护" + (AutostartHelper.IsElevated() ? " · 管理员" : "");
            MinimumSize = new Size(860, 560);
            Size = new Size(940, 620);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Microsoft YaHei UI", 9.5f);
            AllowDrop = true;
            DragEnter += OnFilesDragEnter;
            DragLeave += OnFilesDragLeave;
            DragDrop += OnFilesDragDrop;

            try { Icon = Icon.ExtractAssociatedIcon(_engine.SelfPath); } catch { }

            // ==================== LEFT SIDEBAR ====================
            _sidebar = new Panel
            {
                Dock = DockStyle.Left,
                Width = 212
            };
            _sidebar.Paint += OnSidebarPaint;

            _navApps = new NavItemButton("守护列表", VectorIcon.Apps) { Location = new Point(16, 86), Active = true };
            _navApps.Click += delegate { SwitchTab(0); };

            _navLogs = new NavItemButton("运行日志", VectorIcon.Terminal) { Location = new Point(16, 128) };
            _navLogs.Click += delegate { SwitchTab(1); };

            _navSettings = new NavItemButton("守护设置", VectorIcon.Sliders) { Location = new Point(16, 170) };
            _navSettings.Click += delegate { SwitchTab(2); };

            _navAbout = new NavItemButton("使用说明", VectorIcon.Info) { Location = new Point(16, 212) };
            _navAbout.Click += delegate { SwitchTab(3); };

            _themeSwitch = new ThemeSwitchControl { Size = new Size(180, 34), Anchor = AnchorStyles.Bottom | AnchorStyles.Left };
            _themeSwitch.DarkModeSelected += delegate(bool dark)
            {
                _engine.SetDarkMode(dark);
                ApplyTheme();
            };

            _masterCard = new Panel { Size = new Size(180, 58), Anchor = AnchorStyles.Bottom | AnchorStyles.Left };
            _masterCard.Paint += OnMasterCardPaint;

            _lblMasterTitle = new Label
            {
                Text = "全局守护",
                Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold),
                Location = new Point(12, 10),
                AutoSize = true,
                BackColor = Color.Transparent
            };
            _lblMasterSub = new Label
            {
                Text = "运行中",
                Font = new Font("Microsoft YaHei UI", 8f),
                Location = new Point(22, 31),
                AutoSize = true,
                BackColor = Color.Transparent
            };
            _tglMaster = new ModernToggle { Location = new Point(126, 17) };
            _tglMaster.CheckedChanged += delegate
            {
                if (_suppressMasterToggle) return;
                _engine.SetGlobalPaused(!_tglMaster.Checked);
            };
            _masterCard.Controls.Add(_lblMasterTitle);
            _masterCard.Controls.Add(_lblMasterSub);
            _masterCard.Controls.Add(_tglMaster);

            _sidebar.Controls.AddRange(new Control[] { _navApps, _navLogs, _navSettings, _navAbout, _themeSwitch, _masterCard });
            _sidebar.Resize += delegate
            {
                _masterCard.Location = new Point(16, _sidebar.Height - 74);
                _themeSwitch.Location = new Point(16, _masterCard.Top - 46);
            };

            // ==================== RIGHT CONTENT HOST ====================
            _contentHost = new Panel { Dock = DockStyle.Fill };

            // --- Page 0: Dashboard / Apps ---
            _pageApps = new Panel { Dock = DockStyle.Fill, Padding = new Padding(26, 22, 26, 20) };

            Panel appsHeader = new Panel { Dock = DockStyle.Top, Height = 54, BackColor = Color.Transparent };
            _lblAppsTitle = new Label
            {
                Text = "守护列表",
                Font = new Font("Microsoft YaHei UI", 14.5f, FontStyle.Bold),
                Location = new Point(0, 0),
                AutoSize = true
            };
            _lblAppsSub = new Label
            {
                Text = "自动识别普通/管理员权限 · 拖入程序或快捷方式即可添加",
                Font = new Font("Microsoft YaHei UI", 8.5f),
                Location = new Point(1, 30),
                AutoSize = true
            };

            _btnRefresh = new ModernButton { Text = "刷新", IconType = VectorIcon.Refresh, Size = new Size(80, 34), Anchor = AnchorStyles.Top | AnchorStyles.Right };
            _btnRefresh.Click += OnManualRefreshClick;

            _btnAddApp = new ModernButton { Text = "添加程序", IconType = VectorIcon.Plus, Size = new Size(102, 34), Anchor = AnchorStyles.Top | AnchorStyles.Right };
            _btnAddApp.Click += OnAddAppClick;

            appsHeader.Controls.Add(_lblAppsTitle);
            appsHeader.Controls.Add(_lblAppsSub);
            appsHeader.Controls.Add(_btnRefresh);
            appsHeader.Controls.Add(_btnAddApp);
            appsHeader.Resize += delegate
            {
                _btnAddApp.Location = new Point(appsHeader.Width - _btnAddApp.Width, 6);
                _btnRefresh.Location = new Point(_btnAddApp.Left - _btnRefresh.Width - 8, 6);
            };

            Panel gap1 = new Panel { Dock = DockStyle.Top, Height = 12, BackColor = Color.Transparent };

            _statStrip = new StatStripPanel { Dock = DockStyle.Top };

            Panel gap2 = new Panel { Dock = DockStyle.Top, Height = 12, BackColor = Color.Transparent };

            _legacyBanner = new Panel { Dock = DockStyle.Top, Height = 40, Visible = false, Padding = new Padding(14, 5, 14, 5) };
            _lblLegacy = new Label { Text = "检测到旧版守护任务仍在运行，可一键替换。", Font = new Font("Microsoft YaHei UI", 8.5f), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
            _btnMigrate = new ModernButton { Text = "一键替换", Size = new Size(84, 28), Dock = DockStyle.Right };
            _btnMigrate.Click += OnMigrateLegacyClick;
            _legacyBanner.Controls.Add(_lblLegacy);
            _legacyBanner.Controls.Add(_btnMigrate);

            _appList = new AppListPanel(GetAppIcon) { Dock = DockStyle.Fill, AllowDrop = true };
            _appList.ItemRightClicked += OnAppItemRightClicked;
            _appList.ItemDoubleClicked += OnAppItemDoubleClicked;
            _appList.QuickLaunchClicked += delegate(GuardedEntry en) { _engine.LaunchEntryNow(en.TargetPath); };
            _appList.QuickTogglePauseClicked += delegate(GuardedEntry en) { _engine.SetEntryPaused(en.TargetPath, !en.IsPaused); };
            _appList.QuickOpenFolderClicked += delegate(GuardedEntry en) { OpenFileSelectedInExplorer(en.TargetPath); };
            _appList.QuickRemoveClicked += delegate(GuardedEntry en) { _engine.RemoveEntry(en.TargetPath); };
            _appList.DragEnter += OnFilesDragEnter;
            _appList.DragLeave += OnFilesDragLeave;
            _appList.DragDrop += OnFilesDragDrop;

            _appContextMenu = new ContextMenuStrip();
            _ctxLaunch = new ToolStripMenuItem("立即启动", null, OnCtxLaunch);
            _ctxTogglePause = new ToolStripMenuItem("暂停守护此项", null, OnCtxTogglePause);
            _ctxPrivMenu = new ToolStripMenuItem("启动权限");
            _ctxPrivAuto = new ToolStripMenuItem("自动识别（推荐）", null, delegate { SetSelectedPrivilegeMode(LaunchPrivilegeMode.Auto); });
            _ctxPrivStd = new ToolStripMenuItem("普通权限（支持文件拖放）", null, delegate { SetSelectedPrivilegeMode(LaunchPrivilegeMode.Standard); });
            _ctxPrivAdmin = new ToolStripMenuItem("管理员权限", null, delegate { SetSelectedPrivilegeMode(LaunchPrivilegeMode.Admin); });
            _ctxPrivMenu.DropDownItems.AddRange(new ToolStripItem[] { _ctxPrivAuto, _ctxPrivStd, _ctxPrivAdmin });
            _ctxOpenTargetDir = new ToolStripMenuItem("打开程序目录", null, OnCtxOpenTargetDir);
            _ctxRemove = new ToolStripMenuItem("移除守护", null, OnCtxRemove);
            _appContextMenu.Items.AddRange(new ToolStripItem[]
            {
                _ctxLaunch, _ctxTogglePause, _ctxPrivMenu, new ToolStripSeparator(), _ctxOpenTargetDir, _ctxRemove
            });
            _appList.ContextMenuStrip = _appContextMenu;

            _pageApps.Controls.Add(_appList);
            _pageApps.Controls.Add(_legacyBanner);
            _pageApps.Controls.Add(gap2);
            _pageApps.Controls.Add(_statStrip);
            _pageApps.Controls.Add(gap1);
            _pageApps.Controls.Add(appsHeader);

            // --- Embedded Subviews ---
            _pageLogs = new LogViewPanel(_engine) { Visible = false };
            _pageSettings = new SettingsViewPanel(_engine, RefreshUI, RequestRestartElevated) { Visible = false };
            _pageAbout = new AboutViewPanel { Visible = false };

            _contentHost.Controls.Add(_pageApps);
            _contentHost.Controls.Add(_pageLogs);
            _contentHost.Controls.Add(_pageSettings);
            _contentHost.Controls.Add(_pageAbout);

            Controls.Add(_contentHost);
            Controls.Add(_sidebar);

            // ==================== SYSTEM TRAY ====================
            _trayMenu = new ContextMenuStrip();
            _trayMenu.Items.Add("打开主界面", null, delegate { RestoreFromTray(); });
            _trayToggleMenu = new ToolStripMenuItem("暂停守护", null, delegate { _engine.SetGlobalPaused(!_engine.Config.GlobalPaused); });
            _trayMenu.Items.Add(_trayToggleMenu);
            _trayMenu.Items.Add("刷新", null, delegate { TriggerTickAsync(true, true); });
            _trayMenu.Items.Add(new ToolStripSeparator());
            _trayMenu.Items.Add("退出", null, delegate { ExitApplication(); });

            _trayIcon = new NotifyIcon
            {
                Icon = Icon ?? SystemIcons.Shield,
                Text = "开机自启守护",
                Visible = true,
                ContextMenuStrip = _trayMenu
            };
            _trayIcon.DoubleClick += delegate { RestoreFromTray(); };

            // ==================== TIMERS ====================
            _engine.StateChanged += OnEngineStateChanged;
            _engine.LogAdded += delegate
            {
                if (_activeTab == 1 && IsHandleCreated && !IsDisposed)
                {
                    try { BeginInvoke(new Action(delegate { _pageLogs.RefreshLogs(); })); } catch { }
                }
            };

            _pollTimer = new System.Windows.Forms.Timer();
            _pollTimer.Interval = Math.Max(3000, _engine.Config.IntervalSeconds * 1000);
            _pollTimer.Tick += delegate { TriggerTickAsync(true, false); };

            _refreshFeedbackTimer = new System.Windows.Forms.Timer { Interval = 1200 };
            _refreshFeedbackTimer.Tick += delegate
            {
                _refreshFeedbackTimer.Stop();
                _refreshJustClicked = false;
                ApplyButtonStyles();
            };

            ApplyTheme();
            StartWakeupListener();
        }

        private void SwitchTab(int index)
        {
            _activeTab = index;
            _navApps.Active = (index == 0);
            _navLogs.Active = (index == 1);
            _navSettings.Active = (index == 2);
            _navAbout.Active = (index == 3);

            _pageApps.Visible = (index == 0);
            _pageLogs.Visible = (index == 1);
            _pageSettings.Visible = (index == 2);
            _pageAbout.Visible = (index == 3);

            if (index == 1) _pageLogs.RefreshLogs();
            else if (index == 2) _pageSettings.RefreshState();
        }

        private void OnSidebarPaint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            // Right 1px divider
            using (Pen pen = new Pen(_theme.Divider))
                g.DrawLine(pen, _sidebar.Width - 1, 0, _sidebar.Width - 1, _sidebar.Height);

            // Brand emblem + title lockup
            ThemeHelper.DrawBrandEmblem(g, new Rectangle(18, 22, 36, 36));

            using (Font fTitle = new Font("Microsoft YaHei UI", 11f, FontStyle.Bold))
            using (Font fSub = new Font("Microsoft YaHei UI", 8f))
            {
                TextRenderer.DrawText(g, "开机自启守护", fTitle, new Rectangle(62, 21, 138, 22), _theme.TextPrimary, TextFormatFlags.Left | TextFormatFlags.NoPrefix);
                string modeStr = AutostartHelper.IsElevated() ? "v2.0 · 管理员引擎" : "v2.0 · 标准模式";
                TextRenderer.DrawText(g, modeStr, fSub, new Rectangle(63, 42, 138, 16), _theme.TextMuted, TextFormatFlags.Left | TextFormatFlags.NoPrefix);
            }
        }

        private void OnMasterCardPaint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using (SolidBrush bg = new SolidBrush(_theme.SidebarBg))
                g.FillRectangle(bg, _masterCard.ClientRectangle);

            Rectangle r = new Rectangle(0, 0, _masterCard.Width - 1, _masterCard.Height - 1);
            using (GraphicsPath p = ThemeHelper.CreateRoundedRect(r, 10))
            using (SolidBrush br = new SolidBrush(_theme.CardBg))
            using (Pen pen = new Pen(_theme.BorderSubtle))
            {
                g.FillPath(br, p);
                g.DrawPath(pen, p);
            }

            // Status dot next to subtitle
            Color dot = _engine.Config.GlobalPaused ? _theme.WarningFg : _theme.SuccessDot;
            using (SolidBrush dbr = new SolidBrush(dot))
                g.FillEllipse(dbr, 12, 35, 7, 7);
        }

        private void ApplyTheme()
        {
            _theme = ThemePalette.Get(_engine.Config.DarkMode);
            ThemeHelper.ApplyWindowChrome(this, _theme.IsDark);

            BackColor = _theme.CanvasBg;
            _sidebar.BackColor = _theme.SidebarBg;
            _contentHost.BackColor = _theme.CanvasBg;
            _pageApps.BackColor = _theme.CanvasBg;

            _navApps.SetTheme(_theme);
            _navLogs.SetTheme(_theme);
            _navSettings.SetTheme(_theme);
            _navAbout.SetTheme(_theme);
            _themeSwitch.SetTheme(_theme);

            _lblMasterTitle.ForeColor = _theme.TextPrimary;
            _lblMasterSub.ForeColor = _engine.Config.GlobalPaused ? _theme.WarningFg : _theme.SuccessFg;
            _tglMaster.SetTheme(_theme);
            _masterCard.Invalidate();

            _lblAppsTitle.ForeColor = _theme.TextPrimary;
            _lblAppsSub.ForeColor = _theme.TextSecondary;
            _statStrip.SetTheme(_theme);
            _appList.SetTheme(_theme);

            _legacyBanner.BackColor = _theme.BannerBg;
            _lblLegacy.ForeColor = _theme.BannerFg;
            _btnMigrate.SetColors(Color.FromArgb(217, 119, 6), Color.FromArgb(180, 83, 9), Color.White, Color.Transparent, false);

            _pageLogs.SetTheme(_theme);
            _pageSettings.SetTheme(_theme);
            _pageAbout.SetTheme(_theme);

            ThemedMenuRenderer renderer = new ThemedMenuRenderer(_theme);
            _appContextMenu.Renderer = renderer;
            _trayMenu.Renderer = renderer;

            ApplyButtonStyles();
            _sidebar.Invalidate();
        }

        private void ApplyButtonStyles()
        {
            _btnAddApp.SetColors(_theme.Accent, _theme.AccentHover, _theme.AccentText, Color.Transparent, false);
            if (_refreshJustClicked)
            {
                _btnRefresh.Text = "已刷新";
                _btnRefresh.SetColors(_theme.SuccessBg, _theme.SuccessBg, _theme.SuccessFg, Color.Transparent, false);
            }
            else
            {
                _btnRefresh.Text = "刷新";
                _btnRefresh.SetColors(_theme.SecondaryBtnBg, _theme.SecondaryBtnHover, _theme.SecondaryBtnText, _theme.SecondaryBtnBorder, true);
            }
        }

        private void OnAddAppClick(object sender, EventArgs e)
        {
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Title = "选择要守护的程序或快捷方式";
                ofd.Filter = "程序或快捷方式 (*.exe;*.lnk)|*.exe;*.lnk|所有文件 (*.*)|*.*";
                ofd.Multiselect = true;
                ofd.DereferenceLinks = false;
                if (ofd.ShowDialog(this) == DialogResult.OK && ofd.FileNames.Length > 0)
                {
                    ImportFileList(ofd.FileNames);
                }
            }
        }

        private void OnManualRefreshClick(object sender, EventArgs e)
        {
            TriggerTickAsync(true, true);
            _refreshJustClicked = true;
            ApplyButtonStyles();
            _refreshFeedbackTimer.Stop();
            _refreshFeedbackTimer.Start();
        }

        private void RequestRestartElevated()
        {
            string err;
            if (AutostartHelper.RestartElevated(_engine.SelfPath, out err))
            {
                ExitApplication();
            }
            else
            {
                MessageBox.Show(this, "已设为默认管理员启动，立即重启未完成：" + err, "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ThemeHelper.ApplyWindowChrome(this, _engine.Config.DarkMode);
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            _engine.AddLog("INFO", "启动守护");
            CheckLegacyBanner();
            TriggerTickAsync(true, true);
            _pollTimer.Start();

            if (_startInTray)
            {
                BeginInvoke(new Action(delegate { Hide(); }));
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_isExiting && e.CloseReason == CloseReason.UserClosing && _engine.Config.MinimizeToTrayOnClose)
            {
                e.Cancel = true;
                Hide();
                if (!_shownTrayTip)
                {
                    _shownTrayTip = true;
                    _trayIcon.ShowBalloonTip(1500, "开机自启守护", "已隐藏到系统托盘。", ToolTipIcon.Info);
                }
                return;
            }
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _isExiting = true;
                try { _wakeupEvent.Set(); } catch { }
                _pollTimer.Dispose();
                _refreshFeedbackTimer.Dispose();
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                foreach (Icon ic in _iconCache.Values)
                {
                    try { ic.Dispose(); } catch { }
                }
                _iconCache.Clear();
            }
            base.Dispose(disposing);
        }

        private void StartWakeupListener()
        {
            _wakeupThread = new Thread(delegate()
            {
                while (!_isExiting)
                {
                    try
                    {
                        _wakeupEvent.WaitOne();
                        if (_isExiting) break;
                        if (IsHandleCreated) BeginInvoke(new Action(RestoreFromTray));
                    }
                    catch { break; }
                }
            });
            _wakeupThread.IsBackground = true;
            _wakeupThread.Start();
        }

        private void RestoreFromTray()
        {
            Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
            BringToFront();
            _engine.ReloadEntriesFromDisk();
            TriggerTickAsync(false, true);
        }

        private void ExitApplication()
        {
            _isExiting = true;
            _trayIcon.Visible = false;
            Close();
            Application.Exit();
        }

        private void TriggerTickAsync(bool allowLaunch, bool notifyUi)
        {
            if (_tickRunning) return;
            _tickRunning = true;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { _engine.Tick(allowLaunch, notifyUi); }
                finally { _tickRunning = false; }
            });
        }

        private void OnEngineStateChanged()
        {
            if (!IsHandleCreated || IsDisposed) return;
            try { BeginInvoke(new Action(RefreshUI)); } catch { }
        }

        private void RefreshUI()
        {
            _pollTimer.Interval = Math.Max(3000, _engine.Config.IntervalSeconds * 1000);
            if (_theme.IsDark != _engine.Config.DarkMode) ApplyTheme();

            bool paused = _engine.Config.GlobalPaused;
            _suppressMasterToggle = true;
            _tglMaster.Checked = !paused;
            _suppressMasterToggle = false;
            _lblMasterSub.Text = paused ? "已暂停" : "守护运行中";
            _lblMasterSub.ForeColor = paused ? _theme.WarningFg : _theme.SuccessFg;
            _masterCard.Invalidate();

            _trayToggleMenu.Text = paused ? "恢复守护" : "暂停守护";

            List<GuardedEntry> snapshot = _engine.GetEntriesSnapshot();
            int runningCount = 0, elevatedCount = 0, missingCount = 0;
            foreach (GuardedEntry e in snapshot)
            {
                if (e.Status == EntryStatus.Running) runningCount++;
                else if (e.Status == EntryStatus.RunningElevated) { runningCount++; elevatedCount++; }
                else if (e.Status == EntryStatus.Missing || e.Status == EntryStatus.LauncherWarning) missingCount++;
            }

            _statStrip.SetStats(snapshot.Count, runningCount, elevatedCount, missingCount);
            _navApps.SetBadge(snapshot.Count.ToString());

            string trayText = string.Format("开机自启守护 ({0}/{1})", runningCount, snapshot.Count);
            if (trayText.Length > 63) trayText = trayText.Substring(0, 63);
            _trayIcon.Text = trayText;

            _currentEntries = snapshot;
            _appList.SetEntries(_currentEntries);
        }

        // --- Drag & Drop Import ---
        private void OnFilesDragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effect = DragDropEffects.Copy;
                _appList.SetDragHover(true);
            }
            else
            {
                e.Effect = DragDropEffects.None;
            }
        }

        private void OnFilesDragLeave(object sender, EventArgs e)
        {
            _appList.SetDragHover(false);
        }

        private void OnFilesDragDrop(object sender, DragEventArgs e)
        {
            _appList.SetDragHover(false);
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files != null && files.Length > 0) ImportFileList(files);
        }

        private void ImportFileList(string[] files)
        {
            int ok = 0;
            List<string> failed = new List<string>();
            foreach (string f in files)
            {
                string msg;
                if (_engine.ImportFile(f, out msg)) ok++;
                else failed.Add(Path.GetFileName(f) + "：" + msg);
            }

            if (ok > 0)
            {
                SwitchTab(0);
                TriggerTickAsync(true, true);
            }
            if (failed.Count > 0)
            {
                MessageBox.Show(this, "以下文件未能导入：\n" + string.Join("\n", failed.ToArray()), "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void CheckLegacyBanner()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool legacy = AutostartHelper.IsLegacyGuardianRunning(_engine.SelfPath);
                if (IsHandleCreated && !IsDisposed)
                {
                    try { BeginInvoke(new Action(delegate { _legacyBanner.Visible = legacy; })); } catch { }
                }
            });
        }

        private void OnMigrateLegacyClick(object sender, EventArgs e)
        {
            string err;
            if (AutostartHelper.RunElevatedAction(_engine.SelfPath, "--install-task", out err))
            {
                _legacyBanner.Visible = false;
                _engine.AddLog("INFO", "已替换旧版计划任务");
                MessageBox.Show(this, "已替换完成，旧的“程序”文件夹可以删除了。", "完成", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                MessageBox.Show(this, "替换失败：" + err, "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private Icon GetAppIcon(string path)
        {
            if (string.IsNullOrEmpty(path)) return SystemIcons.Application;
            Icon cached;
            if (_iconCache.TryGetValue(path, out cached)) return cached;
            try
            {
                if (File.Exists(path))
                {
                    Icon extracted = Icon.ExtractAssociatedIcon(path);
                    if (extracted != null)
                    {
                        _iconCache[path] = extracted;
                        return extracted;
                    }
                }
            }
            catch { }
            return SystemIcons.Application;
        }

        private void OnAppItemRightClicked(GuardedEntry entry)
        {
            if (entry != null)
            {
                _ctxTogglePause.Text = entry.IsPaused ? "恢复守护此项" : "暂停守护此项";
                _ctxLaunch.Enabled = (entry.TargetPath != null);
                _ctxOpenTargetDir.Enabled = (entry.TargetPath != null);
                _ctxPrivMenu.Enabled = (entry.TargetPath != null);

                _ctxPrivAuto.Checked = (entry.PrivilegeMode == LaunchPrivilegeMode.Auto);
                _ctxPrivStd.Checked = (entry.PrivilegeMode == LaunchPrivilegeMode.Standard);
                _ctxPrivAdmin.Checked = (entry.PrivilegeMode == LaunchPrivilegeMode.Admin);
                _ctxPrivAuto.Text = string.Format("自动识别（当前：{0}）", entry.AutoRequiresAdmin ? "管理员" : "普通权限");
            }
        }

        private void SetSelectedPrivilegeMode(LaunchPrivilegeMode mode)
        {
            GuardedEntry entry = _appList.SelectedEntry;
            if (entry != null) _engine.SetEntryPrivilegeMode(entry.TargetPath, mode);
        }

        private void OnAppItemDoubleClicked(GuardedEntry entry)
        {
            if (entry != null && entry.TargetPath != null)
            {
                string privDesc = entry.PrivilegeMode == LaunchPrivilegeMode.Auto
                    ? string.Format("自动识别 → {0}（{1}）", entry.AutoRequiresAdmin ? "管理员" : "普通权限", entry.AutoPrivilegeReason ?? "普通权限")
                    : (entry.PrivilegeMode == LaunchPrivilegeMode.Admin ? "手动指定：管理员权限" : "手动指定：普通权限");

                string info = string.Format(
                    "名称：{0}\n路径：{1}\n参数：{2}\n启动权限：{3}\n运行状态：{4}",
                    entry.DisplayName,
                    entry.TargetPath,
                    string.IsNullOrEmpty(entry.Arguments) ? "无" : entry.Arguments,
                    privDesc,
                    entry.StatusDetail);
                MessageBox.Show(this, info, "守护项详情", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void OnCtxLaunch(object sender, EventArgs e)
        {
            GuardedEntry entry = _appList.SelectedEntry;
            if (entry != null) _engine.LaunchEntryNow(entry.TargetPath);
        }

        private void OnCtxTogglePause(object sender, EventArgs e)
        {
            GuardedEntry entry = _appList.SelectedEntry;
            if (entry != null) _engine.SetEntryPaused(entry.TargetPath, !entry.IsPaused);
        }

        private void OnCtxOpenTargetDir(object sender, EventArgs e)
        {
            GuardedEntry entry = _appList.SelectedEntry;
            if (entry != null && !string.IsNullOrEmpty(entry.TargetPath)) OpenFileSelectedInExplorer(entry.TargetPath);
        }

        private void OnCtxRemove(object sender, EventArgs e)
        {
            GuardedEntry entry = _appList.SelectedEntry;
            if (entry != null) _engine.RemoveEntry(entry.TargetPath);
        }

        private static void OpenFileSelectedInExplorer(string filePath)
        {
            try { Process.Start("explorer.exe", "/select,\"" + filePath + "\""); } catch { }
        }
    }
}
