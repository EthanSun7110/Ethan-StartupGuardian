using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Xml;

namespace StartupGuardianUI
{
    public enum EntryStatus
    {
        Running,
        RunningElevated,
        Missing,
        Paused,
        LauncherWarning,
        Unsupported
    }

    public sealed class GuardedEntry
    {
        public string DisplayName;
        public string TargetPath;
        public string ProcessName;
        public string Arguments;
        public string WorkingDirectory;
        public DateTime NextAttemptUtc;
        public DateTime? LastLaunchUtc;
        public int ConsecutiveLaunchMisses;
        public bool IsPaused;
        public LaunchPrivilegeMode PrivilegeMode = LaunchPrivilegeMode.Auto;
        public bool AutoRequiresAdmin;
        public string AutoPrivilegeReason;
        public EntryStatus Status;
        public string StatusDetail;

        public bool EffectiveRequiresAdmin
        {
            get
            {
                if (PrivilegeMode == LaunchPrivilegeMode.Admin) return true;
                if (PrivilegeMode == LaunchPrivilegeMode.Standard) return false;
                return AutoRequiresAdmin;
            }
        }
    }

    public sealed class GuardianConfig
    {
        public int IntervalSeconds = 15;
        public int RetrySeconds = 60;
        public bool MinimizeToTrayOnClose = true;
        public bool GlobalPaused = false;
        public bool InitialFolderImported = false;
        public bool DarkMode = false;
    }

    public sealed class LogItem
    {
        public DateTime Time;
        public string Level; // INFO, WARN, ERROR
        public string Message;
    }

    public sealed class GuardianEngine
    {
        public string SelfPath { get; private set; }
        public string DataDir { get; private set; }
        public string ConfigPath { get; private set; }
        public string LogPath { get; private set; }
        public GuardianConfig Config { get; private set; }

        private readonly object _sync = new object();
        private readonly Dictionary<string, GuardedEntry> _entries = new Dictionary<string, GuardedEntry>(StringComparer.OrdinalIgnoreCase);
        private readonly List<LogItem> _recentLogs = new List<LogItem>();
        private readonly int _sessionId;
        private const int MaxMemoryLogs = 300;

        public event Action StateChanged;
        public event Action<LogItem> LogAdded;

        public GuardianEngine()
        {
            SelfPath = Path.GetFullPath(Assembly.GetExecutingAssembly().Location);
            _sessionId = GetCurrentSessionId();

            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            DataDir = Path.Combine(localAppData, "StartupGuardian");
            Directory.CreateDirectory(DataDir);
            ConfigPath = Path.Combine(DataDir, "standalone_config.xml");
            LogPath = Path.Combine(DataDir, "guardian.log");

            Config = LoadConfigAndEntries();

            // One-time convenience: on first run, import any .lnk/.exe sitting next to the exe
            if (!Config.InitialFolderImported)
            {
                ImportInitialSiblingFolder();
                lock (_sync)
                {
                    Config.InitialFolderImported = true;
                    SaveConfigInternal();
                }
            }
        }

        private void ImportInitialSiblingFolder()
        {
            try
            {
                string dir = Path.GetDirectoryName(SelfPath);
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;
                string[] files = Directory.GetFiles(dir, "*", SearchOption.TopDirectoryOnly);
                foreach (string path in files)
                {
                    if (String.Equals(path, SelfPath, StringComparison.OrdinalIgnoreCase)) continue;
                    string ext = Path.GetExtension(path);
                    if (!ext.Equals(".exe", StringComparison.OrdinalIgnoreCase) &&
                        !ext.Equals(".lnk", StringComparison.OrdinalIgnoreCase))
                        continue;
                    string msg;
                    ImportFile(path, out msg);
                }
            }
            catch { }
        }

