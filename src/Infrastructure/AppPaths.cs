using System;
using System.IO;
using System.Reflection;
using System.Security.Principal;

namespace FanPilot
{
    public static class AppPaths
    {
        public static string Executable
        {
            get
            {
                return Assembly.GetExecutingAssembly().Location;
            }
        }

        public static string Data
        {
            get
            {
                return Ensure(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FanPilotDial"));
            }
        }

        internal static bool IsHardwareCandidate
        {
            get
            {
#if FANPILOT_HARDWARE_CANDIDATE
                return true;
#else
                return false;
#endif
            }
        }

        internal static string DailyPreferences
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FanPilotDial", "settings.json");
            }
        }

        internal static string SettingsDirectory
        {
            get
            {
                return IsHardwareCandidate ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FanPilotDialCandidate") : Path.GetDirectoryName(DailyPreferences);
            }
        }

        public static string Cache
        {
            get
            {
                return Path.Combine(Path.GetDirectoryName(DailyPreferences), "runtime-v2");
            }
        }

        public static string Log
        {
            get
            {
                return Path.Combine(Ensure(SettingsDirectory), "startup.log");
            }
        }

        public static bool Administrator
        {
            get
            {
                return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
            }
        }

        static string Ensure(string path)
        {
            Directory.CreateDirectory(path);
            return path;
        }

        const int MaxLogBytes = 512 * 1024;
        static readonly object LogLock = new object ();
        internal static void AppendLog(string path, string line)
        {
            if (line.Length > 8192)
                line = line.Substring(0, 8192) + "…";
            line += Environment.NewLine;
            lock (LogLock)
            {
                var file = new FileInfo(path);
                if (file.Exists && file.Length + System.Text.Encoding.UTF8.GetByteCount(line) > MaxLogBytes)
                {
                    string previous = path + ".old";
                    if (File.Exists(previous))
                        File.Replace(path, previous, null);
                    else
                        File.Move(path, previous);
                }

                File.AppendAllText(path, line);
            }
        }

        public static void Trace(string message)
        {
            try
            {
                AppendLog(Log, DateTime.Now.ToString("s") + " " + message);
            }
            catch
            {
            }
        }
    }
}
