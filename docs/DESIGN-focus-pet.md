# Design: MyCodingPet v3.1 — "Focus Pet" (Complete Edition)

- **Status:** Implemented (`v3.1.0`)
- **Tanggal:** 2026-12-18
- **Target Rilis:** `v3.1.0` (SemVer minor; additive & schema-safe `v4 -> v5`)
- **Kontributor Desain:** Rholly, Hermes (draft v1), Neon (audit codebase, deep research & UI/UX architecture v2)

---

## 1. Latar Belakang & Evaluasi Kondisi v3.0.0

MyCodingPet `v3.0.0` sudah memiliki pondasi fokus yang solid:
- Pomodoro fleksibel (preset `15/3`, `25/5`, `50/10`, +20 XP / +20 🪙 saat tuntas) di `ToolWindows/PetToolWindowControl.xaml.cs`.
- Mode tenang (`FocusShieldEnabled`), `MuteDuringPomodoro`, `AutoGhostMode`, `LowPowerMode`.
- Pengingat mata 20-20-20 (`EyeBreakReminderEnabled`, `_eyeCareTimer`).
- Tracking harian (`TotalPomodorosCompleted`, `DailyPomodorosProgress`, `DailyFocusQuestClaimed`), heatmap 28 hari (`BuildHeatmapSummary`), 10 achievement, dan `PetSoundService` in-memory PCM.

**Celah utama pada v3.0.0 (hasil audit kode + riset UX):**
1. **Timer berhenti saat ToolWindow disembunyikan:** `_focusTimer` hidup di `PetToolWindowControl` dan dimatikan di `OnControlUnloaded`. Karena `PetToolWindow` di-dock satu grup dengan `Solution Explorer`, pindah tab langsung membekukan timer.
2. **"Button Wall" di ToolWindow:** Saat ini ada 28+ tombol kotak seragam di `PetToolWindowControl.xaml`. Tombol `🍅 Fokus 25m` tenggelam di tengah `UniformGrid` 3×2 tanpa hierarki visual, tanpa progress bar/ring, dan preset harus diklik berulang.
3. **Pengalaman fokus belum terasa "menemani":** Pet belum berubah perilaku menjadi *body-doubling partner* (kalem saat fokus, rileks saat break, merayakan saat selesai), dan saat masuk break otomatis `IsPomodoroActive` masih tertinggal `true`.
4. **Hard cutoff 25m rawan memotong *flow* debugging:** Belum ada `Pause/Resume`, belum ada opsi perpanjangan flow (`+5m` / soft overtime), belum ada label niat sesi (*"Lagi ngerjain apa?"*), dan timer tidak terlihat bila ToolWindow tertutup.

---

## 2. Tujuan & Prinsip Desain

Membuat pengalaman fokus di Visual Studio terasa seperti **teman ngoding yang hidup, tenang, dan anti-rasa-bersalah (*zero-guilt*)**, tanpa merombak arsitektur inti dan tanpa menambah dependency NuGet baru.

**Prinsip Utama (hasil riset *Spirit City: Lofi Sessions*, *Focus Friend*, *Tomito*, *Finch*, *Session*, *Stretchly*):**
1. **Parallel Body-Doubling:** Pet bekerja tenang di samping developer saat fokus (tanpa zoomies/bubble distraktif), lalu ekspresif di momen transisi (mulai, selesai, break).
2. **Flow-Preserving & Zero-Guilt:** Tidak ada modal pemblokir layar, tidak ada alarm kasar, tidak ada pet mati/tomat busuk jika batal di tengah. Mendukung `Pause/Resume`, `+5m` Flow Extension, dan *soft overtime*.
3. **Single Source of Truth:** State machine & timer fokus hidup di package/store level (`MyCodingPet.Core` + `PetStore`), bukan di UI control yang bisa di-unload.
4. **Crafted Compact UI (prinsip `gemini-frontend-design` + `nano-banana-parallax`):** Zero button-wall, 1 Primary CTA jelas, segmented control untuk preset, angka *tabular* anti-goyang, dan kedalaman panggung 2.5D ringan 100% WPF vector.
5. **Respect CPU, Battery & Accessibility:** Hormati `FocusShieldEnabled`, `AutoGhostMode`, `LowPowerMode`, `MuteDuringPomodoro`, dan `SystemParameters.ClientAreaAnimation`.