        public List<GuardedEntry> GetEntriesSnapshot()
        {
            lock (_sync)
            {
                List<GuardedEntry> list = new List<GuardedEntry>(_entries.Count);
                foreach (GuardedEntry e in _entries.Values)
                {
                    list.Add(new GuardedEntry
                    {
                        DisplayName = e.DisplayName,
                        TargetPath = e.TargetPath,
                        ProcessName = e.ProcessName,
                        Arguments = e.Arguments,
                        WorkingDirectory = e.WorkingDirectory,
                        NextAttemptUtc = e.NextAttemptUtc,
                        LastLaunchUtc = e.LastLaunchUtc,
                        ConsecutiveLaunchMisses = e.ConsecutiveLaunchMisses,
                        IsPaused = e.IsPaused,
                        PrivilegeMode = e.PrivilegeMode,
                        AutoRequiresAdmin = e.AutoRequiresAdmin,
                        AutoPrivilegeReason = e.AutoPrivilegeReason,
                        Status = e.Status,
                        StatusDetail = e.StatusDetail
                    });
                }
                list.Sort(delegate(GuardedEntry a, GuardedEntry b)
                {
                    return StringComparer.OrdinalIgnoreCase.Compare(a.DisplayName, b.DisplayName);
                });
                return list;
            }
        }

        public List<LogItem> GetRecentLogs()
        {
            lock (_sync)
            {
                return new List<LogItem>(_recentLogs);
            }
        }

        public void ClearMemoryLogs()
        {
            lock (_sync)
            {
                _recentLogs.Clear();
            }
        }

        public void SetGlobalPaused(bool paused)
        {
            lock (_sync)
            {
                if (Config.GlobalPaused == paused) return;
                Config.GlobalPaused = paused;
                SaveConfigInternal();
            }
            AddLog("INFO", paused ? "已暂停全局守护" : "已恢复全局守护");
            Tick(false, true);
        }

        public void SetDarkMode(bool darkMode)
        {
            lock (_sync)
            {
                if (Config.DarkMode == darkMode) return;
                Config.DarkMode = darkMode;
                SaveConfigInternal();
            }
            RaiseStateChanged();
        }

        public void SetEntryPrivilegeMode(string targetPath, LaunchPrivilegeMode mode)
        {
            string name = targetPath;
            lock (_sync)
            {
                GuardedEntry e;
                if (_entries.TryGetValue(targetPath, out e))
                {
                    name = e.DisplayName;
                    e.PrivilegeMode = mode;
                    string reason;
                    e.AutoRequiresAdmin = PrivilegeHelper.RequiresAdminPrivilege(e.TargetPath, out reason);
                    e.AutoPrivilegeReason = reason;
                    SaveConfigInternal();
                }
            }
            string label = mode == LaunchPrivilegeMode.Auto ? "自动识别" : (mode == LaunchPrivilegeMode.Admin ? "管理员权限" : "普通权限");
            AddLog("INFO", string.Format("已切换启动权限 [{0}]: {1}", label, name));
            RaiseStateChanged();
        }

        public void SetEntryPaused(string targetPath, bool paused)
        {
            string name = targetPath;
            lock (_sync)
            {
                GuardedEntry e;
                if (_entries.TryGetValue(targetPath, out e))
                {
                    name = e.DisplayName;
                    e.IsPaused = paused;
                    if (!paused)
                    {
                        e.ConsecutiveLaunchMisses = 0;
                        e.NextAttemptUtc = DateTime.MinValue;
                    }
                    SaveConfigInternal();
                }
            }
            AddLog("INFO", (paused ? "已暂停守护: " : "已恢复守护: ") + name);
            Tick(false, true);
        }

        public void RemoveEntry(string targetPath)
        {
            string name = null;
            lock (_sync)
            {
                GuardedEntry e;
                if (_entries.TryGetValue(targetPath, out e))
                {
                    name = e.DisplayName;
                    _entries.Remove(targetPath);
                    SaveConfigInternal();
                }
            }
            if (name != null)
            {
                AddLog("INFO", "已移除守护项: " + name);
                RaiseStateChanged();
            }
        }

