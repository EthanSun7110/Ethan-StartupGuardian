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
        private readonly ToolStripMenuItem _trayToggleMenu;
        private readonly System.Windows.Forms.Timer _pollTimer;
        private readonly System.Windows.Forms.Timer _refreshFeedbackTimer;

        private readonly Label _lblSummary;
        private readonly Label _lblMasterBadge;
        private readonly Button _btnTogglePause;
        private readonly Button _btnRefresh;
        private readonly Button _btnAdminMode;
        private readonly Button _btnSettings;
        private readonly Panel _legacyBanner;

        private readonly AppListPanel _appList;
        private readonly ContextMenuStrip _appContextMenu;
        private readonly ToolStripMenuItem _ctxLaunch;
        private readonly ToolStripMenuItem _ctxTogglePause;
        private readonly ToolStripMenuItem _ctxOpenTargetDir;
        private readonly ToolStripMenuItem _ctxRemove;

        private readonly Dictionary<string, Icon> _iconCache = new Dictionary<string, Icon>(StringComparer.OrdinalIgnoreCase);

        private List<GuardedEntry> _currentEntries = new List<GuardedEntry>();
        private bool _isExiting;
        private bool _tickRunning;
        private bool _shownTrayTip;
        private Thread _wakeupThread;

        private static readonly Color BgMain = Color.FromArgb(245, 246, 248);
        private static readonly Color BgCard = Color.White;
        private static readonly Color BorderSubtle = Color.FromArgb(228, 232, 238);
        private static readonly Color TextPrimary = Color.FromArgb(24, 24, 27);
        private static readonly Color TextSecondary = Color.FromArgb(113, 113, 122);
        private static readonly Color AccentBlue = Color.FromArgb(37, 99, 235);

        public MainForm(GuardianEngine engine, bool startInTray, EventWaitHandle wakeupEvent)
        {
            _engine = engine;
            _startInTray = startInTray;
            _wakeupEvent = wakeupEvent;

            Text = "开机自启守护" + (AutostartHelper.IsElevated() ? " [管理员]" : "");
            MinimumSize = new Size(740, 440);
            Size = new Size(800, 520);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = BgMain;
            Font = new Font("Microsoft YaHei UI", 9.5f);
            AllowDrop = true;
            DragEnter += OnFilesDragEnter;
            DragDrop += OnFilesDragDrop;

            try { Icon = Icon.ExtractAssociatedIcon(_engine.SelfPath); } catch { }

            // --- Header Panel ---
            Panel header = new Panel
            {
                Dock = DockStyle.Top,
                Height = 80,
                BackColor = BgCard,
                Padding = new Padding(20, 14, 20, 12)
            };
            header.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen pen = new Pen(BorderSubtle))
                    e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
            };

            Label lblTitle = new Label
            {
                Text = "开机自启守护",
                Font = new Font("Microsoft YaHei UI", 13.5f, FontStyle.Bold),
                ForeColor = TextPrimary,
                Location = new Point(20, 14),
                AutoSize = true
            };
            header.Controls.Add(lblTitle);

            _lblMasterBadge = new Label
            {
                Text = "运行中",
                Font = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(22, 163, 74),
                BackColor = Color.FromArgb(220, 252, 231),
                Location = new Point(156, 18),
                AutoSize = true,
                Padding = new Padding(7, 2, 7, 2)
            };
            header.Controls.Add(_lblMasterBadge);

            _lblSummary = new Label
            {
                Text = "",
                Font = new Font("Microsoft YaHei UI", 8.5f),
                ForeColor = TextSecondary,
                Location = new Point(20, 48),
                AutoSize = true
            };
            header.Controls.Add(_lblSummary);

            // Header action buttons (right-aligned)
            FlowLayoutPanel btnBar = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.RightToLeft,
                Dock = DockStyle.Right,
                Width = 432,
                Padding = new Padding(0, 10, 0, 0),
                BackColor = Color.Transparent
            };

            _btnSettings = CreateButton("设置", Color.FromArgb(241, 245, 249), TextPrimary, 64);
            _btnSettings.Click += OnOpenSettings;

            _btnAdminMode = CreateButton("以管理员模式启动", Color.FromArgb(241, 245, 249), TextPrimary, 140);
            _btnAdminMode.Click += OnToggleAdminMode;

            _btnRefresh = CreateButton("刷新", Color.FromArgb(241, 245, 249), TextPrimary, 78);
            _btnRefresh.Click += OnManualRefreshClick;

            _btnTogglePause = CreateButton("暂停守护", AccentBlue, Color.White, 88);
            _btnTogglePause.Click += delegate { _engine.SetGlobalPaused(!_engine.Config.GlobalPaused); };

            btnBar.Controls.Add(_btnSettings);
            btnBar.Controls.Add(_btnAdminMode);
            btnBar.Controls.Add(_btnRefresh);
            btnBar.Controls.Add(_btnTogglePause);
            header.Controls.Add(btnBar);

            // --- Legacy Migration Banner ---
            _legacyBanner = new Panel
            {
                Dock = DockStyle.Top,
                Height = 40,
                BackColor = Color.FromArgb(254, 243, 199),
                Visible = false,
                Padding = new Padding(20, 0, 20, 0)
            };
            Label lblLegacy = new Label
            {
                Text = "检测到旧版守护任务仍在运行，可一键替换。",
                ForeColor = Color.FromArgb(146, 64, 14),
                Font = new Font("Microsoft YaHei UI", 9f),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };
            Button btnMigrate = CreateButton("一键替换", Color.FromArgb(217, 119, 6), Color.White, 90);
            btnMigrate.Dock = DockStyle.Right;
            btnMigrate.Height = 28;
            btnMigrate.Click += OnMigrateLegacyClick;
            _legacyBanner.Controls.Add(lblLegacy);
            _legacyBanner.Controls.Add(btnMigrate);

            // --- Bottom Footer Bar ---
            Panel footerBar = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 44,
                BackColor = BgCard,
                Padding = new Padding(16, 7, 16, 7)
            };
            footerBar.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen pen = new Pen(BorderSubtle))
                    e.Graphics.DrawLine(pen, 0, 0, footerBar.Width, 0);
            };

            Button btnLog = CreateButton("查看日志", Color.FromArgb(241, 245, 249), TextPrimary, 84);
            btnLog.Height = 30;
            btnLog.Dock = DockStyle.Left;
            btnLog.Click += OnOpenLogs;

            Button btnGuide = CreateButton("使用说明", Color.FromArgb(239, 246, 255), AccentBlue, 84);
            btnGuide.Height = 30;
            btnGuide.Dock = DockStyle.Right;
            btnGuide.Click += OnOpenGuide;

            footerBar.Controls.Add(btnLog);
            footerBar.Controls.Add(btnGuide);

            // --- Center App List ---
            Panel listWrapper = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(16, 12, 16, 12),
                BackColor = BgMain
            };

            _appList = new AppListPanel(GetAppIcon)
            {
                Dock = DockStyle.Fill,
                BackColor = BgMain,
                AllowDrop = true
            };
            _appList.ItemRightClicked += OnAppItemRightClicked;
            _appList.ItemDoubleClicked += OnAppItemDoubleClicked;
            _appList.DragEnter += OnFilesDragEnter;
            _appList.DragDrop += OnFilesDragDrop;

            _appContextMenu = new ContextMenuStrip();
            _ctxLaunch = new ToolStripMenuItem("立即启动", null, OnCtxLaunch);
            _ctxTogglePause = new ToolStripMenuItem("暂停守护此项", null, OnCtxTogglePause);
            _ctxOpenTargetDir = new ToolStripMenuItem("打开程序目录", null, OnCtxOpenTargetDir);
            _ctxRemove = new ToolStripMenuItem("移除守护", null, OnCtxRemove);
            _appContextMenu.Items.AddRange(new ToolStripItem[]
            {
                _ctxLaunch,
                _ctxTogglePause,
                new ToolStripSeparator(),
                _ctxOpenTargetDir,
                _ctxRemove
            });
            _appList.ContextMenuStrip = _appContextMenu;

            listWrapper.Controls.Add(_appList);

            Controls.Add(listWrapper);
            Controls.Add(footerBar);
            Controls.Add(_legacyBanner);
            Controls.Add(header);

            // --- System Tray ---
            ContextMenuStrip trayMenu = new ContextMenuStrip();
            trayMenu.Items.Add("打开主界面", null, delegate { RestoreFromTray(); });
            _trayToggleMenu = new ToolStripMenuItem("暂停守护", null, delegate { _engine.SetGlobalPaused(!_engine.Config.GlobalPaused); });
            trayMenu.Items.Add(_trayToggleMenu);
            trayMenu.Items.Add("刷新", null, delegate { TriggerTickAsync(true, true); });
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add("退出", null, delegate { ExitApplication(); });

            _trayIcon = new NotifyIcon
            {
                Icon = Icon ?? SystemIcons.Shield,
                Text = "开机自启守护",
                Visible = true,
                ContextMenuStrip = trayMenu
            };
            _trayIcon.DoubleClick += delegate { RestoreFromTray(); };

            // --- Timers ---
            _engine.StateChanged += OnEngineStateChanged;

            _pollTimer = new System.Windows.Forms.Timer();
            _pollTimer.Interval = Math.Max(3000, _engine.Config.IntervalSeconds * 1000);
            _pollTimer.Tick += delegate { TriggerTickAsync(true, false); };

            _refreshFeedbackTimer = new System.Windows.Forms.Timer { Interval = 1200 };
            _refreshFeedbackTimer.Tick += delegate
            {
                _refreshFeedbackTimer.Stop();
                _btnRefresh.Text = "刷新";
                _btnRefresh.BackColor = Color.FromArgb(241, 245, 249);
                _btnRefresh.ForeColor = TextPrimary;
            };

            StartWakeupListener();
        }

        private void OnManualRefreshClick(object sender, EventArgs e)
        {
            TriggerTickAsync(true, true);
            _btnRefresh.Text = "✓ 已刷新";
            _btnRefresh.BackColor = Color.FromArgb(220, 252, 231);
            _btnRefresh.ForeColor = Color.FromArgb(22, 163, 74);
            _refreshFeedbackTimer.Stop();
            _refreshFeedbackTimer.Start();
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
                        if (IsHandleCreated)
                        {
                            BeginInvoke(new Action(RestoreFromTray));
                        }
                    }
                    catch
                    {
                        break;
                    }
                }
            });
            _wakeupThread.IsBackground = true;
            _wakeupThread.Start();
        }

        private void RestoreFromTray()
        {
            Show();
            if (WindowState == FormWindowState.Minimized)
                WindowState = FormWindowState.Normal;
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
                try
                {
                    _engine.Tick(allowLaunch, notifyUi);
                }
                finally
                {
                    _tickRunning = false;
                }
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
            UpdateAdminModeButton();

            bool paused = _engine.Config.GlobalPaused;
            if (paused)
            {
                _lblMasterBadge.Text = "已暂停";
                _lblMasterBadge.ForeColor = Color.FromArgb(180, 83, 9);
                _lblMasterBadge.BackColor = Color.FromArgb(254, 243, 199);
                _btnTogglePause.Text = "恢复守护";
                _btnTogglePause.BackColor = Color.FromArgb(22, 163, 74);
                _trayToggleMenu.Text = "恢复守护";
            }
            else
            {
                _lblMasterBadge.Text = "运行中";
                _lblMasterBadge.ForeColor = Color.FromArgb(22, 163, 74);
                _lblMasterBadge.BackColor = Color.FromArgb(220, 252, 231);
                _btnTogglePause.Text = "暂停守护";
                _btnTogglePause.BackColor = AccentBlue;
                _trayToggleMenu.Text = "暂停守护";
            }

            List<GuardedEntry> snapshot = _engine.GetEntriesSnapshot();
            int runningCount = 0, missingCount = 0;
            foreach (GuardedEntry e in snapshot)
            {
                if (e.Status == EntryStatus.Running || e.Status == EntryStatus.RunningElevated) runningCount++;
                else if (e.Status == EntryStatus.Missing) missingCount++;
            }

            _lblSummary.Text = string.Format("共 {0} 项 · {1} 运行中 · {2} 未运行", snapshot.Count, runningCount, missingCount);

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
                e.Effect = DragDropEffects.Copy;
            else
                e.Effect = DragDropEffects.None;
        }

        private void OnFilesDragDrop(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files == null || files.Length == 0) return;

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

        private void UpdateAdminModeButton()
        {
            bool runAsAdmin = AutostartHelper.IsRunAsAdminEnabled(_engine.SelfPath);
            bool elevated = AutostartHelper.IsElevated();
            if (runAsAdmin && elevated)
            {
                _btnAdminMode.Text = "✓ 以管理员模式启动";
                _btnAdminMode.BackColor = Color.FromArgb(220, 252, 231);
                _btnAdminMode.ForeColor = Color.FromArgb(22, 163, 74);
            }
            else if (runAsAdmin)
            {
                _btnAdminMode.Text = "以管理员模式启动";
                _btnAdminMode.BackColor = Color.FromArgb(254, 243, 199);
                _btnAdminMode.ForeColor = Color.FromArgb(146, 64, 14);
            }
            else
            {
                _btnAdminMode.Text = "以管理员模式启动";
                _btnAdminMode.BackColor = Color.FromArgb(241, 245, 249);
                _btnAdminMode.ForeColor = TextPrimary;
            }
        }

        private void OnToggleAdminMode(object sender, EventArgs e)
        {
            bool runAsAdmin = AutostartHelper.IsRunAsAdminEnabled(_engine.SelfPath);
            bool elevated = AutostartHelper.IsElevated();

            if (runAsAdmin && elevated)
            {
                DialogResult res = MessageBox.Show(
                    this,
                    "已开启默认以管理员模式启动，是否关闭？",
                    "以管理员模式启动",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);
                if (res == DialogResult.Yes)
                {
                    AutostartHelper.SetRunAsAdmin(_engine.SelfPath, false);
                    _engine.AddLog("INFO", "已关闭以管理员模式启动");
                    UpdateAdminModeButton();
                }
                return;
            }

            try
            {
                AutostartHelper.SetRunAsAdmin(_engine.SelfPath, true);
                _engine.AddLog("INFO", "已开启以管理员模式启动");
                UpdateAdminModeButton();

                if (!elevated)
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
                else
                {
                    MessageBox.Show(this, "已开启，以后打开本程序都会自动以管理员模式运行。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "设置失败：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OnOpenSettings(object sender, EventArgs e)
        {
            using (SettingsForm dlg = new SettingsForm(_engine))
            {
                dlg.ShowDialog(this);
                CheckLegacyBanner();
                RefreshUI();
            }
        }

        private void OnOpenLogs(object sender, EventArgs e)
        {
            using (LogForm dlg = new LogForm(_engine))
            {
                dlg.ShowDialog(this);
            }
        }

        private void OnOpenGuide(object sender, EventArgs e)
        {
            using (GuideForm dlg = new GuideForm())
            {
                dlg.ShowDialog(this);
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
            }
        }

        private void OnAppItemDoubleClicked(GuardedEntry entry)
        {
            if (entry != null && entry.TargetPath != null)
            {
                string info = string.Format(
                    "名称：{0}\n路径：{1}\n参数：{2}\n状态：{3}",
                    entry.DisplayName,
                    entry.TargetPath,
                    string.IsNullOrEmpty(entry.Arguments) ? "无" : entry.Arguments,
                    entry.StatusDetail);
                MessageBox.Show(this, info, "详情", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private GuardedEntry GetSelectedEntry()
        {
            return _appList.SelectedEntry;
        }

        private void OnCtxLaunch(object sender, EventArgs e)
        {
            GuardedEntry entry = GetSelectedEntry();
            if (entry != null) _engine.LaunchEntryNow(entry.TargetPath);
        }

        private void OnCtxTogglePause(object sender, EventArgs e)
        {
            GuardedEntry entry = GetSelectedEntry();
            if (entry != null) _engine.SetEntryPaused(entry.TargetPath, !entry.IsPaused);
        }

        private void OnCtxOpenTargetDir(object sender, EventArgs e)
        {
            GuardedEntry entry = GetSelectedEntry();
            if (entry != null && !string.IsNullOrEmpty(entry.TargetPath))
                OpenFileSelectedInExplorer(entry.TargetPath);
        }

        private void OnCtxRemove(object sender, EventArgs e)
        {
            GuardedEntry entry = GetSelectedEntry();
            if (entry != null) _engine.RemoveEntry(entry.TargetPath);
        }

        private static void OpenPathInExplorer(string path)
        {
            try { Process.Start("explorer.exe", "\"" + path + "\""); } catch { }
        }

        private static void OpenFileSelectedInExplorer(string filePath)
        {
            try { Process.Start("explorer.exe", "/select,\"" + filePath + "\""); } catch { }
        }

        private static Button CreateButton(string text, Color back, Color fore, int width)
        {
            Button btn = new Button
            {
                Text = text,
                BackColor = back,
                ForeColor = fore,
                FlatStyle = FlatStyle.Flat,
                Size = new Size(width, 32),
                Cursor = Cursors.Hand,
                Margin = new Padding(6, 0, 0, 0),
                Font = new Font("Microsoft YaHei UI", 9f)
            };
            btn.FlatAppearance.BorderSize = 0;
            return btn;
        }

        private static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        {
            int d = radius * 2;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    internal sealed class LogForm : Form
    {
        private readonly GuardianEngine _engine;
        private readonly ListBox _list;

        public LogForm(GuardianEngine engine)
        {
            _engine = engine;
            Text = "运行日志";
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(640, 400);
            MinimumSize = new Size(480, 300);
            BackColor = Color.White;
            Font = new Font("Microsoft YaHei UI", 9f);

            Panel bottom = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 44,
                Padding = new Padding(12, 7, 12, 7),
                BackColor = Color.FromArgb(248, 250, 252)
            };

            Button btnOpenFile = new Button
            {
                Text = "打开日志文件",
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(226, 232, 240),
                ForeColor = Color.FromArgb(30, 41, 59),
                Size = new Size(104, 30),
                Dock = DockStyle.Left,
                Cursor = Cursors.Hand
            };
            btnOpenFile.FlatAppearance.BorderSize = 0;
            btnOpenFile.Click += delegate
            {
                try
                {
                    if (File.Exists(_engine.LogPath)) Process.Start(_engine.LogPath);
                    else Process.Start("explorer.exe", "\"" + _engine.DataDir + "\"");
                }
                catch { }
            };

            Button btnClear = new Button
            {
                Text = "清空",
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(226, 232, 240),
                ForeColor = Color.FromArgb(30, 41, 59),
                Size = new Size(68, 30),
                Location = new Point(124, 7),
                Cursor = Cursors.Hand
            };
            btnClear.FlatAppearance.BorderSize = 0;
            btnClear.Click += delegate { _engine.ClearMemoryLogs(); LoadLogs(); };

            Button btnClose = new Button
            {
                Text = "关闭",
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                Size = new Size(76, 30),
                Dock = DockStyle.Right,
                Cursor = Cursors.Hand
            };
            btnClose.FlatAppearance.BorderSize = 0;
            btnClose.Click += delegate { Close(); };

            bottom.Controls.Add(btnOpenFile);
            bottom.Controls.Add(btnClear);
            bottom.Controls.Add(btnClose);

            _list = new ListBox
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.None,
                Font = new Font("Consolas", 9f),
                ForeColor = Color.FromArgb(51, 65, 85),
                BackColor = Color.White,
                IntegralHeight = false
            };

            Controls.Add(_list);
            Controls.Add(bottom);

            LoadLogs();
        }

        private void LoadLogs()
        {
            List<LogItem> logs = _engine.GetRecentLogs();
            _list.BeginUpdate();
            _list.Items.Clear();
            for (int i = logs.Count - 1; i >= 0; i--)
            {
                LogItem item = logs[i];
                _list.Items.Add(string.Format("{0:HH:mm:ss} [{1}] {2}", item.Time, item.Level, item.Message));
            }
            _list.EndUpdate();
        }
    }

    internal sealed class GuideForm : Form
    {
        public GuideForm()
        {
            Text = "使用说明";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.White;
            Font = new Font("Microsoft YaHei UI", 9.5f);
            ClientSize = new Size(410, 310);

            int y = 20;

            Label lblHeader = new Label
            {
                Text = "开机自启守护",
                Font = new Font("Microsoft YaHei UI", 13f, FontStyle.Bold),
                ForeColor = Color.FromArgb(24, 24, 27),
                Location = new Point(22, y),
                AutoSize = true
            };
            Controls.Add(lblHeader);
            y += 34;

            Label lblFuncTitle = new Label
            {
                Text = "功能",
                Font = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold),
                ForeColor = Color.FromArgb(37, 99, 235),
                Location = new Point(22, y),
                AutoSize = true
            };
            Controls.Add(lblFuncTitle);
            y += 24;

            Label lblFuncBody = new Label
            {
                Text = "让你添加的软件时刻保持运行，退出后后台自动重新打开。\n本软件可随意放在任意位置，不依赖文件夹。",
                ForeColor = Color.FromArgb(63, 63, 70),
                Location = new Point(22, y),
                Size = new Size(366, 40)
            };
            Controls.Add(lblFuncBody);
            y += 48;

            Label lblHowTitle = new Label
            {
                Text = "操作",
                Font = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold),
                ForeColor = Color.FromArgb(37, 99, 235),
                Location = new Point(22, y),
                AutoSize = true
            };
            Controls.Add(lblHowTitle);
            y += 24;

            Label lblHowBody = new Label
            {
                Text =
                    "1. 把软件或快捷方式直接拖进窗口（或拖到本 EXE 上）即可添加。\n" +
                    "2. 右键列表中的软件，可单独暂停、立即启动或移除守护。\n" +
                    "3. 点顶部「刷新」查看最新状态，「设置」里可开启开机自启。\n" +
                    "4. 关闭窗口会自动缩到右下角托盘，后台继续守护。",
                ForeColor = Color.FromArgb(63, 63, 70),
                Location = new Point(22, y),
                Size = new Size(366, 88)
            };
            Controls.Add(lblHowBody);
            y += 98;

            Panel sep = new Panel
            {
                BackColor = Color.FromArgb(228, 232, 238),
                Location = new Point(22, y),
                Size = new Size(366, 1)
            };
            Controls.Add(sep);
            y += 14;

            Label lblAuthor = new Label
            {
                Text = "作者：EthanSun",
                Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(113, 113, 122),
                Location = new Point(22, y + 4),
                AutoSize = true
            };
            Controls.Add(lblAuthor);

            Button btnOk = new Button
            {
                Text = "知道了",
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Size = new Size(84, 30),
                Location = new Point(304, y - 1),
                Cursor = Cursors.Hand
            };
            btnOk.FlatAppearance.BorderSize = 0;
            btnOk.Click += delegate { Close(); };
            Controls.Add(btnOk);
        }
    }

    internal sealed class AppListPanel : Control
    {
        private readonly Func<string, Icon> _iconProvider;
        private readonly VScrollBar _vScroll;
        private List<GuardedEntry> _entries = new List<GuardedEntry>();
        private int _selectedIndex = -1;
        private int _hoverIndex = -1;
        private const int ItemHeight = 64;

        private static readonly Color BgMain = Color.FromArgb(245, 246, 248);
        private static readonly Color BgCard = Color.White;
        private static readonly Color BorderSubtle = Color.FromArgb(228, 232, 238);
        private static readonly Color TextPrimary = Color.FromArgb(24, 24, 27);
        private static readonly Color TextSecondary = Color.FromArgb(113, 113, 122);

        public event Action<GuardedEntry> ItemRightClicked;
        public event Action<GuardedEntry> ItemDoubleClicked;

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

            _vScroll = new VScrollBar
            {
                Dock = DockStyle.Right,
                Visible = false
            };
            _vScroll.Scroll += delegate { Invalidate(); };
            Controls.Add(_vScroll);
        }

        public void SetEntries(List<GuardedEntry> entries)
        {
            _entries = entries ?? new List<GuardedEntry>();
            if (_selectedIndex >= _entries.Count) _selectedIndex = _entries.Count - 1;
            if (_hoverIndex >= _entries.Count) _hoverIndex = -1;
            UpdateScrollBar();
            Invalidate();
        }

        private void UpdateScrollBar()
        {
            int totalHeight = _entries.Count * ItemHeight;
            int viewHeight = Math.Max(1, ClientSize.Height);
            if (totalHeight > viewHeight)
            {
                _vScroll.Visible = true;
                _vScroll.Minimum = 0;
                _vScroll.Maximum = totalHeight;
                _vScroll.LargeChange = viewHeight;
                _vScroll.SmallChange = ItemHeight;
                int maxVal = Math.Max(0, totalHeight - viewHeight);
                if (_vScroll.Value > maxVal) _vScroll.Value = maxVal;
            }
            else
            {
                _vScroll.Visible = false;
                _vScroll.Value = 0;
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            UpdateScrollBar();
            Invalidate();
        }

        protected override void OnPaintBackground(PaintEventArgs pevent)
        {
            // Handled entirely in OnPaint inside the double buffer to prevent all flicker.
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            using (SolidBrush bg = new SolidBrush(BgMain))
                g.FillRectangle(bg, ClientRectangle);

            if (_entries.Count == 0)
            {
                using (Font emptyFont = new Font("Microsoft YaHei UI", 10f))
                {
                    TextRenderer.DrawText(g, "暂无守护项，拖入软件或快捷方式即可添加", emptyFont, ClientRectangle, TextSecondary, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
                return;
            }

            int scrollY = _vScroll.Visible ? _vScroll.Value : 0;
            int contentWidth = ClientSize.Width - (_vScroll.Visible ? _vScroll.Width : 0);

            using (Font nameFont = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold))
            using (Font subFont = new Font("Microsoft YaHei UI", 8.5f))
            using (Font badgeFont = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Bold))
            {
                for (int i = 0; i < _entries.Count; i++)
                {
                    int y = i * ItemHeight - scrollY;
                    if (y + ItemHeight < 0 || y > ClientSize.Height) continue;

                    GuardedEntry entry = _entries[i];
                    Rectangle card = new Rectangle(2, y + 3, contentWidth - 6, ItemHeight - 6);
                    bool isSelected = (i == _selectedIndex);
                    bool isHover = (i == _hoverIndex);

                    Color cardBg = isSelected ? Color.FromArgb(239, 246, 255) : (isHover ? Color.FromArgb(250, 251, 252) : BgCard);
                    Color borderColor = isSelected ? Color.FromArgb(147, 197, 253) : BorderSubtle;

                    using (GraphicsPath path = RoundedRect(card, 7))
                    using (SolidBrush cardBrush = new SolidBrush(cardBg))
                    using (Pen borderPen = new Pen(borderColor))
                    {
                        g.FillPath(cardBrush, path);
                        g.DrawPath(borderPen, path);
                    }

                    Icon appIcon = _iconProvider(entry.TargetPath);
                    if (appIcon != null)
                    {
                        g.DrawIcon(appIcon, new Rectangle(card.X + 14, card.Y + (card.Height - 32) / 2, 32, 32));
                    }

                    string badgeText;
                    Color badgeFg, badgeBg;
                    GetBadgeStyle(entry.Status, out badgeText, out badgeFg, out badgeBg);

                    Size badgeSize = TextRenderer.MeasureText(badgeText, badgeFont);
                    int pillW = badgeSize.Width + 14;
                    int pillH = 24;
                    Rectangle pillRect = new Rectangle(card.Right - pillW - 14, card.Y + (card.Height - pillH) / 2, pillW, pillH);

                    using (GraphicsPath pillPath = RoundedRect(pillRect, 12))
                    using (SolidBrush pillBrush = new SolidBrush(badgeBg))
                    {
                        g.FillPath(pillBrush, pillPath);
                    }
                    TextRenderer.DrawText(g, badgeText, badgeFont, pillRect, badgeFg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

                    int textLeft = card.X + 58;
                    int textWidth = Math.Max(100, pillRect.Left - textLeft - 12);

                    Rectangle nameRect = new Rectangle(textLeft, card.Y + 9, textWidth, 21);
                    TextRenderer.DrawText(g, entry.DisplayName, nameFont, nameRect, TextPrimary, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                    string subText = entry.StatusDetail;
                    if (!string.IsNullOrEmpty(entry.TargetPath))
                    {
                        subText = Path.GetFileName(entry.TargetPath) + " · " + entry.StatusDetail;
                    }
                    Rectangle subRect = new Rectangle(textLeft, card.Y + 32, textWidth, 19);
                    Color subColor = (entry.Status == EntryStatus.LauncherWarning) ? Color.FromArgb(180, 83, 9) : TextSecondary;
                    TextRenderer.DrawText(g, subText, subFont, subRect, subColor, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                }
            }
        }

        private int HitTest(Point pt)
        {
            int scrollY = _vScroll.Visible ? _vScroll.Value : 0;
            int idx = (pt.Y + scrollY) / ItemHeight;
            if (idx >= 0 && idx < _entries.Count) return idx;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int idx = HitTest(e.Location);
            if (idx != _hoverIndex)
            {
                _hoverIndex = idx;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hoverIndex != -1)
            {
                _hoverIndex = -1;
                Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            int idx = HitTest(e.Location);
            if (idx != _selectedIndex)
            {
                _selectedIndex = idx;
                Invalidate();
            }
            if (e.Button == MouseButtons.Right && idx >= 0)
            {
                Action<GuardedEntry> handler = ItemRightClicked;
                if (handler != null) handler(_entries[idx]);
            }
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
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
            if (!_vScroll.Visible) return;
            int maxVal = Math.Max(0, _vScroll.Maximum - _vScroll.LargeChange);
            int next = _vScroll.Value - (e.Delta / 120) * (ItemHeight / 2);
            if (next < 0) next = 0;
            if (next > maxVal) next = maxVal;
            if (next != _vScroll.Value)
            {
                _vScroll.Value = next;
                Invalidate();
            }
        }

        private static void GetBadgeStyle(EntryStatus status, out string text, out Color fg, out Color bg)
        {
            switch (status)
            {
                case EntryStatus.Running:
                    text = "运行中";
                    fg = Color.FromArgb(22, 163, 74);
                    bg = Color.FromArgb(220, 252, 231);
                    break;
                case EntryStatus.RunningElevated:
                    text = "运行中 (高权限)";
                    fg = Color.FromArgb(3, 105, 161);
                    bg = Color.FromArgb(224, 242, 254);
                    break;
                case EntryStatus.Missing:
                    text = "未运行";
                    fg = Color.FromArgb(220, 38, 38);
                    bg = Color.FromArgb(254, 226, 226);
                    break;
                case EntryStatus.Paused:
                    text = "已暂停";
                    fg = Color.FromArgb(71, 85, 105);
                    bg = Color.FromArgb(226, 232, 240);
                    break;
                case EntryStatus.LauncherWarning:
                    text = "疑似启动器";
                    fg = Color.FromArgb(180, 83, 9);
                    bg = Color.FromArgb(254, 243, 199);
                    break;
                default:
                    text = "不支持";
                    fg = Color.FromArgb(100, 116, 139);
                    bg = Color.FromArgb(241, 245, 249);
                    break;
            }
        }

        private static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        {
            int d = radius * 2;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