---

## 3. Non-Goal & Evaluasi Teknologi Tambahan

- **Bukan aplikasi WPF desktop mandiri:** MyCodingPet tetap VSIX native di dalam Visual Studio 2022.
- **Tidak menambah NuGet dependency eksternal:** Semua UI (circular ring, segmented control, parallax 2.5D, audio PCM) dibangun 100% dengan WPF + .NET Framework 4.7.2 bawaan.
- **Tidak memakai aset 4K WebP / API Key gambar runtime:** Inspirasi `nano-banana-parallax` diterapkan sebagai **3-plane WPF vector depth** (`z-far` / `z-mid` / `z-near`), bukan pipeline file gambar 4K web agar ukuran VSIX tetap ~110 KB & 100% offline.
- **Tidak mengintegrasikan Genie 4 (`models/genie-4`) ke dalam VSIX:** Genie 4 adalah streaming video interaktif cloud berbayar (~`$0.101/detik` / `$6.05/menit`, batas sesi 120 detik, butuh backend ephemeral token & WebRTC). Tidak cocok untuk ekstensi IDE lokal yang harus zero-cost & zero-latency. *(Jika ingin dieksplorasi nanti, tempatnya adalah web companion / showcase eksperimental terpisah di luar VSIX.)*
- **Tidak menambah backend, cloud sync, atau leaderboard.**
- **Tidak mengubah 9 sprite vector bawaan, format custom skin 16×9, maupun perilaku build/save/VCS/test (M2) yang sudah stabil.**

---

## 4. Arsitektur & State Machine Fokus (Core + Package-Level)

### 4.1 Explicit 5-State Machine di `MyCodingPet.Core`
Memindahkan state fokus dari field privat ToolWindow ke kelas pure testable `MyCodingPet.Core/FocusSessionStateMachine.cs` (menggunakan `IClock`):

```text
Idle
  ├── StartFocus(workMin, breakMin, intention) ──> Focusing
  └── StartBreak(breakMin) ──────────────────────> Break

Focusing
  ├── Pause() ───────────────────────────────────> Paused
  ├── ExtendMinutes(+5) ─────────────────────────> Focusing (tambah sisa waktu & target)
  ├── Timer == 0 (SoftOvertime OFF) ─────────────> [Award Session] -> Break
  ├── Timer == 0 (SoftOvertime ON)  ─────────────> [Award Session] -> Overtime
  └── Stop() ────────────────────────────────────> [Optional partial minutes if >= 5m] -> Idle

Paused
  ├── Resume() ──────────────────────────────────> Focusing
  └── Stop() ────────────────────────────────────> [Optional partial minutes if >= 5m] -> Idle

Overtime (Flow Protection: count-up +00:01, +00:02...)
  ├── StartBreak() ──────────────────────────────> Break (akumulasi menit overtime ke Daily/TotalFocusMinutes)
  └── Stop() ────────────────────────────────────> Idle  (akumulasi menit overtime)

Break
  ├── Timer == 0 / SkipBreak() ──────────────────> Idle
  └── StartFocus(...) ───────────────────────────> Focusing
```

