using System;
using System.Collections.Generic;
using System.IO;
using FanPilot;

static partial class Tests
{
    static void RunMaintenanceTests()
    {
        Run("elevated G-Helper remains detectable and stale mode clears on exit", delegate
        {
            string file = Path.Combine(output, "elevated-mode.json");
            File.WriteAllText(file, "{\"performance_mode\":0}");
            bool running = true;
            int denied = 0;
            using (var source = new GHelperModeSource(file, null, () => running ? new[] { System.Diagnostics.Process.GetCurrentProcess() } : new System.Diagnostics.Process[0], delegate
            {
                denied++;
                throw new System.ComponentModel.Win32Exception(5);
            }))
            {
                for (int i = 0; i < 6; i++)
                    Check(source.Read() == PerformanceMode.Balanced, "Lost elevated process");
                Check(denied == 1, "Repeated denied handle checks");
                File.WriteAllText(file, "{ \"performance_mode\":1}");
                Check(source.Read() == PerformanceMode.Turbo, "Missed mode change");
                running = false;
                Check(source.Read() == null, "Reused stopped mode");
            }
        });
        Run("backup restores calibration, profile, preset and shortcut after corruption", delegate
        {
            var prefs = new Preferences
            {
                Percent = 73,
                Hotkey = 121,
                ManualProfile = PerformanceMode.Turbo,
                CurvePresets = new List<CurvePreset>
                {
                    new CurvePreset
                    {
                        Name = "Quiet",
                        Curve = Profile()
                    }
                },
                Calibration = new FanCalibration
                {
                    CreatedUtc = DateTime.UtcNow,
                    MaximumOnly = true,
                    Id = "sample",
                    Maxima = new[]
                    {
                        5400,
                        5500
                    }
                }
            };
            prefs.EnsureProfiles();
            prefs.Profiles.Set(PerformanceMode.Turbo, Profile());
            prefs.Profiles.SetPresetName(PerformanceMode.Turbo, "Quiet");
            prefs.Save();
            prefs.Percent = 80;
            prefs.Save();
            string path = Preferences.FilePath;
            File.WriteAllText(path, "truncated");
            var restored = Preferences.Load();
            Check(restored.Percent == 73 && restored.Hotkey == 121 && restored.Calibration.Maxima[1] == 5500 && restored.CurvePresets[0].Name == "Quiet" && restored.Profiles.PresetName(PerformanceMode.Turbo) == "Quiet" && restored.RecoveryNotice != null, "Incomplete recovery");
            restored.Save();
            Check(File.ReadAllText(path + ".damaged") == "truncated" && Preferences.Load().RecoveryNotice == null, "Did not retain unreadable input");
            File.Delete(path);
            Check(Preferences.Load().Percent == 73, "Lost good backup during recovery");
        });
        Run("two damaged settings files preserve the original and report defaults", delegate
        {
            string path = Preferences.FilePath;
            File.WriteAllText(path, "bad primary");
            File.WriteAllText(path + ".bak", "bad backup");
            var defaults = Preferences.Load();
            Check(defaults.Percent == 90 && defaults.RecoveryNotice.Contains("defaults"), "Silent fallback");
            defaults.Save();
            Check(File.ReadAllText(path + ".damaged") == "bad primary", "Original overwritten");
        });
        Run("log rotation bounds both files and retains the newest entries", delegate
        {
            string path = Path.Combine(output, "rotation.log");
            File.WriteAllText(path, new string ('a', 524287));
            AppPaths.AppendLog(path, "second");
            Check(File.ReadAllText(path + ".old").Length == 524287, "Missing rotated log");
            for (int i = 0; i < 70; i++)
                AppPaths.AppendLog(path, new string ('b', 9000));
            AppPaths.AppendLog(path, "last");
            Check(new FileInfo(path).Length <= 524288 && new FileInfo(path + ".old").Length <= 524288 && File.ReadAllText(path).Contains("last") && !File.ReadAllText(path + ".old").Contains("aaaa"), "Log size or content");
        });
        Run("100 polls reuse a live process and throttle absent process scans", delegate
        {
            foreach (bool active in new[]
            {
                true,
                false
            }

            )
            {
                int scans = 0;
                using (var source = new GHelperModeSource(Path.Combine(output, "missing-config.json"), null, delegate
                {
                    scans++;
                    return active ? new[]
                    {
                        System.Diagnostics.Process.GetCurrentProcess()
                    }

                    : new System.Diagnostics.Process[0];
                }))
                {
                    for (int i = 0; i < 100; i++)
                        source.Read();
                    Check(scans == 1, "Repeated process enumeration");
                }
            }
        });
        Run("100 unchanged polls read config once and refresh on edit, stop and restart", delegate
        {
            string file = Path.Combine(output, "cache.json");
            bool running = true;
            File.WriteAllText(file, "{\"performance_mode\":0}");
            using (var source = new GHelperModeSource(file, delegate
            {
                return running;
            }))
            {
                for (int i = 0; i < 100; i++)
                    Check(source.Read() == (PerformanceMode)0, "Lost cached mode");
                Check(source.ConfigReads == 1, "Reparsed unchanged config");
                File.WriteAllText(file, "{\"performance_mode\":1}");
                File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddSeconds(-5));
                Check(source.Read() == (PerformanceMode)1 && source.ConfigReads == 2, "Missed mode change");
                running = false;
                Check(source.Read() == null, "Stale stopped mode");
                running = true;
                Check(source.Read() == (PerformanceMode)1 && source.ConfigReads == 3, "Stale restart");
                File.Delete(file);
                Check(source.Read() == null, "Reused deleted config");
            }
        });
    }
}