        public void UpdateSettings(int intervalSeconds, int retrySeconds, bool minimizeToTrayOnClose)
        {
            lock (_sync)
            {
                Config.IntervalSeconds = Math.Max(3, Math.Min(3600, intervalSeconds));
                Config.RetrySeconds = Math.Max(Config.IntervalSeconds, Math.Min(3600, retrySeconds));
                Config.MinimizeToTrayOnClose = minimizeToTrayOnClose;
                SaveConfigInternal();
            }
            AddLog("INFO", string.Format("配置已更新：检查间隔 {0}s，重试冷却 {1}s", Config.IntervalSeconds, Config.RetrySeconds));
            RaiseStateChanged();
        }

        public void LaunchEntryNow(string targetPath)
        {
            GuardedEntry targetEntry = null;
            lock (_sync)
            {
                _entries.TryGetValue(targetPath, out targetEntry);
                if (targetEntry != null)
                {
                    targetEntry.ConsecutiveLaunchMisses = 0;
                }
            }
            if (targetEntry == null || targetEntry.TargetPath == null) return;
            TryLaunch(targetEntry, true);
            Tick(false, true);
        }

        public bool ImportFile(string filePath, out string message)
        {
            message = "";
            try
            {
                if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
                {
                    message = "文件不存在";
                    return false;
                }

                string fullPath = Path.GetFullPath(filePath);
                if (String.Equals(fullPath, SelfPath, StringComparison.OrdinalIgnoreCase))
                {
                    message = "不能添加守护程序自身";
                    return false;
                }

                string ext = Path.GetExtension(fullPath);
                string displayName = Path.GetFileNameWithoutExtension(fullPath);
                string targetExe;
                string args = "";
                string workDir = "";

                if (ext.Equals(".lnk", StringComparison.OrdinalIgnoreCase))
                {
                    targetExe = ResolveShortcut(fullPath, out args, out workDir);
                    if (string.IsNullOrEmpty(targetExe) || !Path.GetExtension(targetExe).Equals(".exe", StringComparison.OrdinalIgnoreCase))
                    {
                        message = "该快捷方式未指向 .exe 程序";
                        return false;
                    }
                    targetExe = Path.GetFullPath(Environment.ExpandEnvironmentVariables(targetExe));
                    if (String.Equals(targetExe, SelfPath, StringComparison.OrdinalIgnoreCase))
                    {
                        message = "不能添加指向守护程序自身的快捷方式";
                        return false;
                    }
                    if (string.IsNullOrEmpty(workDir))
                        workDir = Path.GetDirectoryName(targetExe);
                }
                else if (ext.Equals(".exe", StringComparison.OrdinalIgnoreCase))
                {
                    targetExe = fullPath;
                    workDir = Path.GetDirectoryName(targetExe);
                }
                else
                {
                    message = "仅支持拖入 .exe 程序或 .lnk 快捷方式";
                    return false;
                }

                lock (_sync)
                {
                    if (_entries.ContainsKey(targetExe))
                    {
                        message = displayName + " 已在守护列表中";
                        return true;
                    }

                    string reason;
                    bool autoAdmin = PrivilegeHelper.RequiresAdminPrivilege(targetExe, out reason);

                    GuardedEntry entry = new GuardedEntry
                    {
                        DisplayName = displayName,
                        TargetPath = targetExe,
                        ProcessName = Path.GetFileNameWithoutExtension(targetExe),
                        Arguments = args ?? "",
                        WorkingDirectory = workDir ?? Path.GetDirectoryName(targetExe),
                        IsPaused = false,
                        PrivilegeMode = LaunchPrivilegeMode.Auto,
                        AutoRequiresAdmin = autoAdmin,
                        AutoPrivilegeReason = reason,
                        Status = EntryStatus.Missing,
                        StatusDetail = "等待检查"
                    };

                    _entries[targetExe] = entry;
                    SaveConfigInternal();
                }

                AddLog("INFO", "已添加守护项: " + displayName + " (" + targetExe + ")");
                message = "已添加 " + displayName;
                return true;
            }
            catch (Exception ex)
            {
                message = "添加失败：" + ex.Message;
                AddLog("ERROR", "添加失败 [" + filePath + "]: " + ex.Message);
                return false;
            }
        }