**Keunggulan desain ini:**
- **Kebal tab switch:** Pindah dari `MyCodingPet` ke `Solution Explorer` tidak pernah mematikan timer karena `DispatcherTimer` (1 detik) dimiliki `PetStore`.
- **Anti-desync preset:** Durasi sesi aktif (`ActiveWorkMinutes`, `ActiveBreakMinutes`) dikunci saat `StartFocus()` dipanggil. Mengubah preset `15/25/50` saat timer berjalan tidak merusak perhitungan kredit menit sesi yang sedang aktif.
- **Anti-guilt partial credit:** Jika user terpaksa `Stop()` di menit ke-12 karena meeting mendadak, tidak ada penalti stats/streak; menit fokus aktual (`>= 5` menit) tetap dicatat ke `DailyFocusMinutes`/`TotalFocusMinutes` (tanpa bonus full-session quest/coin/achievement agar anti-farm).
- **Perbaikan bug `IsQuietFocus`:** `IsQuietFocus` menjadi `State.FocusShieldEnabled || (Focus.Phase == FocusPhase.Focusing && State.MuteDuringPomodoro)`. Saat masuk `Break` atau `Overtime`, quiet-mute otomatis terlepas secara bersih.
- **Auto-Pause saat Windows Lock / Sleep (opsional, default ON):** `MyCodingPetPackage` subscribe sekali ke `Microsoft.Win32.SystemEvents.SessionSwitch` (`SessionLock` -> pause jika `Focusing`) & `PowerModeChanged` (`Suspend` -> pause), lalu **wajib unsubscribe (`-=`) di `MyCodingPetPackage.Dispose`** agar zero memory leak.

### 4.2 Snapshot Ringkas untuk Subscriber (`FocusSessionSnapshot`)
`PetStore` mempublikasikan `FocusStateChanged` (event ringan setiap transisi fase atau tick 1 detik saat aktif) berisi struct/class immutable:
- `FocusPhase Phase` (`Idle`, `Focusing`, `Paused`, `Overtime`, `Break`)
- `int RemainingSeconds` (atau `OvertimeSeconds` saat `Overtime`)
- `int TotalSeconds` (untuk progress `0.0..1.0`)
- `double Progress` (`0.0..1.0`)
- `string Intention` (teks pendek opsional, maks 40 char)
- `string FormattedClock` (`"24:59"` atau `"+02:14"`)

---

## 5. Redesign UI ToolWindow (Prinsip `gemini-frontend-design` + `nano-banana-parallax`)

### 5.1 Panggung Pet 2.5D Parallax (`PetStage`, 100% Native WPF Vector)
Terinspirasi prinsip **3 real depth planes** dari `nano-banana-parallax`, `PetStage` (`Height="162"`) dipecah menjadi 3 layer vector ringan dengan `TranslateTransform` (zero-layout, GPU-friendly):

| Depth Plane | Parallax Factor | Konten Native WPF | Reaksi Fase Fokus |
|---|---|---|---|
| **`z-far`** (Sky & Atmosphere) | `0.2×` pointer/pet | Gradient langit, bintang/awan lembut | Transisi warna atmosfer halus: `Idle` (tema aktif) → `Focusing` (warm dusk / deep focus glow) → `Overtime` (aurora ungu tenang) → `Break` (fajar/mint segar) |
| **`z-mid`** (Horizon, Props & Pet) | `0.6×` + Pet `1.0×` | Siluet bukit/terumbu, **Focus Desk Prop** (lampu meja menyala saat `Focusing`, cangkir kopi berasap lembut saat `Break`), karakter Pet | Pet masuk mode *body-doubling*: tenang di dekat lampu meja, ekspresi `TypingFocus` saat fokus; rileks (`Relieved`/`Sleepy`) di dekat cangkir saat break |
| **`z-near`** (Foreground Framing) | `1.3×` opposing | Siluet rumput / daun / gelembung tipis di tepi bawah-kiri & bawah-kanan | Memberi rasa kedalaman 2.5D saat mouse melintas di stage. **Otomatis dimatikan** jika `LowPowerMode` ON atau `SystemParameters.ClientAreaAnimation == false`. |

### 5.2 Focus Hero Card — Mengganti "Button Wall"
Di atas daftar tombol sekunder (langsung di bawah `PetStage`), tambahkan **Focus Hero Card** yang bersih dan langsung terbaca:

```text
┌──────────────────────────────────────────────────────────┐
│  [ ◯ 18:42 ]   Fokus · Fix bug TFS check-in              │
│   (arc ring)   Sesi ke-2 hari ini · 45m · 🔥 3d          │
│                                                          │
│  [ 15m | ● 25m | 50m ]         [ 🍅 Mulai Fokus ]        │
│  (segmented RadioButton)        (1 Primary CTA)          │
└──────────────────────────────────────────────────────────┘
```

