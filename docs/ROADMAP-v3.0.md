# MyCodingPet — Roadmap v3.0

Roadmap ini disusun setelah membaca `README.md`, `MyCodingPetPackage.cs`, `Services/*`, `source.extension.vsixmanifest`, `MyCodingPet.csproj`, dan `scripts/build-vsix.ps1`. File besar (`EditorPetAgent.cs` ±81 KB, `PetSprite.cs` ±86 KB, `PetToolWindowControl.xaml.cs` ±58 KB, `EditorPetHost.cs` ±23 KB) **hanya dinilai dari ukurannya, isinya belum dibaca baris per baris**. Poin yang bergantung pada isi file itu ditandai *(perlu verifikasi)*.

Daftar perbaikan kecil yang lebih rinci ada di [`IMPROVEMENTS.md`](IMPROVEMENTS.md).

---

## 1. Kondisi Saat Ini (v2.0.0)

| Area | Status |
|---|---|
| Animasi dan visual | Kuat: spring physics, 20 ekspresi, 9 pet, party 1–4, 3 tema, 6 topi |
| Event IDE | Save, build (sukses/gagal), debugger break/run, squiggle error di editor |
| Progres | XP dan level, streak harian, Pomodoro. Hunger, Energy, Happiness ada tapi efeknya belum jelas *(perlu verifikasi di ToolWindows)* |
| Penyimpanan | `pet-state.json` via `DataContractJsonSerializer`, tanpa versi skema dan tanpa backup |
| Target VS | Manifest sudah `[17.0,19.0)` (VS 2022 sampai versi 18.x), amd64 |
| Build dan distribusi | Script `build-vsix.ps1` dan `install-manual.ps1`. Tidak terlihat CI, release otomatis, atau auto-update |
| Kualitas kode | Tidak terlihat proyek test. Beberapa file monolit sangat besar |

## 2. Temuan Baru dari Review Kode

Temuan ini belum ada di dokumen improvement versi awal.

1. **XP mudah di-farm (P1).** `OnDocumentSaved` memberi `+10 XP` tanpa cooldown, jadi menahan `Ctrl+S` menaikkan level. `OnBuildDone` memberi `+25 XP` tanpa melihat jenis build. Parameter `vsBuildAction` dari `OnBuildBegin` diabaikan, sehingga **Clean** pun dihitung sebagai build sukses. Akibatnya topi (Lv 7 = Crown) dan streak kehilangan makna.
2. **Parsing tanggal streak bergantung culture (P2).** `LastActiveDate` ditulis `yyyy-MM-dd` tetapi dibaca dengan `DateTime.TryParse` tanpa `InvariantCulture`. Gunakan `TryParseExact`. Gunakan juga satu sumber waktu agar bisa dites dan aman terhadap pergantian hari atau perubahan jam sistem.
3. **Detektif debugger belum tahu jenis masalah (P2).** `IdeActivityKind` hanya `DebugBreakEntered`/`DebugRunEntered`. DTE punya `OnExceptionThrown` dan `OnExceptionNotHandled` yang belum dipakai, jadi pet tidak bisa bereaksi berbeda terhadap `NullReferenceException` dan `TimeoutException`.
4. **Event hub terlalu sederhana (P2).** `PetEventHub` memakai satu enum dan `detail` bertipe string. Untuk fitur baru (test, git, warning) lebih baik payload bertipe (record per event) dan event bus yang bisa di-unit-test.
5. **`Dispose` memblokir (P3).** `MyCodingPetPackage.Dispose` memanggil `JoinableTaskFactory.Run` untuk berpindah ke UI thread. Ini berpotensi menahan penutupan VS. Cukup simpan state secara sinkron lalu lepas event handler.
6. **Jalur build ganda yang tidak sinkron (P2).** README menyarankan build dari Visual Studio (`bin\Release\net472\MyCodingPet.vsix`), padahal `icon.png` dan `catalog.json` hanya dibuat oleh `build-vsix.ps1`, sedangkan manifest mereferensikan `icon.png`. *(Perlu verifikasi: VSIX hasil build VS kemungkinan tanpa ikon.)* Pilih satu jalur resmi dan dokumentasikan di README.
7. **Script build rapuh (P3).** `build-vsix.ps1` mengambil DLL pertama dari `lib\net4*` untuk lima paket NuGet memakai `Select-Object -First 1` dan versi NuGet terbaru di cache pengguna. Hasil build bisa berbeda antar mesin. Pin versi lewat `project.assets.json`.
8. **File monolit (P2).** `EditorPetAgent.cs`, `PetSprite.cs`, dan `PetToolWindowControl.xaml.cs` berukuran puluhan KB. Menambah fitur besar (skin plugin, evolusi, quest) akan sulit tanpa memecahnya lebih dulu. *(Perlu verifikasi isi.)*

