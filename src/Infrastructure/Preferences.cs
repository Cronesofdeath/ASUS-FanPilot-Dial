using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace FanPilot
{
    [DataContract]
    public sealed class Preferences
    {
        [DataMember]
        public int ThemeIndex;
        [DataMember]
        public int Percent = 90;
        [DataMember]
        public CurveSettings Curves = new CurveSettings();
        [DataMember]
        public ModeProfiles Profiles;
        [DataMember]
        public List<CurvePreset> CurvePresets;
        [DataMember(EmitDefaultValue = false)]
        public bool PersonalPresetsImported;
        [DataMember]
        public bool? FollowGHelper;
        [DataMember]
        public bool? UseCurveControl;
        [DataMember]
        public PerformanceMode? ManualProfile;
        public void EnsureProfiles()
        {
            try
            {
                if (Profiles == null)
                    throw new ArgumentException();
                Profiles.Validate();
            }
            catch
            {
                Profiles = ModeProfiles.Migrate(Curves);
            }

            if (!ManualProfile.HasValue || !ModeProfiles.IsValid(ManualProfile.Value))
                ManualProfile = PerformanceMode.Balanced;
        }

        [DataMember]
        public FanCalibration Calibration;
        [DataMember]
        public bool CloseToTray = true;
        [DataMember]
        public bool? AnimateFans;
        [DataMember]
        public bool HotkeyEnabled = false;
        [DataMember]
        public uint Modifiers = 3;
        [DataMember]
        public int Hotkey = 70;
        [DataMember]
        public int[] ShortcutKeys;
        public int[] GetShortcutKeys()
        {
            if (ShortcutKeys != null)
                return KeyChord.Validate(ShortcutKeys);
            if ((Modifiers & ~15u) != 0)
                throw new ArgumentException("Invalid legacy modifier flags.");
            var keys = new System.Collections.Generic.List<int>();
            if ((Modifiers & 2) != 0)
                keys.Add(17);
            if ((Modifiers & 1) != 0)
                keys.Add(18);
            if ((Modifiers & 4) != 0)
                keys.Add(16);
            if ((Modifiers & 8) != 0)
                keys.Add(91);
            keys.Add(Hotkey);
            return KeyChord.Validate(keys.ToArray());
        }

        public static string FilePath
        {
            get
            {
                string test = Environment.GetEnvironmentVariable("FANPILOT_DIAL_TEST_SETTINGS");
                return String.IsNullOrEmpty(test) ? Path.Combine(AppPaths.SettingsDirectory, "settings.json") : test;
            }
        }

        public void Validate()
        {
            Rules.Validate(Percent);
            GetShortcutKeys();
            EnsureProfiles();
        }

        const int MaxBytes = 262144;
        internal string RecoveryNotice { get; private set; }

        bool preserveDamagedFile;
        static Preferences Read(string path)
        {
            using (var file = File.OpenRead(path))
            {
                if (file.Length > MaxBytes)
                    throw new InvalidDataException("Settings file is too large.");
                var result = (Preferences)new DataContractJsonSerializer(typeof(Preferences)).ReadObject(file);
                if (result == null)
                    throw new InvalidDataException("Empty settings.");
                // Validate stored profiles before migration can replace invalid ones.
                if (result.Profiles != null)
                    result.Profiles.Validate();
                else if (result.Curves != null)
                    result.Curves.Validate(5, false);
                if (result.CurvePresets != null)
                    foreach (var preset in result.CurvePresets)
                    {
                        if (preset == null)
                            throw new InvalidDataException("Missing preset.");
                        preset.Validate();
                    }

                var calibration = result.Calibration;
                if (calibration != null)
                {
                    Array samples = calibration.MaximumOnly ? (Array)calibration.Maxima : calibration.Rpms;
                    if (samples == null || samples.Length == 0)
                        throw new InvalidDataException("Missing calibration.");
                    calibration.Validate(samples.Length);
                }

                result.Validate();
                return result;
            }
        }

        public static Preferences Load()
        {
            string path = FilePath;
            if (!File.Exists(path) && !File.Exists(path + ".bak") && String.IsNullOrEmpty(Environment.GetEnvironmentVariable("FANPILOT_DIAL_TEST_SETTINGS")))
            {
                var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                foreach (string candidate in new[]
                {
                    AppPaths.DailyPreferences,
                    Path.Combine(local, "FanPilotStudio", "settings.json"),
                    Path.Combine(local, "FanPilotExperimental", "settings.json")
                }

                )
                    if (File.Exists(candidate) || File.Exists(candidate + ".bak"))
                    {
                        path = candidate;
                        break;
                    }
            }

            if (!File.Exists(path) && !File.Exists(path + ".bak"))
                return new Preferences();
            try
            {
                return Read(path);
            }
            catch (Exception)
            {
                Preferences result;
                try
                {
                    result = Read(path + ".bak");
                    result.RecoveryNotice = "Settings recovered from the last backup. Check your profiles before starting.";
                }
                catch (Exception)
                {
                    result = new Preferences();
                    result.RecoveryNotice = "Settings could not be read. Using defaults. Check settings.json.damaged after saving.";
                }

                result.preserveDamagedFile = path == FilePath;
                return result;
            }
        }

        public void Save()
        {
            Validate();
            string path = FilePath, temp = path + ".tmp";
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            using (var file = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                new DataContractJsonSerializer(typeof(Preferences)).WriteObject(file, this);
                if (file.Length > MaxBytes)
                    throw new InvalidDataException("Settings file is too large.");
                file.Flush(true);
            }

            if (File.Exists(path))
                File.Replace(temp, path, path + (preserveDamagedFile ? ".damaged" : ".bak"));
            else
            {
                File.Move(temp, path);
                if (!File.Exists(path + ".bak"))
                    File.Copy(path, path + ".bak");
            }

            preserveDamagedFile = false;
        }
    }
}
