# MyCodingPet — Roadmap v3.0

Roadmap ini disusun dan diselaraskan setelah verifikasi kode lengkap (v2.0.0 → v2.1.0). Daftar perbaikan rinci ada di [`IMPROVEMENTS.md`](IMPROVEMENTS.md).

---

## 1. Kondisi Saat Ini (v2.1.0 — M0 Selesai)

| Area | Status |
|---|---|
| Animasi dan visual | Kuat: 60fps VSync, spring physics, 20 ekspresi, 9 pet, party 1–4, 3 tema, 6 topi |
| Event IDE | Save (anti-farm cooldown), build (abaikan Clean, 1 reward/sesi), debugger break/run, squiggle error |
| Progres | XP & level, streak harian (`InvariantCulture`), Pomodoro. Feed/Pat/Ball/Nap sudah ada di ToolWindow; efek low-stat di editor masuk M1 |
| Penyimpanan | `MyCodingPet.Core`: atomik (`.tmp` → replace), backup `.bak`, `SchemaVersion = 2`, offline decay lembut, log error ke `ActivityLog` & file log |
| Kualitas kode & CI | `MyCodingPet.Core` (`net472;net10.0`) + `MyCodingPet.Tests` (xUnit) + GitHub Actions CI + `build-vsix.ps1` deterministik |
| Target VS | `[17.0,19.0)` (VS 2022 17.x teruji), `amd64`, per-user (`AllUsers="false"`) |

---

## 2. Tahapan

Ukuran usaha: **S** ≤ 1 hari, **M** 2–4 hari, **L** 1–2 minggu, **XL** > 2 minggu.

### M0 — Fondasi dan Stabilisasi (rilis v2.1.0) ✅
Tujuan: aman dikembangkan, anti-farm XP, ada unit test dan CI.

- [x] Anti-farm XP (`XpRewardGuard`): cooldown save per-file (`90s`) & global (`15s`), abaikan `vsBuildActionClean`, reward build 1× per sesi. **S**
- [x] Tulis state atomik (`.tmp` lalu replace), backup `.bak` saat file korup, `SchemaVersion = 2` dan `MigrateIfNeeded()`. **M**
- [x] `TryParseExact` (`InvariantCulture`) + abstraksi waktu `IClock` untuk streak & `ApplyOfflineDecay()` lembut. **S**
- [x] Logging error I/O ke `ActivityLog` VS dan `%LocalAppData%\MyCodingPet\mycodingpet.log`. **S**
- [x] Proyek `MyCodingPet.Core` (`net472;net10.0`) + proyek test xUnit `MyCodingPet.Tests`. **M**
- [x] Ganti batas enum hardcode dengan `Enum.GetValues` / `Enum.IsDefined`. **S**
- [x] Perbaiki `MyCodingPetPackage.Dispose` agar tidak memblokir shutdown VS, sinkronkan `icon.png`, dan pin versi NuGet di `build-vsix.ps1`. **S**
- [x] GitHub Actions CI (`.github/workflows/ci.yml`): restore, test, build `.vsix`, SHA256, upload artefak. **M**
- [x] Dokumentasi: satu jalur build resmi di `README.md` + `CHANGELOG.md`. **S**

### M1 — Progres, Ekonomi & Kenyamanan Editor (rilis v2.5.0) ✅
Tujuan: alasan membuka pet setiap hari + UX editor bebas gangguan.