---

## 3. Tahapan

Ukuran usaha: **S** ≤ 1 hari, **M** 2–4 hari, **L** 1–2 minggu, **XL** > 2 minggu. Perkiraan kasar untuk satu pengembang.

### M0 — Fondasi dan Stabilisasi (rilis v2.1)
Tujuan: aman dikembangkan dan datanya tidak hilang.

- [ ] Anti-farm XP: cooldown save (mis. maksimal 1 reward per file per N menit), abaikan Clean, reward build hanya sekali per sesi build. **S**
- [ ] Tulis state atomik (`.tmp` lalu rename), backup `.bak` saat file korup, `SchemaVersion` dan migrasi. **M**
- [ ] `TryParseExact` + abstraksi waktu (`IClock`) untuk streak dan decay. **S**
- [ ] Logging error I/O ke `ActivityLog` VS. **S**
- [ ] Proyek `MyCodingPet.Core` (netstandard2.0): pindahkan `PetState`, `PetNames`, logika XP, streak, party, topi. Proyek test xUnit untuk logika itu. **M**
- [ ] Ganti batas enum hardcode dengan `Enum.GetValues` atau konstanta. **S**
- [ ] GitHub Actions: build, test, dan unggah `.vsix` sebagai artefak. **M**
- [ ] README: satu jalur build resmi, tangkapan layar atau GIF, `CHANGELOG.md`. **S**

### M1 — Progres dan Ekonomi (rilis v2.5)
Tujuan: alasan untuk membuka pet setiap hari.

- [ ] Mekanik makan, istirahat, dan elus yang benar-benar memulihkan Hunger, Energy, dan Happiness (cek dulu apa yang sudah ada di ToolWindows). **M**
- [ ] Koin dan toko: topi, tema, dan aksesori dibeli dengan koin selain dibuka lewat level. **L**
- [ ] Quest harian dan mingguan dengan progres tersimpan di state (mis. "5 build sukses beruntun", "2 sesi fokus"). **L**
- [ ] Achievement dan badge, memakai counter yang sudah ada (`TotalSaves`, `TotalBuildsSucceeded`, `CodingStreakDays`). **M**
- [ ] Evolusi pet per rentang level (telur, anak, dewasa, legend) dengan tampilan berbeda. **L**

### M2 — Kesadaran IDE (bagian dari v3.0)
Tujuan: pet terasa tahu apa yang sedang dikerjakan.

- [ ] Event bertipe: `ExceptionThrown(type, handled)`, `TestRunCompleted(passed, failed)`, `GitCommit`, `WarningCountChanged`. **M**
- [ ] Detektif debugger spesifik per jenis exception. **M**
- [ ] Reaksi ke Test Explorer (hijau/merah) dan ke commit atau push. **L**
- [ ] Jumlah warning dan TODO/FIXME memengaruhi suasana pet. **M**
- [ ] Evaluasi migrasi dari event DTE (COM) ke layanan VS modern (`IVsSolutionBuildManager`, `IVsDebugger`, Running Document Table). **M**

### M3 — Pet AI, Teman Debug (bagian dari v3.0)
Tujuan: fitur unggulan, dengan privasi sebagai syarat utama.

- [ ] **Opt-in penuh**, nonaktif secara default. **S**
- [ ] API key milik pengguna disimpan terenkripsi (Windows Credential Manager/DPAPI), bukan di `pet-state.json`. **M**
- [ ] Pemicu hanya manual: klik kanan pet lalu "Jelaskan error ini" atau "Rubber duck". Tidak ada pengiriman otomatis. **M**
- [ ] Pratinjau teks yang akan dikirim sebelum dikirim, dengan opsi menyunting atau membatalkan. **M**
- [ ] Redaksi dasar (string koneksi, token, kunci) sebelum kirim, plus batas ukuran. **M**
- [ ] Kepribadian per pet lewat template prompt. Jawaban tampil di speech bubble atau panel. **M**
- [ ] Tanpa menyimpan kode atau jawaban ke disk, kecuali pengguna memintanya. **S**

