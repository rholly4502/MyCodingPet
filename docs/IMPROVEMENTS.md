# MyCodingPet — Daftar Improvement & Ide Fitur

Dokumen ini berisi hasil review awal repo (`README.md`, `Services/PetStateService.cs`, `Services/PetStore.cs`). Folder `Adornments`, `ToolWindows`, `Visuals`, `Commands`, dan `Services/PetEventHub.cs` **belum direview**, jadi sebagian poin perlu dicek ulang terhadap kode yang sudah ada sebelum dikerjakan.

Prioritas: **P1** = bug/risiko data, **P2** = kualitas kode, **P3** = fitur baru.

---

## A. Perbaikan Teknis

### A1. State ter-reset diam-diam jika JSON rusak — P1
- **Kondisi sekarang:** `PetStateService.Load()` menelan semua exception lalu mengembalikan `new PetState()`. Jika `pet-state.json` korup, level, XP, dan streak hilang tanpa jejak.
- **Usulan:**
  - Backup file rusak ke `pet-state.json.bak` sebelum di-reset.
  - Tulis state lewat file sementara (`pet-state.json.tmp`) lalu rename, supaya tidak setengah tertulis jika VS crash saat `Save()`.
- **Selesai jika:** file korup tidak menghapus progres tanpa backup.

### A2. Belum ada versi skema state — P1
- **Kondisi sekarang:** setiap fitur baru menambah field di `PetState` tanpa penanda versi.
- **Usulan:** tambah `[DataMember] SchemaVersion` dan method migrasi saat `Load()`.
- **Selesai jika:** state lama (v2.0.0) tetap terbaca setelah field baru ditambahkan.

### A3. Hunger dan Energy belum punya efek yang jelas — P2
- **Kondisi sekarang:** `PetStore` menurunkan Hunger 2 dan Energy 1 tiap 60 detik, Happiness turun jika Hunger < 30. Dari kode yang direview tidak terlihat cara memulihkannya.
- **Usulan:** tambah mekanik memberi makan dan istirahat (tombol atau interaksi klik pet), serta efek visual saat stat rendah.
- **Catatan:** cek dulu apakah sudah ada di `ToolWindows`.

### A4. Batas enum di-hardcode — P2
- **Kondisi sekarang:** `PetHat.Crown`, `PetSpecies.Finny`, dan angka `2` (tema) dipakai sebagai batas di `NextUnlockedHat`, `CountUnlockedHats`, `GetActiveParty`, `TogglePartyMember`, dan `ClampStats`.
- **Usulan:** pakai `Enum.GetValues` atau konstanta `MaxValue` per enum, sehingga menambah topi, spesies, atau tema baru tidak perlu mengubah banyak tempat.

### A5. Decay hanya jalan saat VS terbuka — P2
- **Usulan:** simpan timestamp aktif terakhir, hitung decay saat VS dibuka kembali dengan batas minimum (mis. Hunger tidak turun di bawah 20) agar tidak terasa menghukum.

### A6. Error I/O ditelan total — P2
- **Kondisi sekarang:** `catch { }` di `Save()` dan `Load()` menyembunyikan semua kegagalan.
- **Usulan:** log ke `ActivityLog` Visual Studio atau file log kecil di `%LocalAppData%\MyCodingPet\`, tetap tanpa mengganggu UI.

### A7. Belum ada unit test — P2
- **Usulan:** proyek test (xUnit) untuk logika murni di `PetState`: `AddXp` (naik level berantai), `TouchDailyStreak` (hari sama, hari berikutnya, bolos), `TogglePartyMember`, `GetActiveParty`, `IsHatUnlocked`, dan `ClampStats`.
- **Catatan:** perlu memisahkan `DateTime.Now` lewat parameter atau abstraksi waktu agar streak bisa dites.

### A8. Target Visual Studio — P3
- Cek `InstallationTarget` di `source.extension.vsixmanifest`, pertimbangkan dukungan versi VS yang lebih baru.

---

## B. Ide Fitur Baru

### B1. Achievement dan badge — P3
Counter yang sudah ada: `TotalSaves`, `TotalBuildsSucceeded`, `TotalBuildsFailed`, `ConsecutiveBuildFails`, `CodingStreakDays`. Contoh: "100 Save", "10 build sukses beruntun", "Streak 30 hari", "Ngoding lewat tengah malam".

### B2. Reaksi ke event IDE tambahan — P3
- Hasil Test Explorer (hijau/merah).
- Git commit dan push.
- Debugging selesai tanpa exception.
- NuGet restore selesai.

### B3. Interaksi dan mini-game — P3
Beri makan, elus, lempar bola. Sekaligus memberi fungsi pada Hunger dan Happiness (lihat A3).

### B4. Topi dan aksesori tambahan — P3
Topi musiman atau bertema, dan aksesori yang terbuka dari achievement (B1).

### B5. Halaman Options (`Tools > Options`) — P3
Interval decay, nilai XP per aksi, ukuran pet, dan nama pet kustom. Saat ini kontrol dominan lewat tombol di Tool Window.

### B6. Statistik harian/mingguan — P3
Ringkasan jumlah save, build, dan sesi fokus di footer Tool Window.

### B7. Pomodoro yang bisa diatur — P3
Pilihan durasi (15/25/50 menit) dan tombol istirahat.

---

## C. Dokumentasi

- Tambah screenshot atau GIF di `README.md`.
- Tambah `CHANGELOG.md`.
- Tambah catatan versi VS yang sudah diuji.

---

## Urutan Pengerjaan yang Disarankan

1. A1 + A2 (keamanan data state)
2. A7 (unit test) sebagai jaring pengaman
3. A4 + A6 (rapikan kode)
4. A3 + B3 (mekanik Hunger/Energy)
5. B1 (achievement), lalu B2, B5, B6, B7
