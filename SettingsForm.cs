using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace StartupGuardianUI
{
    public sealed class SettingsForm : Form
    {
        private readonly GuardianEngine _engine;
        private readonly NumericUpDown _numInterval;
        private readonly NumericUpDown _numRetry;
        private readonly CheckBox _chkMinToTray;
        private readonly Label _lblAutostartState;
        private readonly Button _btnTaskAutostart;
        private readonly Button _btnRegAutostart;
        private readonly Button _btnDisableAutostart;

        public SettingsForm(GuardianEngine engine)
        {
            _engine = engine;

            Text = "守护设置";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.FromArgb(248, 250, 252);
            Font = new Font("Microsoft YaHei UI", 9.5f);
            ClientSize = new Size(440, 345);

            int y = 20;

            Label lblTitle1 = new Label
            {
                Text = "检测与守护策略",
                Font = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                Location = new Point(20, y),
                AutoSize = true
            };
            Controls.Add(lblTitle1);
            y += 32;

            Label lblInterval = new Label
            {
                Text = "检查间隔（秒）：",
                Location = new Point(24, y + 4),
                AutoSize = true,
                ForeColor = Color.FromArgb(51, 65, 85)
            };
            _numInterval = new NumericUpDown
            {
                Minimum = 3,
                Maximum = 3600,
                Value = Math.Max(3, Math.Min(3600, _engine.Config.IntervalSeconds)),
                Location = new Point(180, y),
                Width = 90
            };
            Controls.Add(lblInterval);
            Controls.Add(_numInterval);
            y += 36;

            Label lblRetry = new Label
            {
                Text = "拉起重试冷却（秒）：",
                Location = new Point(24, y + 4),
                AutoSize = true,
                ForeColor = Color.FromArgb(51, 65, 85)
            };
            _numRetry = new NumericUpDown
            {
                Minimum = 5,
                Maximum = 3600,
                Value = Math.Max(5, Math.Min(3600, _engine.Config.RetrySeconds)),
                Location = new Point(180, y),
                Width = 90
            };
            Controls.Add(lblRetry);
            Controls.Add(_numRetry);
            y += 36;

            _chkMinToTray = new CheckBox
            {
                Text = "点击窗口关闭按钮时最小化到系统托盘",
                Checked = _engine.Config.MinimizeToTrayOnClose,
                Location = new Point(24, y),
                AutoSize = true,
                ForeColor = Color.FromArgb(51, 65, 85)
            };
            Controls.Add(_chkMinToTray);
            y += 40;

            Panel sep = new Panel
            {
                BackColor = Color.FromArgb(226, 232, 240),
                Location = new Point(20, y),
                Size = new Size(400, 1)
            };
            Controls.Add(sep);
            y += 16;

            Label lblTitle2 = new Label
            {
                Text = "开机自启管理",
                Font = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                Location = new Point(20, y),
                AutoSize = true
            };
            Controls.Add(lblTitle2);
            y += 28;

            _lblAutostartState = new Label
            {
                Location = new Point(24, y),
                Size = new Size(392, 24),
                ForeColor = Color.FromArgb(71, 85, 105)
            };
            Controls.Add(_lblAutostartState);
            y += 30;

            _btnTaskAutostart = CreateFlatButton("管理员计划任务 (推荐)", Color.FromArgb(37, 99, 235), Color.White);
            _btnTaskAutostart.Location = new Point(24, y);
            _btnTaskAutostart.Size = new Size(165, 32);
            _btnTaskAutostart.Click += OnEnableTaskAutostart;
            Controls.Add(_btnTaskAutostart);

            _btnRegAutostart = CreateFlatButton("普通开机自启", Color.FromArgb(226, 232, 240), Color.FromArgb(30, 41, 59));
            _btnRegAutostart.Location = new Point(198, y);
            _btnRegAutostart.Size = new Size(115, 32);
            _btnRegAutostart.Click += OnEnableRegAutostart;
            Controls.Add(_btnRegAutostart);

            _btnDisableAutostart = CreateFlatButton("关闭自启", Color.FromArgb(254, 226, 226), Color.FromArgb(185, 28, 28));
            _btnDisableAutostart.Location = new Point(322, y);
            _btnDisableAutostart.Size = new Size(92, 32);
            _btnDisableAutostart.Click += OnDisableAutostart;
            Controls.Add(_btnDisableAutostart);
            y += 50;

            Button btnSave = CreateFlatButton("保存设置", Color.FromArgb(15, 23, 42), Color.White);
            btnSave.Location = new Point(236, y);
            btnSave.Size = new Size(90, 34);
            btnSave.Click += OnSaveClick;
            Controls.Add(btnSave);

            Button btnCancel = CreateFlatButton("取消", Color.FromArgb(226, 232, 240), Color.FromArgb(30, 41, 59));
            btnCancel.Location = new Point(334, y);
            btnCancel.Size = new Size(80, 34);
            btnCancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(btnCancel);

            RefreshAutostartStatus();
        }

        private void RefreshAutostartStatus()
        {
            string taskTarget = AutostartHelper.GetScheduledTaskTarget();
            bool isTaskThis = !string.IsNullOrEmpty(taskTarget) &&
                String.Equals(Path.GetFullPath(taskTarget), Path.GetFullPath(_engine.SelfPath), StringComparison.OrdinalIgnoreCase);
            bool isReg = AutostartHelper.IsRegistryAutostartEnabled(_engine.SelfPath);

            if (isTaskThis)
                _lblAutostartState.Text = "当前状态：已开启（管理员计划任务，登录自动隐藏至托盘）";
            else if (isReg)
                _lblAutostartState.Text = "当前状态：已开启（注册表普通权限，登录自动隐藏至托盘）";
            else if (!string.IsNullOrEmpty(taskTarget))
                _lblAutostartState.Text = "当前状态：检测到旧版计划任务，建议点击“管理员计划任务”替换";
            else
                _lblAutostartState.Text = "当前状态：未开启开机自启";
        }

        private void OnEnableTaskAutostart(object sender, EventArgs e)
        {
            string err;
            if (AutostartHelper.RunElevatedAction(_engine.SelfPath, "--install-task", out err))
            {
                _engine.AddLog("INFO", "已配置管理员计划任务开机自启（并清理旧版守护）");
                RefreshAutostartStatus();
                MessageBox.Show(this, "已成功开启管理员计划任务开机自启！\n下次开机将自动在系统托盘静默运行。", "设置成功", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                MessageBox.Show(this, "设置计划任务失败：" + err, "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void OnEnableRegAutostart(object sender, EventArgs e)
        {
            try
            {
                AutostartHelper.SetRegistryAutostart(_engine.SelfPath, true);
                _engine.AddLog("INFO", "已开启普通权限开机自启（注册表）");
                RefreshAutostartStatus();
                MessageBox.Show(this, "已开启普通开机自启（无需管理员权限）。", "设置成功", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "写入注册表失败：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OnDisableAutostart(object sender, EventArgs e)
        {
            try
            {
                AutostartHelper.SetRegistryAutostart(_engine.SelfPath, false);
            }
            catch { }

            string taskTarget = AutostartHelper.GetScheduledTaskTarget();
            if (!string.IsNullOrEmpty(taskTarget))
            {
                string err;
                if (!AutostartHelper.RunElevatedAction(_engine.SelfPath, "--remove-task", out err))
                {
                    MessageBox.Show(this, "移除计划任务失败：" + err, "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }

            _engine.AddLog("INFO", "已关闭开机自启");
            RefreshAutostartStatus();
        }

        private void OnSaveClick(object sender, EventArgs e)
        {
            int interval = (int)_numInterval.Value;
            int retry = (int)_numRetry.Value;
            if (retry < interval) retry = interval;
            _engine.UpdateSettings(interval, retry, _chkMinToTray.Checked);
            DialogResult = DialogResult.OK;
            Close();
        }

        private static Button CreateFlatButton(string text, Color back, Color fore)
        {
            Button btn = new Button
            {
                Text = text,
                BackColor = back,
                ForeColor = fore,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderSize = 0;
            return btn;
        }
    }
}