**Detail craft UI (adaptasi `gemini-frontend-design` ke WPF):**
1. **Circular Progress Ring (Pure WPF, zero NuGet):**
   - Menggunakan 2 `Ellipse` (`Track` + `ProgressArc`) dengan `StrokeDashArray` (rumus unit ketebalan WPF: `C = Math.PI * (diameter - thickness) / thickness`, `StrokeDashArray = { C * progress, C }`, `RotateTransform(-90)`).
   - Saat `progress == 0`, sembunyikan arc agar `Round` cap tidak menyisakan titik.
2. **Tabular Numerals (anti-jitter):**
   - `TextBlock` countdown wajib memakai `Typography.NumeralAlignment="Tabular"` dan `Typography.NumeralStyle="Lining"` sehingga lebar angka `1` dan `8` identik dan teks tidak goyang tiap detik.
3. **1 Primary CTA + Secondary Actions Kontekstual:**
   - Saat `Idle`: Primary = `🍅 Mulai Fokus` | Segmented preset `15m | 25m | 50m` | Input mini opsional *"Lagi ngerjain apa?"* (collapse/subtle placeholder).
   - Saat `Focusing`: Primary = `⏸ Jeda` | Secondary kecil = `+5m`, `⏹ Stop`.
   - Saat `Paused`: Primary = `▶ Lanjut` | Secondary kecil = `⏹ Stop`.
   - Saat `Overtime`: Primary = `☕ Mulai Break` | Secondary kecil = `⏹ Selesai`.
   - Saat `Break`: Primary = `⏭ Lewati Break` | Bar 1 baris ritual break muncul kontekstual (`👀 Mata` · `💧 Minum` · `🤸 Regang`) — otomatis `Collapsed` saat bukan `Break`.
4. **Semantik Warna Aksen per Fase (konsisten Catppuccin Mocha / VS Dark):**
   - `Idle`: `#89B4FA` (Biru lembut)
   - `Focusing`: `#FAB387` (Peach/Amber hangat)
   - `Overtime`: `#CBA6F7` (Lavender tenang)
   - `Paused`: `#9399B2` (Slate redup)
   - `Break`: `#A6E3A1` (Mint segar)
5. **Merapikan Panel di Bawah Focus Card (mengurangi visual noise):**
   - Pertahankan 3 ukuran font terukur (`15px` header, `11.5px` body/control, `10.5px` caption), `SnapsToDevicePixels="True"`, `UseLayoutRounding="True"`.
   - Hapus tombol duplikat `🍅 Fokus 25m`, `⏱ 25m/5m`, dan `☕ Break` yang sebelumnya terpencar di 2 tempat berbeda (`Quick Cozy` & `Dashboard`), karena semuanya sudah terkonsolidasi rapi di **Focus Hero Card**.
   - Kelompokkan area bawah menjadi 3 `Expander` bersih tanpa nested card-in-card:
     - `🐾 Interaksi, Karakter & Party` (species 3×3 + Feed/Play/Dance/Nap/Hat/Theme)
     - `🎯 Quest, Toko, Statistik & Skin` (Daily Quests, Hat Shop, Achievements, Heatmap 28d + Ringkasan Fokus Hari Ini & Focus Streak, Custom Skin)
     - `⚙ Pengaturan Editor & Mode Tenang` (Shield, Ghost, Sound, Roaming, Perch, Climb, Size, Eye-Care, LowPower, Soft-Overtime, StatusBar, Export/Import)

---

## 6. Editor Overlay & Visual Studio Status Bar Integration

