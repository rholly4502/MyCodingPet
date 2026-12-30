# Changelog

Semua perubahan penting pada **MyCodingPet** dicatat di dokumen ini.

## [4.2.0] — 2026-12-30 (Cyber-Dino Rexy, Trophy Showcase, Focus Task Queue & Installer)
### Ditambahkan
- **Pet Ke-12 `🦖 Rexy` (`PetSpecies.Rex = 12`):** Cyber-Dino kuning-emas dengan visor VR indigo, mata LED ekspresif (`✕ ✕`, `^ ^`, `♥ ♥`, `> <`, `? ?`, `! !`), mohawk & 4 duri punggung oranye-merah ber-*follow-through*, ekor melengkung, quips khusus, glider default `MiniJetpack`, quirk `RexVisorOverdrive`, Night Glow, dan paritas penuh di Desktop & VSIX (melengkapi grid karakter 3×4).
- **Galeri `TrophyShowcaseWindow` (`🏆 Showcase`):** Jendela interaktif menampilkan seluruh achievement, 10 topi & aksesori (beli/pakai langsung), serta 5 dekorasi ruangan (beli/pajang). Tersedia di Focus Studio, klik kanan pet, dan System Tray.
- **Focus Task Queue, Box Breathing & Auto Long Break:** Daftar hingga 5 task fokus harian (`FocusTasks`) di Focus Studio (klik judul untuk set intention, centang untuk `+10 XP, +5 🪙`, otomatis tercantum di ringkasan standup), ritual `🌬 Napas 1m` (box breathing 4-4-4-4), dan *Auto Long Break* setiap 4 sesi fokus.
- **Schema v13 & 2 Achievement Baru (Total 27):** `decor_collector` (koleksi 3 dekorasi) dan `daily_goal_hit` (capai target fokus harian), plus `DailyFocusGoalMinutes` & `AutoPauseIdleMinutes` di `Tools > Options > My Coding Pet`.
- **Installer Per-User Desktop (`scripts/install-desktop.ps1`):** Install ke `%LocalAppData%\MyCodingPet\app\` dengan shortcut Start Menu & Desktop tanpa hak Administrator (mendukung `-Uninstall`).

## [4.0.0] — 2026-12-24 ("Living Desktop World" — Fase 1, 2, 3 & 4 Lengkap)
### Ditambahkan
- **Roadmap Desktop v4.0 ([`docs/ROADMAP-v4.0-desktop.md`](docs/ROADMAP-v4.0-desktop.md)):** Blueprint pengembangan besar 4 fase khusus `MyCodingPet.Desktop`.
- **Modularisasi Desktop Agent (`Agents/DesktopPetAgent.cs`, `Agents/DesktopPetAgent.Climbing.cs`, `Agents/DesktopPetAgent.Toybox.cs`, `Agents/DesktopPetAgent.Awareness.cs`, `Agents/DesktopFrameContext.cs`, `Agents/IDesktopPetHost.cs`):** Memisahkan logika agent dari `FloatingPetWindow.xaml.cs` ke modul terpisah yang bersih.
- **Animasi Panjat Tepi Monitor, Ceiling Crawl & Melayang Turun (`WallClimbGlideMath`):**
  - Pet dapat memanjat tepi kiri/kanan monitor secara otonom, lewat tombol/menu **`🧗 Panjat & Melayang!`**, atau dengan *drag & tempel* ke pinggir layar.
  - Berhenti di puncak layar, variasi merangkak di tepi atas (**Ceiling Crawl**), lalu melompat & melayang turun pelan dengan ayunan sinusoidal dan pendaratan *spring squash*.
- **Visual Glider & Toko Koin (`PetGliderLayer` & `PetGliderCatalog`):** Mode `Auto` (khas tiap spesies) + 5 glider (`🍃 Parasut Daun`, `☂️ Payung Cozy`, `🎈 Balon Pesta`, `🚀 Mini Jetpack`, `🪽 Sayap Bintang`).
- **Window Parkour & Multi-Monitor Seamless Roaming (`DesktopToyAndParkourMath`):**
  - Seluruh party (1–4 pet) dapat duduk di titlebar jendela aktif, memanjat sisi kiri/kanan jendela aplikasi, dan melayang turun halus pakai glider saat jendela digeser/ditutup.
  - Deteksi layout monitor bersebelahan otomatis agar pet bisa berjalan menyebrang antar monitor pada setup 2+ monitor.
- **Desktop Toybox & Event Cozy (`FloatingPetWindow.Toybox.cs`):**
  - Submenu **`🧸 Mainan Desktop`**: **Laser Pointer (`🔴`)**, **Snack Drop Mid-Air Catch** (`🍪 Kukis`, `🐟 Ikan`, `☕ Kopi` dengan Espresso Zoomies), **Trampolin Taskbar (`🎪`)** yang melontarkan pet ke udara lalu melayang turun, plus **Edge Peek (`👀`)** & kupu-kupu/kunang-kunang (`🦋`/`✨`).
- **PC & Developer Awareness (`DesktopAwarenessLogic`, `DesktopAwarenessService`, `DesktopGitWatcherService`):**
  - **Music-Reactive Pet (`🎧`):** Deteksi lagu aktif di Spotify / YouTube Music / VLC / SoundCloud → pet otomatis memakai `🎧 Headphones`, menampilkan judul singkat, dan *head-bob* santai.
  - **Typing Rhythm Anti-Keylogger (`⌨️`):** Ukur ritme input dari delta `GetLastInputInfo` vs posisi kursor tanpa global keyboard hook, memberi animasi bongo-bounce & hadiah *Flow Combo*.
  - **Standalone Multi-IDE Git Watcher (`📂`):** Pantau `.git/logs` hingga 8 repositori lokal agar commit & push dari VS Code, Cursor, Rider, atau terminal dirayakan langsung di Desktop.
  - **App-Context Mood (`🧠`):** Mood adaptif untuk IDE & Musik serta otomatis tenang saat meeting (Teams / Zoom / Google Meet).
- **Pixel Skin Studio v2 (`PixelSkinStudioWindow`, `PixelSkinStudioHelpers`):**
  - Editor multi-frame (`Idle`, `Walk`, `Glide`), tool **Bucket Fill**, **Symmetry X**, **Flip Horizontal**, **Undo/Redo 30 langkah** (`Ctrl+Z`/`Ctrl+Y`), **Import PNG → auto pixel-art 16×9 + auto-palet**, serta ekspor/impor **`.petpack`**.
- **Interactive 2.5D Room & Dynamic Sky/Weather (`FocusDashboardWindow.Phase4.cs`, `RoomWeatherAndUpdateLogic`):**
  - Lapisan langit panggung dinamis mengikuti waktu lokal (`🌅 Subuh`, `☀️ Siang`, `🌇 Senja`, `🌙 Malam`), partikel hujan (`Soft Rain`) & perapian (`Cozy Fireplace`), serta kunjungan interaktif pet ke dekorasi terpasang (`🪴 Monstera`, `📚 Buku`, `🕯️ Lilin`, `🐠 Akuarium`, `🎸 Gitar`).
- **Opt-in AI Rubber Duck Pet (`RubberDuckWindow`, `AiRubberDuckService`, `SecretRedactor`, `RubberDuckLogic`):**
  - Chat debugging sesuai kepribadian spesies dengan dukungan **Ollama lokal**, **LM Studio**, maupun endpoint OpenAI-compatible, tombol tempel error dari clipboard, dan **sensor rahasia otomatis** (API key, GitHub PAT, Google key, Bearer/JWT, password DB/URI).
- **GitHub Releases Update Checker (`DesktopUpdateService`):** Pemeriksaan rilis terbaru `rholly4502/MyCodingPet` secara on-demand langsung dari Focus Studio (`🔄 Update`) dengan pembuka halaman rilis aman.
- **Opt-in Desktop Weather & Wilayah Pilihan (`DesktopWeatherLogic`, `DesktopWeatherService`, `FloatingPetWindow.Weather.cs`):**
  - **Default `OFF` (0 koneksi internet & 0 partikel cuaca)**, mendukung preset offline (`🎵 Ambience`, `🌧 Hujan`, `❄️ Salju`, `🌸 Sakura`, `🍃 Gugur`) serta mode **`🌍 Cuaca Kota`** dengan 12 wilayah pilihan (Jakarta, Bandung, Surabaya, Yogyakarta, Bali, Medan, Makassar, Semarang, Singapura, Tokyo, Seoul, London) tanpa GPS/auto-location dan cache 30 menit.
  - Pet otomatis membawa **payung mini (`☂️`)** saat berjalan di tengah hujan, menimbulkan cipratan air saat mendarat, glider mendapat **wind-drift & wind-banking** saat berangin, serta bintang jatuh sesekali pada langit malam 2.5D.
- **Animasi Smooth & Microdetails:**
  - **Live Multi-Frame Custom Skin (`PetSprite.cs`):** Frame `Idle`, `Walk`, dan `Glide` dari Pixel Skin Studio v2 kini diputar hidup secara otomatis tanpa alokasi GC.
  - **Interactive Edge Peek, Zoomies Pawprints & Late-Night Contagious Yawn:** Pet yang mengintip melirik ke kursor lalu kabur malu-malu saat kursor mendekat, jejak kaki `🐾` saat *Espresso Zoomies*, dan menguap berantai antar pet di larut malam.
- **Performance Tuning & Efisiensi Daya:**
  - **Adaptive FPS Cap + Auto Hemat Baterai (`🔋`):** Cap default halus ke **60 FPS** (mencegah pemborosan CPU/GPU di monitor 120Hz–240Hz), otomatis turun ke **30 FPS** saat *Quiet Focus* atau laptop mode baterai, dan **~7 FPS** saat semua pet tidur.
  - **Off-UI Thread Awareness + Cache `hWnd` & DPI Matrix:** Scan `EnumWindows` & `Process` dipindahkan ke background thread dengan fast-path `O(1)` cached music handle, plus cache `TransformFromDevice` di `FloatingPetWindow` dan 64-slot zero-GC particle pool.
- **Rombak Karakter 2.5D Vector Chibi, 3 Karakter Baru & Party Maks 6 (`PetSprite.ChibiRigs.cs`):**
  - Rombak total visual **Mochi (`Cat`)**, **Kitsune (`Fox`)**, **Kuro**, **Volty** *(orisinal dengan jambul kilat)*, **Sprout** *(jubah 5 daun + kuncup bunga)*, serta polesan 2.5D **Byte (`Bot`)** & **Finny** dengan gradasi 2.5D, *specular gloss*, **mata vektor glossy berlapis** (*catchlight* + iris per spesies), kumis, ekor rubah lebat berujung putih, kalung lonceng Kuro, kilau masker/OLED, dll.
  - Tambah **3 karakter baru:** **Boo (`👻 Ghost`)** yang melayang lembut, **Pebble (`🐧 Penguin`)** dengan syal merah & sirip mengepak, serta **Boba (`🐶 Shiba`)** dengan alis *maro* & bandana teal (total 11 karakter; spesies lama `Claude` dihapus dengan migrasi otomatis aman ke `Clawd`).
  - Batas **Party maksimal naik dari 4 → 6 pet** sekaligus di desktop & menu!
- **Skema v11, 8 Achievement Baru & Unit Tests:** Tambahan 8 achievement baru (total 22) serta unit test lengkap di `V40DesktopPhase1Tests.cs` hingga `V40DesktopPhase45PolishTests.cs`.

## [3.2.0] — 2026-12-21 (Desktop Polish, Live Focus Sync, Window-Perching, Skin Studio & Decor Shop)
### Ditambahkan
- **Persistensi Penuh Desktop & Smart Single-Instance:** `TargetMonitorIndex`, `AmbienceMode`, `AmbienceVolume`, `AlwaysOnTop`, `ClickThrough`, `WindowPerch`, `HideInFullscreen`, dan `IdleAutoPause` kini tersimpan di `pet-state.json` (`SchemaVersion = 6`). Menjalankan `.exe` kedua langsung mengaktifkan jendela Focus Studio pertama lewat `EventWaitHandle` tanpa popup `MessageBox`.
- **Auto-Hide Fullscreen & Privacy-Safe Idle Auto-Pause (`SystemActivityService`):** Otomatis menyembunyikan floating pet saat fullscreen/presentasi/game (`SHQueryUserNotificationState`) dan otomatis menjeda sesi fokus saat idle OS melewati batas (`GetLastInputInfo`, default 5m, dapat dimatikan).
- **Live Focus Sync VSIX ↔ Desktop (`focus-live.json` / `LiveFocusSyncStorage`):** Sesi Fokus yang dimulai di Desktop otomatis tampil live di Status Bar & Editor Visual Studio (dan sebaliknya) dengan cross-process `Mutex` & guard PID/UTC.
- **Desktop Window-Perching (`🪟`):** Pet leader dapat duduk & berjalan santai di atas titlebar jendela aktif (Chrome, VS Code, Spotify, dll.) menggunakan `DwmGetWindowAttribute`.
- **Built-in 16×9 Pixel Skin Studio (`PixelSkinStudioWindow`):** Gambar skin pixel 16×9 langsung dengan live preview animasi `PetSprite`, palet hex/preset, template cepat, dan simpan otomatis ke `%LocalAppData%\MyCodingPet\skins\`.
- **Toko Dekorasi Panggung 2.5D (`RoomDecorCatalog`):** Beli & pajang hingga 3 dekorasi (`🪴 Monstera`, `📚 Tumpukan Buku`, `🕯️ Lilin Hangat`, `🐠 Akuarium Mini`, `🎸 Gitar Sudut`) dengan koin di Desktop maupun Visual Studio ToolWindow.
- **Target Menit Harian, Log 5 Sesi & Copy Ringkasan Standup:** Progress bar target fokus (`30/60/90/120m`), riwayat 5 sesi terakhir, dan tombol `📋 Copy Ringkasan` ke clipboard.
- **Ambience Mixer Diperluas (`FocusAmbienceService`):** Volume slider (`5%..100%`) + 2 soundscape procedural baru (`🔥 Cozy Fireplace` & `🌙 Soft Lo-Fi Hum`).
- **CI Workflow & Build Desktop:** GitHub Actions kini mem-build, mengemas ZIP + SHA256, dan meng-upload artifact `MyCodingPet-desktop` bersama `MyCodingPet-vsix`.

## [3.1.0] — 2026-12-18 ("Focus Pet" Complete Edition)
### Ditambahkan
- **Package-Level 5-State Focus Engine (`FocusSessionStateMachine` di `MyCodingPet.Core` + `PetStore`):** State eksplisit `Idle`, `Focusing`, `Paused`, `Overtime` (*Flow Protection*), dan `Break`. Timer tetap berjalan saat pindah tab ke `Solution Explorer` atau menutup ToolWindow, mendukung `Pause/Resume`, `+5m` extend, label niat sesi (*"Lagi ngerjain apa?"*), dan *zero-guilt partial credit* (`>= 5m`).
- **Auto-Pause OS Lock & Polite VS Status Bar (`MyCodingPetPackage`):** Otomatis jeda sesi saat Windows lock screen / sleep (`SystemEvents.SessionSwitch` & `PowerModeChanged`, dibersihkan di `Dispose`) serta indikator ringkas `🍅 mm:ss` di Status Bar Visual Studio yang selalu mengalah ke pesan build/TFS/Git.
- **Redesign ToolWindow — Focus Hero Card & 3-Plane 2.5D Parallax Stage:** Panggung pet dengan 3 layer kedalaman vector (`z-far` sky/atmosfer, `z-mid` horizon + lampu meja fokus / cangkir kopi, `z-near` foreground framing), circular progress ring murni WPF, angka *tabular* anti-jitter, segmented preset `15m | 25m | 50m`, 1 Primary CTA kontekstual, serta bar ritual istirahat (`👀 Mata 20s`, `💧 Minum`, `🤸 Regang`).
- **Editor Overlay Focus Pill & Context Menu:** Pill timer non-flipped khusus leader pet (`🍅 mm:ss` / `✨ +mm:ss` / `☕ mm:ss`) yang menghormati Auto-Ghost & Focus Shield, perilaku tenang *body-doubling* saat fokus, serta submenu klik kanan **`🍅 Focus Pet`**.
- **Schema v5, Focus Streak & 4 Achievement Baru:** `TotalFocusMinutes`, `DailyFocusMinutes`, `FocusStreakDays`, `LongestFocusStreakDays`, plus `first_focus`, `focus_60min_day`, `focus_streak_3`, `focus_streak_7` (total 14 achievement), dan 3 opsi baru di `Tools > Options > My Coding Pet`.

### Diperbaiki
- Memperbaiki bug di `EnsureDailyQuestsFresh` yang sebelumnya ikut me-reset statistik lifetime (`TotalCommits`, `DailyActivityMap`, dll.) saat tanggal berganti.
- Memperbaiki bug `IsPomodoroActive` yang tetap `true` saat masuk break otomatis sehingga mode hening kini terlepas bersih saat `Break`.

## [3.0.0] — 2026-12-09 (Milestone M2 + M3: IDE Awareness, TFS/Git VCS, Custom Skins & Health)
### Ditambahkan
- **Deteksi TFS/TFVC & Git Commit/Push (`VcsAndOutputMonitor` & `IdeOutputParser`):** Mendeteksi TFS check-in (*Changeset #... successfully checked in*), TFS-Git / Azure DevOps push, Git commit/push via Output Pane dan `.git/logs` `FileSystemWatcher` dengan XP, koin, dan selebrasi confetti.
- **Exception Detective & Test Explorer:** Hook `OnExceptionThrown` / `OnExceptionNotHandled` dengan hint per jenis exception, reaksi Test Explorer (hijau/merah), serta pengingat halus saat banyak warning/TODO.
- **Custom 16×9 Pixel-Art Pet Skins (`CustomSkinLoader`):** Muat skin JSON data-only dari `%LocalAppData%\MyCodingPet\skins\` (disertai `sample-slime.json`).
- **Dashboard Heatmap, Kesehatan 20-20-20 & Pomodoro Fleksibel:** Heatmap aktivitas 28 hari (`░▒▓█`), preset Pomodoro (`15/3`, `25/5`, `50/10`) + tombol `☕ Break`, serta pengingat mata 20-20-20.
- **Halaman `Tools > Options > My Coding Pet` (`PetOptionsPage`):** Pengaturan lengkap nama, ukuran pet, interval decay, XP save/build, Pomodoro, suara, dan Auto-Ghost.

## [2.5.0] — 2026-12-09 (Milestone M1: Progression, Economy & Cozy Editor UX)
### Ditambahkan
- **Ekonomi Koin (`🪙`), Toko Topi, Daily Quests & Achievements:** Kumpulkan koin dari Save (`+5`), Build Hijau (`+15`), Pomodoro (`+20`), Pat/Feed/Ball, selesaikan 3 Quest Harian, dan buka 8 Achievement (`PetAchievementCatalog`) + beli topi di Toko.
- **Visual Tier Evolution:** `🥚 Baby` (Lv 1–2), `🐾 Dewasa` (Lv 3–5), `✨ Star` (Lv 6–9 dengan aura sparkle), dan `👑 Legend` (Lv 10+ dengan golden halo).
- **Kenyamanan Editor:** **Auto-Ghost (`👻`)** memudar saat kursor/ketikan mendekat + tahan `Alt` untuk *click-through*, **Fokus Tenang (`🛡`)** untuk share screen/deep focus, **Ukuran Pet Editor (`S/M/L`)**, serta perilaku lesu saat `Hunger < 30` / `Energy < 20`.
- **Personalisasi & Backup:** **Rename Pet Kustom (`✏`)**, **Quip Per-Spesies (`PetQuipCatalog`)**, **Cozy SFX Opsional (`PetSoundService`)**, serta **Export/Import Save JSON**.
- **Modularisasi & Unit Tests:** Ekstrak `PetHatLayer.cs` & `PetContextMenuBuilder.cs`, plus `PetProgressionTests.cs`.

## [2.1.0] — 2026-12-09 (Milestone M0: Foundation & Stabilization)
### Ditambahkan
- **`MyCodingPet.Core` (`net472;net10.0`):** Memisahkan logika domain murni (`PetState`, `PetNames`, `PetStateStorage`, `XpRewardGuard`, `IClock`).
- **`MyCodingPet.Tests` (xUnit):** Unit test untuk XP/level, streak lintas culture, party management, unlock topi, offline decay, migrasi skema, cooldown anti-farm, dan storage atomik.
- **Anti-Farm XP (`XpRewardGuard`):** Cooldown save per-file (`90s`) & global (`15s`), mengabaikan `vsBuildActionClean`, dan membatasi reward build 1× per sesi.
- **Keamanan Data & Migrasi (`SchemaVersion = 2`):** Penulisan atomik (`.tmp` → replace), backup file korup ke `.bak`, offline decay lembut (floor Hunger `20`, Energy `25`), serta logging error I/O ke `ActivityLog` VS dan `%LocalAppData%\MyCodingPet\mycodingpet.log`.
- **CI Workflow (`.github/workflows/ci.yml`):** Build, unit test, packaging `.vsix`, dan checksum SHA256 otomatis di GitHub Actions.

### Diubah & Diperbaiki
- Parsing tanggal streak memakai `DateTime.TryParseExact(..., CultureInfo.InvariantCulture)` agar aman lintas culture.
- Menghapus batas enum yang di-hardcode dengan `Enum.GetValues` dan `Enum.IsDefined`.
- `MyCodingPetPackage.Dispose` tidak lagi memblokir UI thread saat Visual Studio ditutup.
- Menyinkronkan `icon.png` ke project dan memperbarui `scripts/build-vsix.ps1` agar mengemas `MyCodingPet.Core.dll` serta membaca versi NuGet dari `project.assets.json`.

## [2.0.0] — 2026-12-07 (60fps Spring Physics, Expressive Acting & Hats)
### Ditambahkan
- Loop animasi 60fps VSync (`CompositionTarget.Rendering`) dengan adaptive throttling (~25fps `LowPowerMode`, ~6fps sleep) dan zero-layout `RenderTransform`.
- Spring physics (`Spring1D`), anticipation crouch sebelum melompat, follow-through telinga/antena/snorkel/ekor/topi, smooth eye gaze, volume-preserving breathing, dan 20 ekspresi.
- 6 topi unlockable (`Headphones`, `Ribbon`, `CoolShades`, `DetectiveHat`, `WizardHat`, `Crown`) + Mode Detektif saat `DebuggerEvents.OnEnterBreakMode`.
- 4 gaya dance, 3 interaksi sosial antar-pet di Party, dan collapsible `Expander` di Tool Window.

## [1.6.0] — Initial Public Milestone
- Extension Visual Studio 2022 per-user (`AllUsers="false"`), 9 spesies pet, Party 1–4 pet, deteksi squiggle error merah, Pomodoro timer, daily coding streak, dan 3 tema cozy.
