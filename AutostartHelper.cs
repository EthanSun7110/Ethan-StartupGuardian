using System;
using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using Microsoft.Win32;

namespace StartupGuardianUI
{
    public static class AutostartHelper
    {
        public const string LegacyTaskName = "EthanSun-StartupGuardian";
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string CompatLayersKeyPath = @"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers";

        public static bool IsElevated()
        {
            using (WindowsIdentity id = WindowsIdentity.GetCurrent())
            {
                WindowsPrincipal principal = new WindowsPrincipal(id);
                return principal.IsInRole(WindowsBuiltInRole.Administrator);
            }
        }

        public static bool IsRunAsAdminEnabled(string exePath)
        {
            try
            {
                string full = Path.GetFullPath(exePath);
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(CompatLayersKeyPath, false))
                {
                    if (key == null) return false;
                    object val = key.GetValue(full);
                    if (val == null) return false;
                    return val.ToString().IndexOf("RUNASADMIN", StringComparison.OrdinalIgnoreCase) >= 0;
                }
            }
            catch
            {
                return false;
            }
        }

        public static void SetRunAsAdmin(string exePath, bool enable)
        {
            string full = Path.GetFullPath(exePath);
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(CompatLayersKeyPath))
            {
                if (key == null) return;
                if (enable)
                {
                    object existing = key.GetValue(full);
                    string s = existing != null ? existing.ToString().Trim() : "";
                    if (s.IndexOf("RUNASADMIN", StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        if (string.IsNullOrEmpty(s)) s = "~ RUNASADMIN";
                        else s = s + " RUNASADMIN";
                        key.SetValue(full, s, RegistryValueKind.String);
                    }
                }
                else
                {
                    object existing = key.GetValue(full);
                    if (existing != null)
                    {
                        string s = existing.ToString();
                        string cleaned = s.Replace("RUNASADMIN", "").Replace("runasadmin", "").Trim();
                        if (string.IsNullOrEmpty(cleaned) || cleaned == "~")
                            key.DeleteValue(full, false);
                        else
                            key.SetValue(full, cleaned, RegistryValueKind.String);
                    }
                }
            }
        }

