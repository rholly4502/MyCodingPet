# Design: MyCodingPet v3.1 — "Focus Pet"

Status: draft (usulan desain, belum diimplementasi)  
Tanggal: 2026-12-18  
Penulis: Hermes (berdasarkan diskusi dengan Rholly)

## 1. Latar belakang

MyCodingPet v3.0.0 sudah punya fondasi fokus yang kuat:
- Pomodoro (`🍅 Fokus 25m`, preset 15/25/50, istirahat, +20 XP / +20 🪙 saat tuntas) — `ToolWindows/PetToolWindowControl.xaml.cs`.
- Mode tenang (`🛡 FocusShieldEnabled`), mute saat Pomodoro (`MuteDuringPomodoro`), auto-ghost.
- Pengingat mata 20-20-20 (`EyeBreakReminderEnabled`, `_eyeCareTimer`).
- Tracking harian: `TotalPomodorosCompleted`, `DailyPomodorosProgress`, `DailyFocusQuestClaimed`, quest harian "1× Pomodoro".
- Heatmap/streak 28 hari (`BuildHeatmapSummary`), sound effect opsional.

Namun pengalaman "fokus" masih terasa sebagai **timer tombol** di ToolWindow, bukan sebagai perilaku teman yang menemani. Pet belum secara jelas mengekspresikan state *sedang fokus / sedang istirahat / baru selesai* di editor maupun di panel.

## 2. Tujuan

Membuat fitur fokus terasa hidup dan konsisten (v3.1 "Focus Pet") dengan perubahan kecil dan aditif, tanpa merombak arsitektur yang sudah ada.

**Hasil yang diinginkan:**
- Satu sesi fokus punya ritual jelas: mulai → menemani → istirahat → selesai.
- Pet menampilkan state fokus secara visual (ekspresi/badge/animasi ringan) di ToolWindow **dan** Editor Overlay.
- Progres fokus terlihat (countdown + progress), bukan hanya angka menit.
- Statistik fokus harian ringan memotivasi kebiasaan (tanpa bikin UI berat).
- Semua tetap menghormati mode tenang/ghost/low-power yang sudah ada.

## 3. Non-goal

- **Bukan** aplikasi WPF desktop mandiri (itu produk terpisah; MyCodingPet tetap VSIX di dalam Visual Studio).
- Tidak menambah backend/cloud sync/leaderboard.
- Tidak mengubah 9 pet vector bawaan atau format skin custom 16×9.
- Tidak menambah dependency NuGet baru.
- Tidak mengganti model ekonomi/XP yang sudah ada (hanya mengaitkan event fokus ke hook yang sudah tersedia).
- Tidak mengubah perilaku build/save/debug yang sudah stabil (M2).

## 4. Keputusan desain utama

### 4.1 Improve MyCodingPet, bukan project baru
Alasan: ~70% fondasi sudah ada (Pomodoro, FocusShield, eye-care, quest, coin/XP, streak, overlay). Membangun "Focus Pet" standalone berarti kehilangan reaksi event IDE (keunikan MyCodingPet) dan menggandakan kerja. Improve ini memperdalam nilai yang sudah ada.

### 4.2 State machine fokus eksplisit
Formalkan state yang saat ini implisit (`_focusRunning`, `_focusBreakMode`, `_focusRemainingSec`):

```
Idle -> (StartFocus) -> Focusing
Focusing -> (Timer habis) -> Break
Focusing -> (Stop) -> Idle
Break -> (Timer habis / Skip) -> Idle (atau siap sesi baru)
Break -> (StartBreak manual) -> Break
```

State ini tetap sumber kebenaran di ToolWindow (UI thread), diekspos ke store sebagai status ringkas agar overlay bisa membaca tanpa coupling ke control.

### 4.3 Additive, schema-safe
Field state baru bersifat opsional dengan default aman; bump `SchemaVersion` (v4 → v5) + `MigrateIfNeeded()` mengisi default. Tidak ada migrasi destruktif.

## 5. Perubahan yang diusulkan

### 5.1 Model & penyimpanan (`MyCodingPet.Core/PetModels.cs`, `PetState.cs`/storage)
Tambah field (default aman, `[DataMember]`):
- `int TotalFocusMinutes` (akumulasi menit fokus selesai; turunan/akumulasi dari sesi).
- `int DailyFocusMinutes` (reset harian bersama quest harian).
- `int DailyFocusSessions` (jumlah sesi fokus tuntas hari ini).
- `int FocusStreakDays` + `string LastFocusDate` (streak hari yang menyelesaikan ≥1 sesi fokus; terpisah dari `CodingStreakDays`).
- `int LongestFocusStreakDays`.

