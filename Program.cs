using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace StartupGuardianUI
{
    internal static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        private static int Main(string[] args)
        {
            try { SetProcessDPIAware(); } catch { }

            bool startInTray = false;
            bool installTask = false;
            bool removeTask = false;
            bool waitMutex = false;
            List<string> droppedFiles = new List<string>();

            foreach (string arg in args)
            {
                if (String.Equals(arg, "--tray", StringComparison.OrdinalIgnoreCase)) startInTray = true;
                else if (String.Equals(arg, "--install-task", StringComparison.OrdinalIgnoreCase)) installTask = true;
                else if (String.Equals(arg, "--remove-task", StringComparison.OrdinalIgnoreCase)) removeTask = true;
                else if (String.Equals(arg, "--wait-mutex", StringComparison.OrdinalIgnoreCase)) waitMutex = true;
                else if (!string.IsNullOrEmpty(arg) && File.Exists(arg)) droppedFiles.Add(arg);
            }

            string selfPath = Path.GetFullPath(Assembly.GetExecutingAssembly().Location);
            GuardianEngine engine = new GuardianEngine();

            if (installTask)
            {
                return AutostartHelper.ExecuteElevatedTaskAction(selfPath, true);
            }
            if (removeTask)
            {
                return AutostartHelper.ExecuteElevatedTaskAction(selfPath, false);
            }

            // If user dragged files directly onto the .exe icon in Explorer, import them immediately
            foreach (string f in droppedFiles)
            {
                string msg;
                engine.ImportFile(f, out msg);
            }

            string mutexName = "Local\\StartupGuardianUI_SingleInstance";
            string wakeupEventName = "Local\\StartupGuardianUI_Wakeup";

            bool createdNew;
            using (Mutex mutex = new Mutex(false, mutexName, out createdNew))
            {
                bool acquired = false;
                try
                {
                    acquired = mutex.WaitOne(waitMutex ? 6000 : 0, false);
                }
                catch (AbandonedMutexException)
                {
                    acquired = true;
                }

                if (!acquired)
                {
                    // Signal existing instance to bring its UI window to front and refresh
                    try
                    {
                        using (EventWaitHandle ev = EventWaitHandle.OpenExisting(wakeupEventName))
                        {
                            ev.Set();
                        }
                    }
                    catch { }
                    return 0;
                }

                try
                {
                    try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }

                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);

                    using (EventWaitHandle wakeupEvent = new EventWaitHandle(false, EventResetMode.AutoReset, wakeupEventName))
                    using (MainForm form = new MainForm(engine, startInTray, wakeupEvent))
                    {
                        Application.Run(form);
                    }
                }
                finally
                {
                    try { mutex.ReleaseMutex(); } catch { }
                }

                return 0;
            }
        }
    }
}