- [x] Efek visual & perilaku stat rendah di **Editor Overlay** (pelan/lesu/badge `🍖`/`💤` saat Hunger < 30 atau Energy < 20). **S**
- [x] **Auto-Ghost / Fade Mode (`👻`)**: pet otomatis memudar (`Opacity 0.30`) saat kursor/ketikan mendekat + tahan `Alt` untuk *click-through*. **S**
- [x] **Presentation / Meeting Shield (`🛡`)**: mode tenang instan (tanpa bubble/partikel/lompatan) saat share screen. **S**
- [x] **Kepribadian & Quip Per-Spesies (`PetQuipCatalog`) + Rename Pet Kustom** (nama tidak tertimpa saat ganti spesies). **M**
- [x] **Ukuran Pet di Editor (`S / M / L`)** + **Export/Import `pet-state.json`**. **S**
- [x] **Cozy Sound Effects Opsional (`PetSoundService`, Default OFF)** via WAV PCM ringan in-memory untuk Pat, Build Sukses, Level Up, & Pomodoro. **S**
- [x] Koin (`🪙`), toko topi, 3 daily quest harian, dan 8 achievement/badge (`PetAchievementCatalog`). **L**
- [x] **Visual Tier Evolution** ringan (`🥚 Baby` Lv 1–2, `🐾 Dewasa` Lv 3–5, `✨ Star` Lv 6–9 sparkle aura, `👑 Legend` Lv 10+ golden halo). **M**
- [x] Pemecahan modular awal: `PetHatLayer.cs`, `PetContextMenuBuilder.cs`, `PetQuipCatalog.cs`, `PetAchievementCatalog`. **M**

### M2 — Kesadaran IDE (rilis v3.0.0) ✅
Tujuan: pet terasa tahu apa yang sedang dikerjakan.

- [x] Event bertipe di `PetEventHub`: `ExceptionThrown`, `TestRunPassed/Failed`, `VcsCommitted/Pushed/PushFailed`, `WarningMoodChanged`. **M**
- [x] Detektif debugger spesifik per jenis exception (`OnExceptionThrown` / `OnExceptionNotHandled` + `IdeOutputParser.ClassifyException`). **M**
- [x] **TFS/TFVC & Git Commit/Push Watcher:** `VcsAndOutputMonitor` membaca Output Pane (`Source Control - Team Foundation`, `Source Control - Git`) serta `.git/logs` (`FileSystemWatcher`). **S**
- [x] Reaksi ke Test Explorer (`Tests` Output Pane) & jumlah warning/TODO di layar. **L**
- [ ] Evaluasi migrasi event DTE (COM) ke layanan VS modern (`IVsSolutionBuildManager`, `IVsDebugger`, RDT). **M**

### M3 — Custom Pixel-Art Pet & Dashboard Kesehatan (rilis v3.0.0) ✅
Tujuan: ekspansi konten tanpa compile ulang + produktivitas sehat.

- [x] **Custom Pixel-Art Pet Loader (grid 16×9 ala Clawd dalam JSON)** di `%LocalAppData%\MyCodingPet\skins\` (`CustomSkinLoader` + `sample-slime.json`). **M**
- [x] Heatmap harian bergaya GitHub (28 hari) dan ringkasan aktivitas (`BuildHeatmapSummary`). **M**
- [x] Pengingat 20-20-20 untuk mata, minum, dan peregangan (`_eyeCareTimer`). **S**
- [x] Pomodoro dengan durasi bisa diatur (`15/3`, `25/5`, `50/10`) + tombol istirahat + peredam notifikasi (`MuteDuringPomodoro`). **S**
- [x] Halaman `Tools > Options > My Coding Pet` (`PetOptionsPage`) untuk interval decay, nilai XP, ukuran pet, Pomodoro, dan nama pet. **M**

### M4 — Fitur Opsional (Setelah v3.0)
- [ ] **Pet AI / Rubber Duck (Opt-in penuh):** klik kanan "Jelaskan error ini" dengan pratinjau + redaksi token/connection-string (mendukung endpoint custom/local). **L**
- [ ] **Sosial (jika dipakai tim):** backend kecil untuk leaderboard streak & kunjungan pet teman (hanya statistik agregat). **XL**

---

## 3. Rilis dan Distribusi

- [x] GitHub Actions CI dengan artefak `.vsix` dan checksum SHA256. **M**
- [ ] Auto-update lewat *private gallery feed* (Atom) di GitHub Pages. **L**
- [x] Penomoran SemVer sinkron antara manifest, `README.md`, dan `CHANGELOG.md`. **S**
- [x] Catatan IP tetap berlaku: karakter `Claude`, `Clawd`, `Volty`, dan referensi game pihak ketiga hanya untuk **penggunaan pribadi**. **S**
