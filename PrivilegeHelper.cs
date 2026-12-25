using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace StartupGuardianUI
{
    public enum LaunchPrivilegeMode
    {
        Auto = 0,
        Standard = 1,
        Admin = 2
    }

    public static class PrivilegeHelper
    {
        private const string CompatLayersKeyPath = @"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers";

        // --- PE Manifest inspection ---
        private const uint LOAD_LIBRARY_AS_DATAFILE = 0x00000002;
        private const uint LOAD_LIBRARY_AS_IMAGE_RESOURCE = 0x00000020;
        private static readonly IntPtr RT_MANIFEST = new IntPtr(24);

        private delegate bool EnumResNameProc(IntPtr hModule, IntPtr lpszType, IntPtr lpszName, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibraryEx(string lpFileName, IntPtr hFile, uint dwFlags);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool FreeLibrary(IntPtr hModule);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool EnumResourceNames(IntPtr hModule, IntPtr lpszType, EnumResNameProc lpEnumFunc, IntPtr lParam);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr FindResource(IntPtr hModule, IntPtr lpName, IntPtr lpType);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr LoadResource(IntPtr hModule, IntPtr hResInfo);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr LockResource(IntPtr hResData);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern uint SizeofResource(IntPtr hModule, IntPtr hResInfo);

        // --- De-elevated process launch via explorer.exe token ---
        private const uint PROCESS_QUERY_INFORMATION = 0x0400;
        private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        private const uint TOKEN_QUERY = 0x0008;
        private const uint TOKEN_DUPLICATE = 0x0002;
        private const uint TOKEN_ASSIGN_PRIMARY = 0x0001;
        private const uint TOKEN_ADJUST_DEFAULT = 0x0080;
        private const uint TOKEN_ADJUST_SESSIONID = 0x0100;
        private const uint MAXIMUM_ALLOWED = 0x02000000;
        private const int SecurityImpersonation = 2;
        private const int TokenPrimary = 1;
        private const uint LOGON_WITH_PROFILE = 0x00000001;
        private const int TokenElevationClass = 20;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct STARTUPINFO
        {
            public int cb;
            public string lpReserved;
            public string lpDesktop;
            public string lpTitle;
            public int dwX;
            public int dwY;
            public int dwXSize;
            public int dwYSize;
            public int dwXCountChars;
            public int dwYCountChars;
            public int dwFillAttribute;
            public int dwFlags;
            public short wShowWindow;
            public short cbReserved2;
            public IntPtr lpReserved2;
            public IntPtr hStdInput;
            public IntPtr hStdOutput;
            public IntPtr hStdError;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PROCESS_INFORMATION
        {
            public IntPtr hProcess;
            public IntPtr hThread;
            public int dwProcessId;
            public int dwThreadId;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetShellWindow();

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, uint dwProcessId);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool OpenProcessToken(IntPtr ProcessHandle, uint DesiredAccess, out IntPtr TokenHandle);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool DuplicateTokenEx(
            IntPtr hExistingToken,
            uint dwDesiredAccess,
            IntPtr lpTokenAttributes,
            int ImpersonationLevel,
            int TokenType,
            out IntPtr phNewToken);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CreateProcessWithTokenW(
            IntPtr hToken,
            uint dwLogonFlags,
            string lpApplicationName,
            string lpCommandLine,
            uint dwCreationFlags,
            IntPtr lpEnvironment,
            string lpCurrentDirectory,
            ref STARTUPINFO lpStartupInfo,
            out PROCESS_INFORMATION lpProcessInformation);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool GetTokenInformation(
            IntPtr TokenHandle,
            int TokenInformationClass,
            out int TokenInformation,
            int TokenInformationLength,
            out int ReturnLength);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        /// <summary>
        /// Automatically detects whether an executable requires Administrator privileges
        /// by inspecting its AppCompatFlags (RUNASADMIN) and its embedded/external Win32 manifest.
        /// </summary>
        public static bool RequiresAdminPrivilege(string exePath, out string reason)
        {
            reason = "普通权限";
            if (string.IsNullOrEmpty(exePath) || !File.Exists(exePath))
                return false;

            string fullPath;
            try { fullPath = Path.GetFullPath(exePath); }
            catch { fullPath = exePath; }

            // 1. Check Windows AppCompatFlags\Layers (HKCU and HKLM)
            if (HasRunAsAdminCompatFlag(Registry.CurrentUser, fullPath) ||
                HasRunAsAdminCompatFlag(Registry.LocalMachine, fullPath))
            {
                reason = "兼容性设置(RUNASADMIN)";
                return true;
            }

            // 2. Check external .manifest file if present
            string externalManifest = fullPath + ".manifest";
            if (File.Exists(externalManifest))
            {
                try
                {
                    string text = File.ReadAllText(externalManifest, Encoding.UTF8);
                    if (ManifestRequestsElevation(text))
                    {
                        reason = "外部清单要求管理员";
                        return true;
                    }
                }
                catch { }
            }

            // 3. Check embedded RT_MANIFEST resource in the PE file
            string embeddedManifest = ReadEmbeddedManifest(fullPath);
            if (!string.IsNullOrEmpty(embeddedManifest) && ManifestRequestsElevation(embeddedManifest))
            {
                reason = "程序清单要求管理员";
                return true;
            }

            return false;
        }

        private static bool HasRunAsAdminCompatFlag(RegistryKey root, string fullPath)
        {
            try
            {
                using (RegistryKey key = root.OpenSubKey(CompatLayersKeyPath, false))
                {
                    if (key == null) return false;
                    object val = key.GetValue(fullPath);
                    if (val == null) return false;
                    return val.ToString().IndexOf("RUNASADMIN", StringComparison.OrdinalIgnoreCase) >= 0;
                }
            }
            catch
            {
                return false;
            }
        }

        private static bool ManifestRequestsElevation(string manifestXml)
        {
            if (string.IsNullOrEmpty(manifestXml)) return false;
            return manifestXml.IndexOf("requireAdministrator", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   manifestXml.IndexOf("highestAvailable", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string ReadEmbeddedManifest(string exePath)
        {
            IntPtr hModule = IntPtr.Zero;
            try
            {
                hModule = LoadLibraryEx(exePath, IntPtr.Zero, LOAD_LIBRARY_AS_DATAFILE | LOAD_LIBRARY_AS_IMAGE_RESOURCE);
                if (hModule == IntPtr.Zero) return null;

                string result = null;
                EnumResNameProc callback = delegate(IntPtr mod, IntPtr type, IntPtr name, IntPtr lParam)
                {
                    IntPtr hRes = FindResource(mod, name, type);
                    if (hRes == IntPtr.Zero) return true;
                    uint size = SizeofResource(mod, hRes);
                    if (size == 0 || size > 256 * 1024) return true;
                    IntPtr hData = LoadResource(mod, hRes);
                    if (hData == IntPtr.Zero) return true;
                    IntPtr ptr = LockResource(hData);
                    if (ptr == IntPtr.Zero) return true;

                    byte[] bytes = new byte[size];
                    Marshal.Copy(ptr, bytes, 0, (int)size);
                    result = Encoding.UTF8.GetString(bytes);
                    return false; // stop after first manifest
                };

                EnumResourceNames(hModule, RT_MANIFEST, callback, IntPtr.Zero);
                return result;
            }
            catch
            {
                return null;
            }
            finally
            {
                if (hModule != IntPtr.Zero)
                    FreeLibrary(hModule);
            }
        }

        /// <summary>
        /// Checks whether a running process is elevated (running with Administrator token).
        /// Returns null if access is denied.
        /// </summary>
        public static bool? IsProcessElevated(int pid)
        {
            IntPtr hProc = IntPtr.Zero;
            IntPtr hToken = IntPtr.Zero;
            try
            {
                hProc = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)pid);
                if (hProc == IntPtr.Zero) return null;
                if (!OpenProcessToken(hProc, TOKEN_QUERY, out hToken)) return null;

                int elevation = 0;
                int retLen = 0;
                if (GetTokenInformation(hToken, TokenElevationClass, out elevation, sizeof(int), out retLen))
                {
                    return elevation != 0;
                }
                return null;
            }
            catch
            {
                return null;
            }
            finally
            {
                if (hToken != IntPtr.Zero) CloseHandle(hToken);
                if (hProc != IntPtr.Zero) CloseHandle(hProc);
            }
        }

        /// <summary>
        /// Launches a process with standard user (Medium Integrity) privileges even when the
        /// current process is elevated, by duplicating explorer.exe's primary token.
        /// </summary>
        public static bool LaunchDeElevated(string exePath, string arguments, string workingDir, out int win32Error)
        {
            win32Error = 0;
            uint shellPid = FindExplorerPid();
            if (shellPid == 0)
            {
                win32Error = 2; // ERROR_FILE_NOT_FOUND
                return false;
            }

            IntPtr hShellProc = IntPtr.Zero;
            IntPtr hShellToken = IntPtr.Zero;
            IntPtr hPrimaryToken = IntPtr.Zero;
            PROCESS_INFORMATION pi = new PROCESS_INFORMATION();

            try
            {
                hShellProc = OpenProcess(PROCESS_QUERY_INFORMATION, false, shellPid);
                if (hShellProc == IntPtr.Zero)
                    hShellProc = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, shellPid);
                if (hShellProc == IntPtr.Zero)
                {
                    win32Error = Marshal.GetLastWin32Error();
                    return false;
                }

                if (!OpenProcessToken(hShellProc, TOKEN_DUPLICATE, out hShellToken))
                {
                    win32Error = Marshal.GetLastWin32Error();
                    return false;
                }

                uint desiredAccess = TOKEN_ASSIGN_PRIMARY | TOKEN_DUPLICATE | TOKEN_QUERY | TOKEN_ADJUST_DEFAULT | TOKEN_ADJUST_SESSIONID;
                if (!DuplicateTokenEx(hShellToken, desiredAccess, IntPtr.Zero, SecurityImpersonation, TokenPrimary, out hPrimaryToken))
                {
                    // Fallback to MAXIMUM_ALLOWED
                    if (!DuplicateTokenEx(hShellToken, MAXIMUM_ALLOWED, IntPtr.Zero, SecurityImpersonation, TokenPrimary, out hPrimaryToken))
                    {
                        win32Error = Marshal.GetLastWin32Error();
                        return false;
                    }
                }

                string cmdLine = "\"" + exePath + "\"";
                if (!string.IsNullOrEmpty(arguments))
                    cmdLine += " " + arguments;

                STARTUPINFO si = new STARTUPINFO();
                si.cb = Marshal.SizeOf(typeof(STARTUPINFO));
                si.lpDesktop = @"winsta0\default";

                string workDir = !string.IsNullOrEmpty(workingDir) && Directory.Exists(workingDir)
                    ? workingDir
                    : Path.GetDirectoryName(exePath);

                if (!CreateProcessWithTokenW(
                    hPrimaryToken,
                    LOGON_WITH_PROFILE,
                    null,
                    cmdLine,
                    0,
                    IntPtr.Zero,
                    workDir,
                    ref si,
                    out pi))
                {
                    win32Error = Marshal.GetLastWin32Error();
                    return false;
                }

                return true;
            }
            finally
            {
                if (pi.hThread != IntPtr.Zero) CloseHandle(pi.hThread);
                if (pi.hProcess != IntPtr.Zero) CloseHandle(pi.hProcess);
                if (hPrimaryToken != IntPtr.Zero) CloseHandle(hPrimaryToken);
                if (hShellToken != IntPtr.Zero) CloseHandle(hShellToken);
                if (hShellProc != IntPtr.Zero) CloseHandle(hShellProc);
            }
        }

        private static uint FindExplorerPid()
        {
            IntPtr hShell = GetShellWindow();
            if (hShell != IntPtr.Zero)
            {
                uint pid;
                GetWindowThreadProcessId(hShell, out pid);
                if (pid != 0) return pid;
            }

            try
            {
                int mySession;
                using (Process cur = Process.GetCurrentProcess()) mySession = cur.SessionId;

                Process[] procs = Process.GetProcessesByName("explorer");
                uint found = 0;
                foreach (Process p in procs)
                {
                    try
                    {
                        if (found == 0 && p.SessionId == mySession)
                            found = (uint)p.Id;
                    }
                    finally { p.Dispose(); }
                }
                return found;
            }
            catch
            {
                return 0;
            }
        }
    }
}