Bump: `CurrentSchemaVersion = 5`. `MigrateIfNeeded()` / `SetDefaults` mengisi nilai default untuk state v4 ke bawah. `TouchDailyStreak`/reset harian diperluas agar counter fokus harian ikut reset saat tanggal berganti (konsisten dengan quest harian).

Hook store (`Services/PetStore.cs`):
- `RecordPomodoroCompleted()` tetap dipakai; diperluas untuk mengakumulasi `DailyFocusMinutes += PomodoroWorkMinutes`, `TotalFocusMinutes += PomodoroWorkMinutes`, `DailyFocusSessions++`, update focus streak, lalu evaluasi achievement fokus baru.
- `bool IsFocusBreakActive` (atau status enum ringan) untuk dibaca overlay; `IsQuietFocus` tetap (`FocusShieldEnabled || (IsPomodoroActive && MuteDuringPomodoro)`).

### 5.2 UI ToolWindow (`PetToolWindowControl.xaml` + `.xaml.cs`)
**Progress yang terlihat:**
- Ganti/augmentasi label tombol fokus dengan **progress ring/bar** kecil (WPF `ProgressBar` atau arc sederhana) yang menampilkan sisa waktu vs durasi total sesi. Tetap ringan (update per detik, sudah ada tick 1s).
- Teks status fokus ringkas: `Fokus 12:30 tersisa` / `Istirahat 03:10` / `Siap fokus 25m`.

**Ritual:**
- Saat mulai fokus: speech + ekspresi fokus/typing-calm, badge `🍅` (sudah ada jalur badge).
- Saat masuk break: speech istirahat + pet ekspresi rileks/sleepy-cute (reuse ekspresi yang ada, tanpa aset baru); tampilkan 3 aksi cepat kecil (opsional, satu baris): `👀 mata` / `💧 minum` / `🤸 regang` yang hanya memunculkan quip/animasi kecil + reset pengingat terkait (tanpa mekanik baru yang kompleks).
- Saat selesai fokus: confetti/celebration yang sudah ada + ringkasan singkat (`Sesi ke-N hari ini, total X menit`).

**Kontrol yang sudah ada dipertahankan:** preset 15/25/50, mulai/stop, break manual, eye-care toggle.

### 5.3 Editor Overlay (`Adornments/EditorPetAgent.cs` / sprite)
- Saat `IsPomodoroActive` (fokus): pet lebih tenang (kurangi zoomies/dance acak, kecepatan gerak sedikit lebih kalem) dan tampilkan badge/progress kecil `🍅 mm:ss` atau ikon fokus; ekspresi `TypingFocus`/calm.
- Saat break: ekspresi santai, badge `☕`.
- Saat `FocusShieldEnabled`: perilaku existing (anteng, tanpa bubble/partikel) tetap, diprioritaskan.
- Hormati `AutoGhostMode`, low-power, `MuteDuringPomodoro` (tidak ada bunyi/partikel gaduh).

Implementasi minimal: baca status dari `PetStore` (flag/remaining seconds yang diekspos), jangan memindahkan timer ke overlay.

### 5.4 Statistik fokus (ringan)
Di panel/dashboard yang sudah ada (heatmap/summary area):
- Baris ringkas: `Fokus hari ini: N sesi · X menit` dan `Streak fokus: Nd`.
- Tidak perlu halaman baru; cukup TextBlock tambahan di section yang sudah ada.

### 5.5 Achievement / quest (reuse katalog)
Tambah achievement berbasis data yang sudah/akan ada (di `PetAchievementCatalog`), contoh:
- `first_focus` — selesaikan 1 Pomodoro/fokus sesi (bisa selaras dengan TotalPomodorosCompleted >= 1).
- `focus_60min_day` — 60 menit fokus dalam sehari.
- `focus_streak_3` / `focus_streak_7`.

Semua dievaluasi lewat jalur `RecordPomodoroCompleted()`/evaluasi achievement existing; tanpa sistem baru.

### 5.6 Suara (opsional, default OFF)
Reuse `PetSoundService` (WAV PCM in-memory, default OFF). Tidak ada aset baru wajib; bunyi fokus mulai/break boleh memakai nada yang sudah ada atau ditiadakan (keputusan implementasi, tetap OFF by default).

## 6. File yang terdampak (perkiraan)