### M4 — Skin dan Spesies Berbasis Data (bagian dari v3.0)
Tujuan: menambah pet tanpa kompilasi ulang.

- [ ] Format definisi JSON: nama, palet, sprite, ekspresi, titik tempel topi, kepribadian. **L**
- [ ] Pemuat dari `%LocalAppData%\MyCodingPet\skins\`. **M**
- [ ] **Data saja, tanpa kode.** Skin tidak boleh membawa DLL atau skrip, supaya aman dibagikan. **S**
- [ ] Migrasikan 9 pet bawaan ke format ini sebagai bukti desain (membutuhkan pemecahan `PetSprite.cs`). **XL**

### M5 — Dashboard dan Kesehatan
- [ ] Heatmap harian bergaya GitHub dan ringkasan mingguan. **M**
- [ ] Pengingat 20-20-20 untuk mata, minum, dan peregangan, dengan pet ikut memperagakan. **S**
- [ ] Mode fokus: partikel dan notifikasi pet diredam selama Pomodoro. **S**
- [ ] Pomodoro dengan durasi bisa diatur dan tombol istirahat. **S**
- [ ] Halaman `Tools > Options` untuk interval decay, nilai XP, ukuran pet, dan nama pet. **M**

### M6 — Sosial (opsional, setelah v3.0)
- [ ] Backend kecil untuk leaderboard streak dan level (bisa self-host di VPS). **XL**
- [ ] Kartu pet yang bisa dibagikan, dan pet teman berkunjung. **L**
- [ ] Hanya mengirim statistik agregat, tanpa nama file, nama proyek, atau kode. **S**

---

## 4. Rilis dan Distribusi

- [ ] GitHub Releases dengan `.vsix` dan checksum SHA256 dari workflow CI. **M**
- [ ] Auto-update lewat *private gallery feed* (Atom) di GitHub Pages. **L**
- [ ] Penomoran SemVer, sinkron antara manifest, README, dan `CHANGELOG.md`. **S**
- [ ] Catatan IP tetap berlaku: karakter `Claude`, `Clawd`, `Volty`, dan referensi game pihak ketiga hanya untuk **penggunaan pribadi**. Jika kelak ingin dipublikasikan ke Marketplace, ganti aset bermerek terlebih dahulu. **S**

## 5. Urutan yang Disarankan

1. **M0** (wajib dulu: data aman, ada test dan CI)
2. **M1** (alasan pakai harian)
3. **M2**, lalu **M4**, karena keduanya menuntut pemecahan file monolit
4. **M3** (Pet AI), setelah desain privasi disepakati
5. **M5**, dan **M6** bila ada pengguna lain

## 6. Risiko dan Keputusan Terbuka

| Risiko / pertanyaan | Catatan |
|---|---|
| Performa 60fps saat menambah fitur | Pertahankan prinsip transform-only dan brush ter-freeze. Ukur sebelum dan sesudah tiap milestone |
| Pemecahan file monolit merusak perilaku | Lakukan bertahap, mulai dari M0 dengan test pada logika murni |
| Privasi Pet AI | Opt-in, pratinjau, redaksi, tanpa kirim otomatis. Kode perusahaan tidak boleh terkirim tanpa disengaja |
| Layanan AI mana yang dipakai | Belum diputuskan. Rancang antarmuka `IPetAssistant` agar penyedia mudah diganti |
| Kompatibilitas versi VS baru | Manifest sudah mengizinkan sampai 18.x. Perlu diuji nyata di VS versi terbaru |
| Batas waktu pengembangan | Ini proyek pribadi. M0 + M1 sudah memberi nilai besar bila M2–M6 tertunda |

## 7. Usulan Issue Pertama

Urutan issue yang bisa dibuat langsung dari M0:

1. `fix: anti-farm XP (cooldown save, abaikan Clean)`
2. `fix: tulis state atomik, backup, dan SchemaVersion`
3. `chore: TryParseExact dan IClock untuk streak/decay`
4. `refactor: ekstrak MyCodingPet.Core + proyek test xUnit`
5. `ci: GitHub Actions build + test + artefak vsix`
6. `docs: satu jalur build resmi, screenshot/GIF, CHANGELOG`