        public void ReloadEntriesFromDisk()
        {
            lock (_sync)
            {
                _entries.Clear();
                LoadConfigAndEntries();
            }
        }

        public void Tick(bool allowLaunch, bool notifyUi)
        {
            List<GuardedEntry> toLaunch = new List<GuardedEntry>();
            bool globalPaused;
            int retrySec;
            lock (_sync)
            {
                globalPaused = Config.GlobalPaused;
                retrySec = Config.RetrySeconds;

                foreach (GuardedEntry e in _entries.Values)
                {
                    if (string.IsNullOrEmpty(e.TargetPath) || !File.Exists(e.TargetPath))
                    {
                        e.Status = EntryStatus.Unsupported;
                        e.StatusDetail = "目标文件不存在";
                        continue;
                    }

                    string detail;
                    EntryStatus rawStatus = CheckProcessState(e, out detail);

                    if (rawStatus == EntryStatus.Running || rawStatus == EntryStatus.RunningElevated)
                    {
                        e.ConsecutiveLaunchMisses = 0;
                        e.Status = rawStatus;
                        e.StatusDetail = detail;
                    }
                    else
                    {
                        if (e.IsPaused)
                        {
                            e.Status = EntryStatus.Paused;
                            e.StatusDetail = "未运行（已暂停）";
                        }
                        else if (globalPaused)
                        {
                            e.Status = EntryStatus.Paused;
                            e.StatusDetail = "未运行（全局已暂停）";
                        }
                        else if (e.ConsecutiveLaunchMisses >= 3)
                        {
                            e.Status = EntryStatus.LauncherWarning;
                            e.StatusDetail = "连续拉起后进程仍消失，疑似启动器（已停止自动拉起）";
                        }
                        else
                        {
                            e.Status = EntryStatus.Missing;
                            if (allowLaunch && DateTime.UtcNow >= e.NextAttemptUtc)
                            {
                                e.NextAttemptUtc = DateTime.UtcNow.AddSeconds(retrySec);
                                toLaunch.Add(e);
                            }
                            else if (DateTime.UtcNow < e.NextAttemptUtc)
                            {
                                int wait = Math.Max(1, (int)Math.Ceiling((e.NextAttemptUtc - DateTime.UtcNow).TotalSeconds));
                                e.StatusDetail = string.Format("未运行，{0} 秒后重试", wait);
                            }
                            else
                            {
                                e.StatusDetail = "未运行";
                            }
                        }
                    }
                }
            }

            foreach (GuardedEntry e in toLaunch)
            {
                TryLaunch(e, false);
            }

            if (notifyUi)
            {
                RaiseStateChanged();
            }
        }

