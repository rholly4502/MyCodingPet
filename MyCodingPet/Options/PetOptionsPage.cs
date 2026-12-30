using System.ComponentModel;
using Microsoft.VisualStudio.Shell;
using MyCodingPet.Services;

namespace MyCodingPet.Options
{
    /// <summary>
    /// Visual Studio Tools > Options > My Coding Pet settings page backed directly by PetStore.State.
    /// </summary>
    public sealed class PetOptionsPage : DialogPage
    {
        [Category("Pet")]
        [DisplayName("Nama Pet")]
        [Description("Nama tampilan pet kamu (mengaktifkan nama kustom agar tidak tertimpa saat ganti spesies).")]
        public string PetName { get; set; } = "Mochi";

        [Category("Pet")]
        [DisplayName("Ukuran Pet Editor")]
        [Description("Ukuran sprite pet di tab kode (Small, Medium, Large).")]
        public EditorPetSize EditorSize { get; set; } = EditorPetSize.Medium;

        [Category("Kenyamanan")]
        [DisplayName("Auto-Ghost Mode")]
        [Description("Pet memudar otomatis saat kursor atau ketikan mendekati posisinya.")]
        public bool AutoGhostMode { get; set; } = true;

        [Category("Kenyamanan")]
        [DisplayName("Suara Cozy")]
        [Description("Aktifkan chime lembut saat elus, build sukses, level up, dan Pomodoro selesai.")]
        public bool SoundEffectsEnabled { get; set; } = false;

        [Category("Kenyamanan")]
        [DisplayName("Pengingat Mata 20-20-20")]
        [Description("Ingatkan istirahat mata setiap 20 menit saat ngoding.")]
        public bool EyeBreakReminderEnabled { get; set; } = true;

        [Category("Pomodoro & Progres")]
        [DisplayName("Durasi Fokus Pomodoro (menit)")]
        [Description("Durasi sesi fokus Pomodoro (5–90 menit).")]
        public int PomodoroWorkMinutes { get; set; } = 25;

        [Category("Pomodoro & Progres")]
        [DisplayName("Durasi Istirahat Pomodoro (menit)")]
        [Description("Durasi istirahat setelah sesi Pomodoro (1–30 menit).")]
        public int PomodoroBreakMinutes { get; set; } = 5;

        [Category("Pomodoro & Progres")]
        [DisplayName("Redam Notifikasi Saat Pomodoro")]
        [Description("Otomatis aktifkan mode tenang selama Pomodoro berjalan.")]
        public bool MuteDuringPomodoro { get; set; } = false;

        [Category("Pomodoro & Progres")]
        [DisplayName("Soft Overtime (Flow Protection)")]
        [Description("Saat timer fokus habis, masuk mode Overtime (+mm:ss) agar flow ngoding tidak terpotong paksa.")]
        public bool SoftOvertimeEnabled { get; set; } = true;

        [Category("Pomodoro & Progres")]
        [DisplayName("Auto-Pause Saat Kunci Layar")]
        [Description("Otomatis jeda sesi fokus saat Windows lock screen atau sleep.")]
        public bool AutoPauseOnLock { get; set; } = true;

        [Category("Pomodoro & Progres")]
        [DisplayName("Tampilkan Timer di Status Bar VS")]
        [Description("Tampilkan indikator ringkas 🍅 mm:ss di status bar bawah Visual Studio saat fokus aktif.")]
        public bool ShowFocusInStatusBar { get; set; } = true;

        [Category("Pomodoro & Progres")]
        [DisplayName("Target Fokus Harian (menit)")]
        [Description("Target menit fokus harian yang disinkronkan dengan Focus Studio (15–480 menit).")]
        public int DailyFocusGoalMinutes { get; set; } = 60;

        [Category("Pomodoro & Progres")]
        [DisplayName("Auto-Pause Saat Idle (menit)")]
        [Description("Otomatis jeda sesi fokus setelah N menit tidak ada input (0 = nonaktif).")]
        public int AutoPauseIdleMinutes { get; set; } = 5;

        [Category("Pomodoro & Progres")]
        [DisplayName("Interval Decay Stat (menit)")]
        [Description("Seberapa sering Hunger/Energy berkurang (1–15 menit).")]
        public int DecayIntervalMinutes { get; set; } = 1;

        [Category("Pomodoro & Progres")]
        [DisplayName("XP per Save")]
        [Description("Jumlah XP dasar per save produktif (1–50).")]
        public int SaveXpValue { get; set; } = 10;

        [Category("Pomodoro & Progres")]
        [DisplayName("XP per Build Hijau")]
        [Description("Jumlah XP dasar per build sukses (5–100).")]
        public int BuildXpValue { get; set; } = 25;

        public override void LoadSettingsFromStorage()
        {
            PetStore.Initialize();
            var s = PetStore.State;
            PetName = s.Name;
            EditorSize = (EditorPetSize)s.EditorSize;
            AutoGhostMode = s.AutoGhostMode;
            SoundEffectsEnabled = s.SoundEffectsEnabled;
            EyeBreakReminderEnabled = s.EyeBreakReminderEnabled;
            PomodoroWorkMinutes = s.PomodoroWorkMinutes;
            PomodoroBreakMinutes = s.PomodoroBreakMinutes;
            MuteDuringPomodoro = s.MuteDuringPomodoro;
            SoftOvertimeEnabled = s.SoftOvertimeEnabled;
            AutoPauseOnLock = s.AutoPauseOnLock;
            ShowFocusInStatusBar = s.ShowFocusInStatusBar;
            DailyFocusGoalMinutes = s.DailyFocusGoalMinutes;
            AutoPauseIdleMinutes = s.AutoPauseIdleMinutes;
            DecayIntervalMinutes = s.DecayIntervalMinutes;
            SaveXpValue = s.SaveXpValue;
            BuildXpValue = s.BuildXpValue;
        }

        public override void SaveSettingsToStorage()
        {
            PetStore.Mutate(s =>
            {
                var trimmed = (PetName ?? string.Empty).Trim();
                if (trimmed.Length > 0 && trimmed.Length <= 24 && !string.Equals(trimmed, s.Name, System.StringComparison.Ordinal))
                {
                    s.Name = trimmed;
                    s.CustomNameSet = true;
                }
                s.EditorSize = (int)EditorSize;
                s.AutoGhostMode = AutoGhostMode;
                s.SoundEffectsEnabled = SoundEffectsEnabled;
                s.EyeBreakReminderEnabled = EyeBreakReminderEnabled;
                s.PomodoroWorkMinutes = PomodoroWorkMinutes;
                s.PomodoroBreakMinutes = PomodoroBreakMinutes;
                s.MuteDuringPomodoro = MuteDuringPomodoro;
                s.SoftOvertimeEnabled = SoftOvertimeEnabled;
                s.AutoPauseOnLock = AutoPauseOnLock;
                s.ShowFocusInStatusBar = ShowFocusInStatusBar;
                s.DailyFocusGoalMinutes = DailyFocusGoalMinutes;
                s.AutoPauseIdleMinutes = AutoPauseIdleMinutes;
                s.DecayIntervalMinutes = DecayIntervalMinutes;
                s.SaveXpValue = SaveXpValue;
                s.BuildXpValue = BuildXpValue;
            });
        }
    }
}