### 6.1 Editor Overlay (`Adornments/EditorPetAgent.cs` + `PetContextMenuBuilder.cs`)
- **Non-Flipped Focus Pill (bukan `PetSprite.SetBadge`!):**
  - Karena `_root` memakai `_flip` (`ScaleTransform(_dir, 1)`), angka countdown di dalam `_sprite._badge` akan terbalik (`03:21`) saat pet hadap kiri.
  - Solusi: Tambah elemen adornment kecil `_focusPill` (mirip `_bubble`, `IsHitTestVisible = false`, **tanpa `_flip`**) melayang rapi di atas/samping kepala pet.
  - **Aturan Party Mode (2–4 pet):** `_focusPill` **hanya tampil pada pet leader (`_isLeader`)** agar editor tidak penuh teks kembar.
  - Format pill: `🍅 18:42` (`Focusing`), `⏸ 18:42` (`Paused`), `✨ +02:14` (`Overtime`), `☕ 03:10` (`Break`). Tersembunyi saat `Idle`.
  - Hormati `AutoGhostMode` (ikut memudar bersama opacity pet) dan `FocusShieldEnabled` (pill tetap boleh tampil sangat subtle di `Opacity = 0.65` atau disembunyikan penuh jika user pilih mode ultra-hening).
- **Perilaku Body-Doubling:**
  - Saat `Focusing`: nonaktifkan random zoomies/dance, perlambat kecepatan jalan (`0.55×`), kurangi frekuensi lompat acak, set ekspresi `TypingFocus`.
  - Saat `Overtime`: ekspresi `Cool` / `TypingFocus`, tanpa popup mengganggu.
  - Saat `Break`: ekspresi `Relieved` / `Sleepy`, gerak santai.
- **Kontrol dari Klik Kanan Pet (`PetContextMenuBuilder.cs`):**
  - Tambah submenu `🍅 Focus Pet` (`Mulai Fokus 25m`, `Jeda / Lanjut`, `+5 Menit`, `Mulai Break`, `Hentikan Sesi`) sehingga developer bisa memakai Focus Pet **tanpa pernah membuka ToolWindow**.

### 6.2 Visual Studio Status Bar (`IVsStatusbar`) — Opsional (Default ON)
Memberikan indikator pasif `🍅 18:42` (atau `🍅 18:42 · Fix TFS`) di status bar bawah Visual Studio saat sesi aktif:
- **Aturan Aman Microsoft Learn:**
  - **Dilarang keras** memanggil `FreezeOutput(1)` selama sesi berjalan.
  - Selalu cek `statusBar.IsFrozen(out int frozen)`; jika `frozen != 0`, skip tick tersebut.
  - Cek `statusBar.GetText(out string current)`: hanya tulis jika status bar kosong, `"Ready"`, atau sudah diawali prefix milik kita (`"🍅"`, `"☕"`, `"⏸"`, `"✨"`) — sehingga kita **selalu mengalah** saat Visual Studio sedang menampilkan pesan Build, IntelliSense, atau TFS/Git!
  - Update hanya saat teks berubah (`<= 1 Hz`), dan bersihkan (`SetText("")`) saat sesi kembali ke `Idle` (hanya jika teks status bar masih milik kita).

---

## 7. Model Data, Schema v5 & Achievement (`MyCodingPet.Core`)

### 7.1 Perubahan `PetState` (`MyCodingPet.Core/PetModels.cs`)
Bump `CurrentSchemaVersion = 5`. Semua field baru bersifat opsional `[DataMember]` dengan default aman dan migrasi otomatis di `MigrateIfNeeded()` + validasi di `ClampStats()`:

| Field Baru | Tipe | Default | Keterangan |
|---|---|---|---|
| `TotalFocusMinutes` | `int` | `0` | Akumulasi total menit fokus selesai (termasuk overtime & partial >= 5m) |
| `DailyFocusMinutes` | `int` | `0` | Menit fokus hari ini (reset harian di `EnsureDailyQuestsFresh`) |
| `FocusStreakDays` | `int` | `0` | Streak hari berturut-turut dengan `>= 1` sesi fokus tuntas |
| `LongestFocusStreakDays` | `int` | `0` | Rekor streak fokus terpanjang |
| `LastFocusDate` | `string` | `""` | Tanggal (`yyyy-MM-dd`, `InvariantCulture`) sesi fokus tuntas terakhir |
| `LastFocusIntention` | `string` | `""` | Label niat sesi terakhir (maks 40 char) |
| `SoftOvertimeEnabled` | `bool` | `true` | Saat timer habis, masuk `Overtime` (flow protection) alih-alih potong paksa |
| `AutoPauseOnLock` | `bool` | `true` | Otomatis pause saat Windows lock screen / suspend |
| `ShowFocusInStatusBar` | `bool` | `true` | Tampilkan timer ringkas di VS Status Bar saat sesi aktif |

