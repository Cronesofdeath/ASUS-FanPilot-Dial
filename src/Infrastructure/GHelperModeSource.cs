using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace FanPilot
{
    internal interface IModeSource
    {
        PerformanceMode? Read();
    }

    internal sealed class DemoModeSource : IModeSource
    {
        public PerformanceMode? Mode = PerformanceMode.Balanced;
        public bool Fail { get; set; }

        public PerformanceMode? Read()
        {
            if (Fail)
                throw new IOException("Simulated mode-source failure.");
            return Mode;
        }
    }

    internal sealed class GHelperModeSource : IModeSource, IDisposable
    {
        readonly string path;
        readonly Func<bool> running;
        readonly Stopwatch age = new Stopwatch();
        readonly Stopwatch absent = new Stopwatch();
        Process process;
        DateTime writeTime;
        long size;
        PerformanceMode? cached;
        internal int ConfigReads { get; private set; }

        readonly Func<Process[]> scan;
        readonly Func<Process, bool> exited;
        bool useNameLookup;
        public GHelperModeSource() : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GHelper", "config.json"), null)
        {
        }

        internal GHelperModeSource(string path, Func<bool> running, Func<Process[]> scan = null, Func<Process, bool> exited = null)
        {
            this.path = path;
            this.running = running ?? IsRunning;
            this.scan = scan ?? (() => Process.GetProcessesByName("GHelper"));
            this.exited = exited ?? (item => item.HasExited);
        }

        bool IsRunning()
        {
            if (process != null)
            {
                try
                {
                    if (!exited(process))
                        return true;
                }
                catch (System.ComponentModel.Win32Exception error)
                {
                    if (error.NativeErrorCode != 5)
                        throw;
                    // Elevated G-Helper can be enumerated even when HasExited is denied.
                    useNameLookup = true;
                }

                Dispose();
                age.Reset();
            }

            if (absent.IsRunning && absent.ElapsedMilliseconds < 3000)
                return false;
            var candidates = scan();
            foreach (var candidate in candidates)
            {
                if (!useNameLookup && process == null)
                    process = candidate;
                else
                    candidate.Dispose();
            }

            if (candidates.Length == 0)
                absent.Restart();
            else
                absent.Reset();
            return candidates.Length != 0;
        }

        public void Dispose()
        {
            if (process != null)
                process.Dispose();
            process = null;
        }

        public PerformanceMode? Read()
        {
            try
            {
                if (!running())
                {
                    age.Reset();
                    return null;
                }

                // Recheck metadata every poll. Bound cache lifetime for timestamp-preserving edits.
                var info = new FileInfo(path);
                if (info.Length > 65536)
                {
                    age.Reset();
                    return null;
                }

                if (age.IsRunning && age.ElapsedMilliseconds < 15000 && info.LastWriteTimeUtc == writeTime && info.Length == size)
                    return cached;
                age.Reset();
                using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    if (file.Length > 65536)
                        return null;
                    ConfigReads++;
                    var config = (ModeConfig)new DataContractJsonSerializer(typeof(ModeConfig)).ReadObject(file);
                    if (config == null || !config.Value.HasValue)
                        return null;
                    var mode = (PerformanceMode)config.Value.Value;
                    if (!ModeProfiles.IsValid(mode))
                        return null;
                    writeTime = info.LastWriteTimeUtc;
                    size = info.Length;
                    cached = mode;
                    age.Restart();
                    return mode;
                }
            }
            catch
            {
                age.Reset();
                return null;
            }
        }

        [DataContract]
        sealed class ModeConfig
        {
            [DataMember(Name = "performance_mode")]
            public int? Value = null;
        }
    }
}