        private void TryLaunch(GuardedEntry e, bool manual)
        {
            try
            {
                if (!File.Exists(e.TargetPath))
                    throw new FileNotFoundException("目标程序不存在");

                string autoReason;
                bool autoAdmin = PrivilegeHelper.RequiresAdminPrivilege(e.TargetPath, out autoReason);
                lock (_sync)
                {
                    e.AutoRequiresAdmin = autoAdmin;
                    e.AutoPrivilegeReason = autoReason;
                }

                bool needAdmin = e.PrivilegeMode == LaunchPrivilegeMode.Admin ||
                                 (e.PrivilegeMode == LaunchPrivilegeMode.Auto && autoAdmin);
                bool selfElevated = AutostartHelper.IsElevated();
                string workDir = !string.IsNullOrEmpty(e.WorkingDirectory) && Directory.Exists(e.WorkingDirectory)
                    ? e.WorkingDirectory
                    : Path.GetDirectoryName(e.TargetPath);

                string launchModeTag;

                if (selfElevated && !needAdmin)
                {
                    int win32Err;
                    if (PrivilegeHelper.LaunchDeElevated(e.TargetPath, e.Arguments, workDir, out win32Err))
                    {
                        launchModeTag = "普通权限";
                    }
                    else if (win32Err == 740) // ERROR_ELEVATION_REQUIRED
                    {
                        AddLog("WARN", e.DisplayName + " 系统要求管理员权限，已自动改用管理员权限启动");
                        StartWithProcessStart(e, workDir, false);
                        launchModeTag = "管理员";
                    }
                    else
                    {
                        throw new System.ComponentModel.Win32Exception(win32Err, "降权启动失败 (Win32=" + win32Err + ")");
                    }
                }
                else
                {
                    bool requestRunAs = (!selfElevated && e.PrivilegeMode == LaunchPrivilegeMode.Admin);
                    StartWithProcessStart(e, workDir, requestRunAs);
                    launchModeTag = (selfElevated || needAdmin) ? "管理员" : "普通权限";
                }

                lock (_sync)
                {
                    e.LastLaunchUtc = DateTime.Now;
                    if (!manual)
                    {
                        e.ConsecutiveLaunchMisses++;
                        if (e.ConsecutiveLaunchMisses >= 3)
                        {
                            AddLog("WARN", e.DisplayName + " 连续 3 次拉起后仍未检测到进程，疑似启动器，已停止自动拉起");
                            return;
                        }
                    }
                }
                AddLog("INFO", string.Format("{0} [{1}]: {2}", manual ? "手动启动" : "自动拉起", launchModeTag, e.DisplayName));
            }
            catch (Exception ex)
            {
                AddLog("ERROR", "启动失败 [" + e.DisplayName + "]: " + ex.Message);
            }
        }

        private static void StartWithProcessStart(GuardedEntry e, string workDir, bool requestRunAs)
        {
            ProcessStartInfo psi = new ProcessStartInfo(e.TargetPath);
            if (!string.IsNullOrEmpty(e.Arguments))
                psi.Arguments = e.Arguments;
            psi.UseShellExecute = true;
            psi.WorkingDirectory = workDir;
            if (requestRunAs)
                psi.Verb = "runas";
            using (Process p = Process.Start(psi)) { }
        }

        private EntryStatus CheckProcessState(GuardedEntry entry, out string detail)
        {
            bool running = false;
            bool runningElevated = false;
            bool inaccessible = false;
            int matchedPid = 0;

            Process[] procs = Process.GetProcessesByName(entry.ProcessName);
            foreach (Process p in procs)
            {
                try
                {
                    if (p.SessionId != _sessionId) continue;
                    string modulePath = Path.GetFullPath(p.MainModule.FileName);
                    if (String.Equals(modulePath, entry.TargetPath, StringComparison.OrdinalIgnoreCase))
                    {
                        running = true;
                        matchedPid = p.Id;
                        bool? elev = PrivilegeHelper.IsProcessElevated(p.Id);
                        if (elev.HasValue && elev.Value)
                            runningElevated = true;
                    }
                }
                catch
                {
                    inaccessible = true;
                    if (matchedPid == 0)
                    {
                        try { matchedPid = p.Id; } catch { }
                    }
                }
                finally
                {
                    p.Dispose();
                }
            }

            if (running)
            {
                if (runningElevated)
                {
                    detail = "管理员 · PID " + matchedPid;
                    return EntryStatus.RunningElevated;
                }
                detail = "普通权限 · PID " + matchedPid;
                return EntryStatus.Running;
            }
            if (inaccessible)
            {
                detail = "高权限 · PID " + matchedPid;
                return EntryStatus.RunningElevated;
            }

            detail = "未运行";
            return EntryStatus.Missing;
        }

