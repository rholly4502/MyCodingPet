# MyCodingPet — Daftar Improvement & Ide Fitur

Dokumen ini berisi daftar perbaikan teknis dan ide fitur hasil review kode lengkap (termasuk verifikasi `ToolWindows/PetToolWindowControl.xaml.cs`, `Adornments/EditorPetAgent.cs`, `Visuals/PetSprite.cs`, dan `Services/*`).

Rencana jangka panjang ada di [`ROADMAP-v3.0.md`](ROADMAP-v3.0.md). Item **M0 (v2.1.0)** telah diselesaikan dan ditandai `[x]`.

Prioritas: **P1** = bug/risiko data, **P2** = kualitas kode, **P3** = fitur baru.

---

## A. Perbaikan Teknis

### [x] A1. State ter-reset diam-diam jika JSON rusak — P1 *(Selesai v2.1.0)*
- **Solusi diterapkan:** `PetStateStorage` di `MyCodingPet.Core` menulis state secara atomik lewat `pet-state.json.tmp` lalu `File.Replace` / `Move`, serta mem-backup file korup ke `pet-state.json.bak` sebelum fallback ke default.

### [x] A2. Belum ada versi skema state — P1 *(Selesai v2.1.0)*
- **Solusi diterapkan:** Menambahkan `[DataMember] SchemaVersion` (`CurrentSchemaVersion = 2`) dan `MigrateIfNeeded()` saat `Load()`, sehingga state lama (v2.0.0) bermigrasi mulus tanpa kehilangan progres.

### [x] A3. Efek Hunger & Energy di Editor Overlay — P2 *(Selesai v2.5.0)*
- **Solusi diterapkan:** Mekanik Feed/Pat/Ball/Nap sudah ada di Tool Window, dan kini saat `Hunger < 30` atau `Energy < 20`, pet di Editor Overlay berjalan lebih pelan (`0.55×`), tidak melakukan zoomies/dance, dan menampilkan badge `🍖`/`💤` dengan ekspresi lesu.

### [x] A4. Batas enum di-hardcode — P2 *(Selesai v2.1.0)*
- **Solusi diterapkan:** `PetNames` dan `PetState` memakai cached `Enum.GetValues(...)` dan `Enum.IsDefined(...)` sehingga menambah spesies, tema, atau topi baru tidak perlu ubah banyak tempat.

### [x] A5. Decay hanya jalan saat VS terbuka — P2 *(Selesai v2.1.0)*
- **Solusi diterapkan:** `PetState.LastSavedUtc` disimpan dan `ApplyOfflineDecay()` menghitung decay lembut saat VS dibuka kembali (batas minimal Hunger `20`, Energy `25`).

### [x] A6. Error I/O ditelan total — P2 *(Selesai v2.1.0)*
- **Solusi diterapkan:** `PetStateStorage` mencatat kegagalan I/O ke `%LocalAppData%\MyCodingPet\mycodingpet.log` (maks 64 KB) dan VS `ActivityLog` tanpa mengganggu UI.

### [x] A7. Belum ada unit test — P2 *(Selesai v2.1.0)*
- **Solusi diterapkan:** Proyek `MyCodingPet.Core` (`net472;net10.0`) + `MyCodingPet.Tests` (xUnit) menguji `AddXp`, `TouchDailyStreak`, `TogglePartyMember`, `GetActiveParty`, `IsHatUnlocked`, `ClampStats`, `MigrateIfNeeded`, `ApplyOfflineDecay`, `XpRewardGuard`, dan `PetStateStorage`.

### [x] A8. Dukungan versi Visual Studio — *(Selesai / Terverifikasi)*
- Manifest menargetkan `[17.0,19.0)` (`amd64`) untuk Community, Pro, dan Enterprise, dan README mencatat versi VS yang sudah diuji.

### [x] A9. XP mudah di-farm — P1 *(Selesai v2.1.0)*
- **Solusi diterapkan:** `XpRewardGuard` menerapkan cooldown save per-file (`90s`) & global (`15s`), mengabaikan `vsBuildActionClean`, dan membatasi 1 reward per sesi build.

### [x] A10. Parsing tanggal streak — P2 *(Selesai v2.1.0)*
- **Solusi diterapkan:** `TouchDailyStreak` memakai `DateTime.TryParseExact("yyyy-MM-dd", CultureInfo.InvariantCulture)` dan abstraksi `IClock`.

### [ ] A11. Pecah file monolit sebelum M2/M4 — P2
- Pecah `EditorPetAgent.cs`, `PetSprite.cs`, dan `PetToolWindowControl.xaml.cs` menjadi modul kecil (`PetHatLayer`, `PetQuipCatalog`, `PetContextMenuBuilder`, `PetAchievementService`).

---

## B. Ide Fitur Baru (v2.5 – v3.0)

### B1. Achievement, Badge & Visual Tier Evolution — P3
- Badge dari counter yang sudah ada (`TotalSaves`, `TotalBuildsSucceeded`, `CodingStreakDays`), ditambah **visual tier evolution** ringan (mis. Lv 1–2 mungil, Lv 3–5 dewasa, Lv 6–9 sparkle aura, Lv 10+ legend halo).

### B2. Reaksi ke Event IDE Tambahan — P3
- `DebuggerEvents.OnExceptionThrown` / `OnExceptionNotHandled` (reaksi spesifik jenis exception).
- Hasil Test Explorer (hijau/merah).
- **Git commit watcher ringan** via `FileSystemWatcher` di `.git/logs/HEAD` (tanpa dependency Git berat).
- NuGet restore & Warning/TODO count.

### B3. UX Editor & Kenyamanan Harian (Tambahan Brainstorming) — P3
- **Auto-Ghost / Fade Mode (`👻`):** Opacity pet turun halus saat kursor mouse atau pengetikan mendekati posisi pet agar tidak menutupi kode, plus dukungan *click-through*.
- **Presentation / Meeting Shield (`🛡 Fokus Tenang`):** 1 klik untuk menahan pet duduk anteng di pojok tanpa bubble/partikel saat share screen atau deep focus.
- **Kepribadian & Quip Per-Spesies + Rename Pet Kustom:** Dialog unik per karakter (`Clawd`, `Byte`, `Finny`, `Sprout`, `Kuro`, dll.) dan nama kustom tidak tertimpa saat ganti spesies.
- **Cozy Sound Effects Opsional (Default OFF):** WAV ringan embedded untuk chime Build Sukses, Level Up, dan Pomodoro selesai.
- **Ukuran Pet di Editor (`S / M / L`) + Export/Import `pet-state.json`.**

### B4. Topi, Aksesori & Custom Pixel-Art Pet (16×9 JSON) — P3
- Topi musiman/achievement (B1), plus loader **Custom Pixel-Art Pet (grid 16×9 ala Clawd via JSON)** di `%LocalAppData%\MyCodingPet\skins\` tanpa mengubah 9 pet vector bawaan.

### B5. Halaman Options (`Tools > Options`), Statistik & Pomodoro Fleksibel — P3
- Pengaturan interval decay, ukuran pet, nama kustom, pilihan durasi Pomodoro (15/25/50m), dan ringkasan statistik harian/mingguan.