        public static bool RestartElevated(string exePath, out string error)
        {
            error = null;
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(exePath, "--wait-mutex");
                psi.UseShellExecute = true;
                psi.Verb = "runas";
                psi.WorkingDirectory = Path.GetDirectoryName(exePath);
                Process.Start(psi);
                return true;
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                if (ex.NativeErrorCode == 1223) error = "已取消管理员授权";
                else error = ex.Message;
                return false;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        public static string GetRegistryValueName()
        {
            return "StartupGuardian";
        }

        public static bool IsRegistryAutostartEnabled(string exePath)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                {
                    if (key == null) return false;
                    object val = key.GetValue(GetRegistryValueName());
                    if (val == null) return false;
                    string s = val.ToString();
                    return s.IndexOf(exePath, StringComparison.OrdinalIgnoreCase) >= 0;
                }
            }
            catch
            {
                return false;
            }
        }

        public static void SetRegistryAutostart(string exePath, bool enable)
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
            {
                if (key == null) return;
                string name = GetRegistryValueName();
                if (enable)
                {
                    key.SetValue(name, "\"" + exePath + "\" --tray");
                }
                else
                {
                    key.DeleteValue(name, false);
                }
            }
        }

        public static string GetScheduledTaskTarget()
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("schtasks.exe", "/Query /TN \"" + LegacyTaskName + "\" /XML");
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.CreateNoWindow = true;
                using (Process p = Process.Start(psi))
                {
                    string output = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(3000);
                    if (p.ExitCode != 0 || string.IsNullOrEmpty(output)) return null;
                    int start = output.IndexOf("<Command>", StringComparison.OrdinalIgnoreCase);
                    int end = output.IndexOf("</Command>", StringComparison.OrdinalIgnoreCase);
                    if (start >= 0 && end > start)
                    {
                        return output.Substring(start + 9, end - start - 9).Trim().Trim('"');
                    }
                }
            }
            catch { }
            return null;
        }

        public static bool IsLegacyGuardianRunning(string selfPath)
        {
            try
            {
                Process[] procs = Process.GetProcessesByName("StartupGuardian");
                bool found = false;
                foreach (Process p in procs)
                {
                    try
                    {
                        if (p.Id == Process.GetCurrentProcess().Id) continue;
                        found = true;
                    }
                    finally { p.Dispose(); }
                }
                if (found) return true;
            }
            catch { }

            string taskTarget = GetScheduledTaskTarget();
            if (!string.IsNullOrEmpty(taskTarget) &&
                !String.Equals(Path.GetFullPath(taskTarget), Path.GetFullPath(selfPath), StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            return false;
        }

        public static bool RunElevatedAction(string selfPath, string actionArg, out string error)
        {
            error = null;
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(selfPath, actionArg);
                psi.UseShellExecute = true;
                psi.Verb = "runas";
                using (Process p = Process.Start(psi))
                {
                    if (p == null)
                    {
                        error = "无法启动提权进程";
                        return false;
                    }
                    p.WaitForExit(15000);
                    if (p.ExitCode != 0)
                    {
                        error = "操作返回错误码: " + p.ExitCode;
                        return false;
                    }
                }
                return true;
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                if (ex.NativeErrorCode == 1223) error = "用户取消了管理员授权";
                else error = ex.Message;
                return false;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        /// <summary>
        /// Executed when running elevated with --install-task or --remove-task.
        /// Also stops any legacy StartupGuardian.exe processes.
        /// </summary>
        public static int ExecuteElevatedTaskAction(string selfPath, bool install)
        {
            try
            {
                // Stop legacy StartupGuardian.exe if running
                foreach (Process p in Process.GetProcessesByName("StartupGuardian"))
                {
                    try
                    {
                        if (p.Id != Process.GetCurrentProcess().Id)
                            p.Kill();
                    }
                    catch { }
                    finally { p.Dispose(); }
                }

                // Remove registry Run entry if installing scheduled task to avoid double-start
                if (install)
                {
                    try { SetRegistryAutostart(selfPath, false); } catch { }
                }

                string psScript;
                if (install)
                {
                    string escapedExe = selfPath.Replace("'", "''");
                    string escapedDir = Path.GetDirectoryName(selfPath).Replace("'", "''");
                    psScript =
                        "$ErrorActionPreference = 'Stop'; " +
                        "$id = [Security.Principal.WindowsIdentity]::GetCurrent().Name; " +
                        "$action = New-ScheduledTaskAction -Execute '" + escapedExe + "' -Argument '--tray' -WorkingDirectory '" + escapedDir + "'; " +
                        "$trigger = New-ScheduledTaskTrigger -AtLogOn -User $id; " +
                        "$principal = New-ScheduledTaskPrincipal -UserId $id -LogonType Interactive -RunLevel Highest; " +
                        "$settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -StartWhenAvailable -ExecutionTimeLimit ([TimeSpan]::Zero) -MultipleInstances IgnoreNew; " +
                        "Register-ScheduledTask -TaskName '" + LegacyTaskName + "' -Action $action -Trigger $trigger -Principal $principal -Settings $settings -Description '开机自启守护 (UI 版)' -Force | Out-Null;";
                }
                else
                {
                    psScript =
                        "$t = Get-ScheduledTask -TaskName '" + LegacyTaskName + "' -ErrorAction SilentlyContinue; " +
                        "if ($t) { Stop-ScheduledTask -TaskName '" + LegacyTaskName + "' -ErrorAction SilentlyContinue; Unregister-ScheduledTask -TaskName '" + LegacyTaskName + "' -Confirm:$false; }";
                }

                ProcessStartInfo psi = new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -Command \"" + psScript.Replace("\"", "\\\"") + "\"");
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                using (Process p = Process.Start(psi))
                {
                    p.WaitForExit(15000);
                    return p.ExitCode;
                }
            }
            catch
            {
                return 1;
            }
        }
    }
}