        private string ResolveShortcut(string lnkPath, out string arguments, out string workingDir)
        {
            arguments = "";
            workingDir = "";
            object shell = null;
            object link = null;
            try
            {
                Type type = Type.GetTypeFromProgID("WScript.Shell");
                shell = Activator.CreateInstance(type);
                link = type.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
                Type lt = link.GetType();
                string target = (string)lt.InvokeMember("TargetPath", BindingFlags.GetProperty, null, link, null);
                arguments = (string)lt.InvokeMember("Arguments", BindingFlags.GetProperty, null, link, null);
                workingDir = (string)lt.InvokeMember("WorkingDirectory", BindingFlags.GetProperty, null, link, null);
                return target;
            }
            catch (Exception ex)
            {
                AddLog("WARN", "读取快捷方式失败 [" + Path.GetFileName(lnkPath) + "]: " + ex.Message);
                return null;
            }
            finally
            {
                if (link != null && Marshal.IsComObject(link)) Marshal.FinalReleaseComObject(link);
                if (shell != null && Marshal.IsComObject(shell)) Marshal.FinalReleaseComObject(shell);
            }
        }

        public void AddLog(string level, string message)
        {
            LogItem item = new LogItem { Time = DateTime.Now, Level = level, Message = message };
            lock (_sync)
            {
                _recentLogs.Add(item);
                if (_recentLogs.Count > MaxMemoryLogs)
                    _recentLogs.RemoveRange(0, _recentLogs.Count - MaxMemoryLogs);
            }

            try
            {
                if (File.Exists(LogPath) && new FileInfo(LogPath).Length > 512 * 1024)
                {
                    string backup = LogPath + ".1";
                    if (File.Exists(backup)) File.Delete(backup);
                    File.Move(LogPath, backup);
                }
                string line = string.Format("{0:yyyy-MM-dd HH:mm:ss} [{1}] {2}{3}", item.Time, level, message, Environment.NewLine);
                File.AppendAllText(LogPath, line, Encoding.UTF8);
            }
            catch { }

            Action<LogItem> handler = LogAdded;
            if (handler != null) handler(item);
        }

        private GuardianConfig LoadConfigAndEntries()
        {
            GuardianConfig cfg = new GuardianConfig();
            try
            {
                if (!File.Exists(ConfigPath)) return cfg;
                XmlDocument doc = new XmlDocument();
                doc.XmlResolver = null;
                doc.Load(ConfigPath);

                XmlNode nInt = doc.SelectSingleNode("/guardian/intervalSeconds");
                if (nInt != null) int.TryParse(nInt.InnerText, out cfg.IntervalSeconds);
                XmlNode nRetry = doc.SelectSingleNode("/guardian/retrySeconds");
                if (nRetry != null) int.TryParse(nRetry.InnerText, out cfg.RetrySeconds);
                XmlNode nMin = doc.SelectSingleNode("/guardian/minimizeToTrayOnClose");
                if (nMin != null) bool.TryParse(nMin.InnerText, out cfg.MinimizeToTrayOnClose);
                XmlNode nPaused = doc.SelectSingleNode("/guardian/globalPaused");
                if (nPaused != null) bool.TryParse(nPaused.InnerText, out cfg.GlobalPaused);
                XmlNode nImported = doc.SelectSingleNode("/guardian/initialFolderImported");
                if (nImported != null) bool.TryParse(nImported.InnerText, out cfg.InitialFolderImported);
                XmlNode nDark = doc.SelectSingleNode("/guardian/darkMode");
                if (nDark != null) bool.TryParse(nDark.InnerText, out cfg.DarkMode);

                XmlNodeList itemNodes = doc.SelectNodes("/guardian/items/item");
                if (itemNodes != null)
                {
                    foreach (XmlNode node in itemNodes)
                    {
                        string target = GetChildText(node, "targetPath");
                        if (string.IsNullOrEmpty(target)) continue;
                        string name = GetChildText(node, "displayName");
                        if (string.IsNullOrEmpty(name)) name = Path.GetFileNameWithoutExtension(target);
                        string args = GetChildText(node, "arguments");
                        string workDir = GetChildText(node, "workingDirectory");
                        bool paused = false;
                        bool.TryParse(GetChildText(node, "isPaused"), out paused);

                        LaunchPrivilegeMode privMode = LaunchPrivilegeMode.Auto;
                        string privStr = GetChildText(node, "privilegeMode");
                        if (!string.IsNullOrEmpty(privStr))
                        {
                            try { privMode = (LaunchPrivilegeMode)Enum.Parse(typeof(LaunchPrivilegeMode), privStr, true); }
                            catch { privMode = LaunchPrivilegeMode.Auto; }
                        }

                        string autoReason;
                        bool autoAdmin = PrivilegeHelper.RequiresAdminPrivilege(target, out autoReason);

                        _entries[target] = new GuardedEntry
                        {
                            DisplayName = name,
                            TargetPath = target,
                            ProcessName = Path.GetFileNameWithoutExtension(target),
                            Arguments = args ?? "",
                            WorkingDirectory = workDir ?? Path.GetDirectoryName(target),
                            IsPaused = paused,
                            PrivilegeMode = privMode,
                            AutoRequiresAdmin = autoAdmin,
                            AutoPrivilegeReason = autoReason,
                            Status = EntryStatus.Missing,
                            StatusDetail = "等待检查"
                        };
                    }
                }

                cfg.IntervalSeconds = Math.Max(3, cfg.IntervalSeconds);
                cfg.RetrySeconds = Math.Max(cfg.IntervalSeconds, cfg.RetrySeconds);
            }
            catch { }
            return cfg;
        }