> **Catatan Anti-Duplikasi:** Kita **tidak** menambah `DailyFocusSessions` sebagai `[DataMember]` baru, melainkan **me-reuse `DailyPomodorosProgress`** yang sudah ada dan sudah terhubung dengan Daily Quest & reset harian (bisa ditambah properti computed `public int DailyFocusSessions => DailyPomodorosProgress;`).

### 7.2 Achievement Baru (`MyCodingPet.Core/PetAchievements.cs`)
Melengkapi `focus_3` (*Deep Focus*, 3 Pomodoro) yang sudah ada, tambah 4 achievement baru (total 10 -> **14 achievement**):
- `first_focus` — **First Deep Dive** (`🍅`, selesaikan 1 sesi fokus, +20 🪙)
- `focus_60min_day` — **Hour of Flow** (`⏳`, kumpulkan 60 menit fokus dalam 1 hari, +50 🪙)
- `focus_streak_3` — **Focus Rhythm** (`🔥`, 3 hari focus streak berturut-turut, +45 🪙)
- `focus_streak_7` — **Zen Master** (`🧘`, 7 hari focus streak berturut-turut, +120 🪙)

### 7.3 Audio Cozy (Opsional, Default OFF)
- Reuse `PetSoundService` (in-memory synthesized PCM WAV, default OFF).
- Tambah 2 chime lembut pendek: `PlayFocusStart()` (nada naik hangat) dan `PlayBreakReady()` (nada turun rileks).
- *(Opsional Phase 2 / v3.1.1)*: Ambient **Soft Brown Noise** procedural in-memory dengan *Adaptive Fade* (pelan saat break, aktif saat fokus, 100% opt-in).

---

## 8. Daftar File yang Terdampak

| Area | File | Perubahan |
|---|---|---|
| **Core State Machine** | `MyCodingPet.Core/FocusSessionStateMachine.cs` *(baru)* | Pure 5-state machine (`Idle`/`Focusing`/`Paused`/`Overtime`/`Break`), `+5m`, overtime, partial credit, `IClock` |
| **Core Models** | `MyCodingPet.Core/PetModels.cs` | Schema `v4 -> v5`, field fokus baru, `TouchFocusStreak`, reset `DailyFocusMinutes`, clamp & migrasi |
| **Core Achievements** | `MyCodingPet.Core/PetAchievements.cs` | Tambah `first_focus`, `focus_60min_day`, `focus_streak_3`, `focus_streak_7` |
| **Package & Services** | `MyCodingPet/Services/PetStore.cs` | Pemilik tunggal `FocusSessionStateMachine` + 1s `DispatcherTimer`, `RecordPomodoroCompleted(int? minutes)`, `RecordPartialFocusMinutes(int)`, event `FocusStateChanged` |
| **Package & OS Hooks** | `MyCodingPet/MyCodingPetPackage.cs` | Hook `SystemEvents.SessionSwitch` & `PowerModeChanged` (auto-pause + unsubscribe di `Dispose`) + polite `IVsStatusbar` sync |
| **Options Page** | `MyCodingPet/Options/PetOptionsPage.cs` | Expose `SoftOvertimeEnabled`, `AutoPauseOnLock`, `ShowFocusInStatusBar` di `Tools > Options` |
| **ToolWindow UI** | `MyCodingPet/ToolWindows/PetToolWindowControl.xaml` | 3-plane 2.5D `PetStage`, **Focus Hero Card** (circular ring, tabular timer, segmented `15/25/50m`, intention input, contextual break ritual bar), konsolidasi button wall |
| **ToolWindow Logic** | `MyCodingPet/ToolWindows/PetToolWindowControl.xaml.cs` | Subscribe `PetStore.FocusStateChanged`, hapus timer lokal duplikat, `WakeUpIfNapping` saat start, update 3-plane parallax & atmospheric tint, ritual break (`👀`/`💧`/`🤸`) |
| **Editor Overlay** | `MyCodingPet/Adornments/EditorPetAgent.cs` | Tambah `_focusPill` non-flipped (leader-only), perilaku tenang body-doubling saat fokus, ekspresi `TypingFocus`/`Cool`/`Relieved` |
| **Context Menu** | `MyCodingPet/Adornments/PetContextMenuBuilder.cs` | Submenu `🍅 Focus Pet` untuk kontrol fokus langsung dari editor |
| **Audio** | `MyCodingPet/Services/PetSoundService.cs` | Tambah `PlayFocusStart()` & `PlayBreakReady()` (in-memory PCM, default OFF) |
| **Unit Tests** | `MyCodingPet.Tests/FocusSessionTests.cs` *(baru)* + existing tests | Test 5-state machine, pause/resume, `+5m`, overtime, partial credit, migrasi `v4 -> v5`, daily reset, focus streak, 4 achievement baru |
| **Manifest & Docs** | `MyCodingPet/source.extension.vsixmanifest`, `README.md`, `CHANGELOG.md`, `docs/ROADMAP-v3.0.md` | Bump versi `3.1.0` & dokumentasi |

