# MyCodingPet Desktop — Roadmap v4.0 ("Living Desktop World")

Dokumen ini menjadi panduan pengembangan besar untuk **MyCodingPet Desktop** (`MyCodingPet.Desktop` + `MyCodingPet.Core`), berfokus penuh pada aplikasi Windows standalone berbasis `.NET 10` (`net10.0-windows`) tanpa ketergantungan pada Visual Studio VSIX.

---

## Visi v4.0
Menjadikan MyCodingPet bukan sekadar pet yang berjalan di taskbar, melainkan **teman desktop yang hidup, ekspresif, sadar konteks PC, dan sangat dapat dikustomisasi**—tetap ringan, hemat CPU, dan bebas gangguan saat fokus.

---

## Fase 1 — Fondasi Modular & "Living Physics" (v4.0-M1) 🚧
**Tujuan:** Memecah file monolit desktop menjadi engine agent yang modular dan menghadirkan animasi panjat tepi layar + melayang turun + kustomisasi glider.

- [x] Pisahkan `DesktopPetAgent` dari `FloatingPetWindow.xaml.cs` ke modul terpisah (`Agents/DesktopPetAgent.cs` + `Agents/DesktopPetAgent.Climbing.cs`).
- [x] **Wall Climb → Top Leap → Parachute Glide:**
  - Panjat sisi kiri & kanan monitor secara otonom saat menyentuh tepi layar, lewat aksi klik kanan (`🧗 Panjat Layar!`), atau dengan *drag & tempel* ke tepi layar.
  - Variasi puncak: berhenti sejenak melihat ke bawah, opsional **Ceiling Crawl** di pinggir atas layar, lalu lompat melayang turun dengan ayunan sinusoidal dan pendaratan *spring squash*.
  - Menghormati `FocusShieldEnabled`, `IsQuietFocus`, `LowPowerMode`, `AutoGhostMode`, dan `ClientAreaAnimation`.
- [x] **Visual Glider & Toko Koin (`PetGliderLayer` & `PetGliderCatalog`):**
  - Mode `Auto` (glider khas per spesies) plus 5 glider yang bisa dibuka/dibeli: `🍃 Parasut Daun`, `☂️ Payung Cozy`, `🎈 Balon Pesta`, `🚀 Mini Jetpack`, dan `🪽 Sayap Bintang`.
- [x] Persistensi skema v7 (`DesktopWallClimbEnabled`, `SelectedGlider`, `PurchasedGliders`, `TotalWallClimbs`, `TotalGlides`) + 2 achievement baru (`sky_climber`, `glide_ace`) + unit test `V40DesktopPhase1Tests`.
- [x] **Window Parkour (Fase 1.5):** Pet memanjat sisi kiri/kanan jendela aktif (Chrome, VS Code, Discord, dll.), seluruh party (1–4 pet) ikut bertengger di titlebar, dan melayang turun halus dengan glider saat jendela ditutup/digeser.
- [x] **Seamless Multi-Monitor Roaming (Fase 1.5):** Pet dapat berjalan melintasi batas antar-monitor bersebelahan secara otomatis pada setup 2+ monitor.

---

## Fase 2 — Desktop Toybox & Interaksi Hidup (v4.0-M2) ✅
**Tujuan:** Menambah mainan dan kejadian mikro interaktif langsung di layar desktop.

- [x] **Laser Pointer (`🔴`):** Mode titik laser mengikuti kursor, seluruh party berlarian & melompat mengejarnya (tekan `Esc` untuk matikan).
- [x] **Snack Drop / Mid-Air Catch (`🍪` / `🐟` / `☕`):** Jatuhkan camilan dari atas layar, pet melompat menangkapnya di udara dengan efek khusus (Kopi = Espresso Zoomies, Ikan = Hati & Mood ekstra, Kukis = +20 Hunger).
- [x] **Properti Taskbar Mini:** **Trampolin mini (`🎪`)** di taskbar (klik untuk pindah posisi) yang melontarkan pet tinggi ke udara lalu melayang turun dengan glider.
- [x] **Edge Peek & Random Cozy Events (`👀` / `🦋`):** Pet sesekali mengintip dari balik tepi layar saat idle, serta kupu-kupu (siang) / kunang-kunang (malam) yang dikejar tatapan & lompatan kecil pet.

---

## Fase 3 — PC & Developer Awareness (v4.0-M3) ✅
**Tujuan:** Pet merespons aktivitas harian di PC tanpa perlu membuka Visual Studio.

- [x] **Music-Reactive Pet (`🎧`):** Deteksi lagu yang sedang diputar di Spotify / YouTube Music / VLC / SoundCloud → pet otomatis memakai `🎧 Headphones`, menampilkan judul singkat, dan *head-bob* santai diiringi not musik.
- [x] **Typing Rhythm / Bongo-Cat Energy (Anti-Keylogger / Privacy-Safe):** Tanpa global keyboard hook & tanpa merekam karakter (hanya delta `GetLastInputInfo` vs kursor), memberi animasi semangat & hadiah *Flow Combo* saat sedang *in the zone*.
- [x] **Standalone Git Watcher (Multi-IDE):** Pantau folder `.git/logs` hingga 8 repositori lokal agar `git commit` & `git push` dari **VS Code, Cursor, Rider, Neovim, atau terminal** tetap dirayakan dengan confetti, XP & koin di Desktop.
- [x] **App-Context Mood (Opt-in):** Menyesuaikan mood fokus/santai untuk IDE & Musik, serta otomatis meredam bubble saat sedang meeting (Teams / Zoom / Google Meet).

---

## Fase 4 — Ekosistem Kustomisasi, Sanctuary Interaktif & AI Companion (v4.0-M4)
**Tujuan:** Memberi alat kreasi yang kaya, ruang 2.5D yang hidup, dan asisten *rubber duck* opsional.

- [ ] **Pixel Skin Studio v2:** Animasi multi-frame (`Idle`, `Walk`, `Climb`, `Glide`), tool *bucket fill / mirror / undo-redo*, **Import PNG → auto pixel-art 16×9**, dan format `.petpack`.
- [ ] **Interactive 2.5D Room & Dynamic Weather:** Siklus warna langit Pagi/Sore/Malam otomatis, visual hujan saat *Soft Rain* aktif, dan interaksi pet langsung dengan dekorasi (`🐠 Akuarium`, `🕯️ Lilin`, `🎸 Gitar`, `🪴 Monstera`).
- [ ] **AI Rubber Duck Pet (Opt-in):** Chat singkat dari bubble pet / baca error dari clipboard (dengan redaksi secret otomatis), mendukung **Ollama lokal** maupun API kustom sesuai kepribadian spesies.
- [ ] **GitHub Releases Auto-Updater:** Pemeriksaan & unduhan versi Desktop terbaru secara otomatis.