| Area | File |
|---|---|
| Model/state | `MyCodingPet.Core/PetModels.cs` (field + schema v5 + migrate/reset) |
| Store | `MyCodingPet/Services/PetStore.cs` (record focus, expose status) |
| UI | `MyCodingPet/ToolWindows/PetToolWindowControl.xaml` |
| UI logic | `MyCodingPet/ToolWindows/PetToolWindowControl.xaml.cs` |
| Overlay | `MyCodingPet/Adornments/EditorPetAgent.cs` (baca status fokus) |
| Achievement | `MyCodingPet/Services/PetAchievementCatalog.cs` (item baru) |
| Opsi | `MyCodingPet/Options/PetOptionsPage*.cs` (bila expose toggle baru; minimal) |
| Test | `MyCodingPet.Tests/*` (migration v4→v5, reset harian fokus, streak fokus, record pomodoro) |
| Docs | `README.md`, `CHANGELOG.md`, `docs/ROADMAP-v3.0.md` (mark v3.1 item) |

Catatan: `PetStateStorage.cs` hanya disentuh jika format migrasi butuh; prefer migrasi di model (`MigrateIfNeeded`) sesuai pola existing.

## 7. Acceptance criteria

1. Mulai/stop/preset Pomodoro tetap berfungsi seperti v3.0 (regresi nol).
2. Saat fokus aktif, ToolWindow menampilkan sisa waktu + indikator progres yang bergerak.
3. Saat fokus aktif, overlay menampilkan indikator fokus (badge/ekspresi tenang) dan tidak mengganggu (ghost/quiet-focus tetap berlaku).
4. Saat break, pet menampilkan state istirahat yang jelas; transisi ke idle bersih.
5. Menyelesaikan sesi menambah `TotalPomodorosCompleted`, coin/XP, `DailyFocusMinutes/Sessions`, dan memicu quest/achievement terkait.
6. Focus streak bertambah hanya sekali per hari ketika ≥1 sesi tuntas; reset harian tidak merusak streak historis.
7. State v4 lama dimuat tanpa error, termigrasi ke v5 dengan default aman.
8. Build + unit test lulus (`dotnet test` untuk `MyCodingPet.Core`/Tests; VSIX build di lingkungan VS 2022).

## 8. Rencana test

**Unit (CI-able, net10.0):**
- Migrasi v4 → v5: field baru default benar, field lama tidak berubah.
- Reset harian: `DailyFocusMinutes/Sessions` reset saat tanggal berganti; `FocusStreakDays` mengikuti aturan.
- `RecordPomodoroCompleted()`: menambah total/daily minutes/sessions, coin/XP, quest, achievement.
- Batas nilai (clamp) untuk field baru.

**Manual (VS 2022):**
- Mulai fokus 15/25/50, stop, selesai → break → idle.
- Overlay menampilkan badge/ekspresi fokus & break; ghost/shield/mute tetap bekerja.
- Save/load state, tutup-buka VS, verifikasi persist & migrasi.
- Cek tidak ada spam notifikasi saat FocusShield/mute aktif.

## 9. Risiko & mitigasi

| Risiko | Mitigasi |
|---|---|
| Timer/state ganda (ToolWindow vs overlay) bikin desync | Satu sumber kebenaran: timer di ToolWindow; overlay hanya baca state store |
| UI terlalu rame/berisik | Hormati `IsQuietFocus`, `FocusShieldEnabled`, `AutoGhostMode`; default behavior kalem |
| Migrasi state merusak data user | Bump schema + default aman + backup `.bak` existing + test migrasi |
| Regresi Pomodoro existing | Pertahankan API `RecordPomodoroCompleted()`/field lama; tambah test regresi |
| Build VSIX butuh VS 2022 | Unit test di Core net10.0 jalan di CI; VSIX diverifikasi manual/CI Windows |

## 10. Rollout

1. PR desain ini (disetujui/didiskusikan).
2. Implementasi kecil bertahap: (a) model+store+test, (b) ToolWindow progress/ritual, (c) overlay indikator, (d) docs/changelog.
3. Rilis sebagai v3.1.0 (SemVer minor; additive).

## 11. Pertanyaan terbuka

- Apakah streak fokus dihitung "≥1 sesi tuntas" (sederhana) atau "≥X menit"? (usulan: ≥1 sesi tuntas).
- Apakah perlu mode "target menit harian" di v3.1 atau ditunda? (usulan: tunda, mulai dari statistik dulu).
- Apakah progress di overlay cukup badge `🍅 mm:ss` teks, atau perlu arc kecil? (usulan: badge teks dulu, paling ringan).