---

## 9. Acceptance Criteria

1. **Zero Regression:** Semua fitur v3.0.0 (25 test lama, roaming, party, TFS/Git/Test detection, custom skins, atomic save) lulus tanpa regresi.
2. **Timer Kebal Tab Switch:** Menutup/menyembunyikan `PetToolWindow` atau pindah ke `Solution Explorer` **tidak** menghentikan timer; timer tetap jalan di background UI thread, overlay pill, dan VS Status Bar.
3. **5-State Flow Lengkap:** `Start`, `Pause/Resume`, `+5m`, `Soft Overtime -> Break`, `Stop` (tanpa hukuman, partial credit jika `>= 5m`), dan `Skip Break` bekerja mulus.
4. **UI Craft:** Focus Hero Card menampilkan circular ring smooth, angka *tabular* tanpa jitter, segmented preset `15m | 25m | 50m`, 1 Primary CTA kontekstual, dan 3-plane parallax halus di `PetStage` (otomatis nonaktif saat `LowPowerMode` / `ClientAreaAnimation == false`).
5. **Overlay & Status Bar Bersih:** `_focusPill` di editor **tidak pernah terbalik (mirror)** saat pet hadap kiri, hanya muncul di leader pet, menghormati `AutoGhostMode` & `FocusShieldEnabled`, dan `IVsStatusbar` selalu mengalah ke pesan build/VS tanpa pernah memanggil `FreezeOutput(1)`.
6. **Schema v4 -> v5 Aman:** File `pet-state.json` v4 lama termigrasi bersih dengan default aman; `FocusStreakDays` bertambah maksimal 1× per hari saat sesi tuntas.
7. **Build & Test Hijau:** `dotnet test` 100% pass (target 38+ tests), `scripts/build-vsix.ps1` **0 Warning(s), 0 Error(s)**.

---

## 10. Rencana Test

**Automated Unit Tests (`MyCodingPet.Tests`, `net10.0`, CI-able):**
- `FocusSessionStateMachine`: semua transisi (`Idle -> Focusing -> Paused -> Focusing -> Overtime -> Break -> Idle`), `+5m` extend, preset berubah di tengah sesi tidak merusak menit kredit, partial credit `< 5m` vs `>= 5m`.
- `PetState` v4 -> v5 migration: semua field baru terisi default benar (`SoftOvertimeEnabled = true`, `AutoPauseOnLock = true`, `ShowFocusInStatusBar = true`), data lama utuh.
- Daily reset & Focus Streak: ganti tanggal me-reset `DailyFocusMinutes` & `DailyPomodorosProgress`, hari berturut-turut menaikkan `FocusStreakDays` + `LongestFocusStreakDays`, lompat >1 hari mereset ke 1, 2 sesi di hari sama tidak menaikkan streak 2×.
- Achievements: unlock `first_focus`, `focus_60min_day`, `focus_streak_3`, `focus_streak_7` tanpa double-unlock.