        private static string GetChildText(XmlNode parent, string childName)
        {
            XmlNode n = parent.SelectSingleNode(childName);
            return n != null ? n.InnerText : "";
        }

        private void SaveConfigInternal()
        {
            try
            {
                XmlDocument doc = new XmlDocument();
                XmlElement root = doc.CreateElement("guardian");
                doc.AppendChild(root);

                AppendNode(doc, root, "intervalSeconds", Config.IntervalSeconds.ToString());
                AppendNode(doc, root, "retrySeconds", Config.RetrySeconds.ToString());
                AppendNode(doc, root, "minimizeToTrayOnClose", Config.MinimizeToTrayOnClose.ToString());
                AppendNode(doc, root, "globalPaused", Config.GlobalPaused.ToString());
                AppendNode(doc, root, "initialFolderImported", Config.InitialFolderImported.ToString());
                AppendNode(doc, root, "darkMode", Config.DarkMode.ToString());

                XmlElement itemsEl = doc.CreateElement("items");
                foreach (GuardedEntry e in _entries.Values)
                {
                    XmlElement itemEl = doc.CreateElement("item");
                    AppendNode(doc, itemEl, "displayName", e.DisplayName);
                    AppendNode(doc, itemEl, "targetPath", e.TargetPath);
                    AppendNode(doc, itemEl, "arguments", e.Arguments);
                    AppendNode(doc, itemEl, "workingDirectory", e.WorkingDirectory);
                    AppendNode(doc, itemEl, "isPaused", e.IsPaused.ToString());
                    AppendNode(doc, itemEl, "privilegeMode", e.PrivilegeMode.ToString());
                    itemsEl.AppendChild(itemEl);
                }
                root.AppendChild(itemsEl);

                doc.Save(ConfigPath);
            }
            catch { }
        }

        private static void AppendNode(XmlDocument doc, XmlElement parent, string name, string value)
        {
            XmlElement el = doc.CreateElement(name);
            el.InnerText = value ?? "";
            parent.AppendChild(el);
        }

        private void RaiseStateChanged()
        {
            Action handler = StateChanged;
            if (handler != null) handler();
        }

        private static int GetCurrentSessionId()
        {
            using (Process p = Process.GetCurrentProcess()) return p.SessionId;
        }
    }
}