**Manual QA di Visual Studio 2022:**
- Mulai fokus -> pindah tab ke `Solution Explorer` -> pastikan timer tetap jalan di Editor Overlay & VS Status Bar.
- Tes pet berjalan ke kiri & kanan di editor ukuran `Small` / `Medium` / `Large` + Party 3 pet: verifikasi `_focusPill` terbaca normal (tidak terbalik) dan hanya ada di leader pet.
- Tes Build saat fokus aktif: verifikasi VS Status Bar menampilkan pesan build normal (tidak berkedip/berebut teks).
- Tes Windows Lock (`Win+L`) lalu unlock: verifikasi sesi otomatis `Paused` dan bisa di-`Resume`.
- Tes klik 3 tombol break (`👀 Mata`, `💧 Minum`, `🤸 Regang`) dan verifikasi `👀 Mata` mereset pengingat 20-20-20.

---

## 11. Risiko & Mitigasi

| Risiko | Mitigasi |
|---|---|
| `SystemEvents.SessionSwitch` menyebabkan memory leak di VS | Subscribe 1× di `MyCodingPetPackage`, unsubscribe wajib di `Dispose(bool)` |
| `IVsStatusbar.SetText` bentrok dengan build/TFS status | Jangan pernah `FreezeOutput(1)`, cek `IsFrozen` & `GetText` prefix, yield ke pesan VS |
| `StrokeDashArray` WPF salah skala di HiDPI | Hitung keliling dalam satuan `StrokeThickness`: `Math.PI * (d - t) / t`; aktifkan `UseLayoutRounding` |
| Parallax 2.5D membebani CPU laptop | Gunakan 100% vector + `TranslateTransform` (zero layout), auto-disable di `LowPowerMode` & `ClientAreaAnimation == false` |
| User merasa UI masih terlalu padat | Focus Hero Card menyatukan 3 kontrol lama yang terpencar + semua menu sekunder dikelompokkan dalam 3 `Expander` rapi |

---

## 12. Urutan Implementasi Bertahap (`v3.1.0`)

1. **Stage A — Core & Tests:** `FocusSessionStateMachine`, `PetModels` schema v5, `PetAchievements` (+4), `FocusSessionTests`.
2. **Stage B — Store, OS Hooks & Status Bar:** `PetStore` focus engine + timer, `MyCodingPetPackage` (`SessionSwitch` + `IVsStatusbar`), `PetOptionsPage`, `PetSoundService`.
3. **Stage C — ToolWindow Redesign:** 3-plane 2.5D `PetStage`, Focus Hero Card (ring, tabular countdown, segmented `15/25/50m`, intention input, contextual break ritual bar), konsolidasi button wall.
4. **Stage D — Editor Overlay & Context Menu:** Non-flipped leader `_focusPill`, body-doubling calm motion, submenu klik kanan `🍅 Focus Pet`.
5. **Stage E — Verify, Docs & PR:** `dotnet test` + Release VSIX build (`0 Error, 0 Warning`), update `README.md`/`CHANGELOG.md`/`ROADMAP-v3.0.md`, PR ke `main`.

---

## 13. Keputusan yang Sudah Dikunci (dari Pertanyaan Terbuka v1)

1. **Focus Streak:** Dihitung `>= 1` sesi fokus tuntas per hari (adil untuk semua preset `15m`/`25m`/`50m`).
2. **Target Menit Harian:** Ditunda ke `v3.2`; di `v3.1` cukup statistik harian + achievement `focus_60min_day`.
3. **Indikator Overlay:** Pill teks non-flipped `🍅 mm:ss` hanya pada leader pet (paling ringan & jelas dibaca).
4. **Soft Overtime (Flow Protection):** Default `ON` (bisa dimatikan di `Tools > Options`) agar akhir Pomodoro tidak pernah memutus fokus debugging secara kasar.
