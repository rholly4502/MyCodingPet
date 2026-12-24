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
- [ ] **Window Parkour (Fase 1.5):** Pet memanjat sisi kiri/kanan jendela aktif (Chrome, VS Code, Discord, dll.), party ikut bertengger di titlebar, dan melayang turun saat jendela ditutup/digeser.
- [ ] **Seamless Multi-Monitor Roaming (Fase 1.5):** Pet dapat berjalan atau melompat melintasi batas antar-monitor secara otomatis pada setup 2+ monitor.

---

## Fase 2 — Desktop Toybox & Interaksi Hidup (v4.0-M2)
**Tujuan:** Menambah mainan dan kejadian mikro interaktif langsung di layar desktop.

- [ ] **Laser Pointer (`🔴`):** Mode titik laser mengikuti kursor, seluruh party berlarian & melompat mengejarnya.
- [ ] **Snack Drop / Mid-Air Catch (`🍪` / `🐟` / `☕`):** Jatuhkan camilan dari atas layar, pet melompat menangkapnya di udara dengan efek buff sementara.
- [ ] **Properti Taskbar Mini:** Kasur tidur kecil, mangkuk makan, dan **trampolin mini** yang melontarkan pet ke atas lalu melayang turun.
- [ ] **Edge Peek & Random Cozy Events:** Pet mengintip dari balik tepi layar saat idle, serta kupu-kupu/kunang-kunang yang sesekali lewat.

---

## Fase 3 — PC & Developer Awareness (v4.0-M3)
**Tujuan:** Pet merespons aktivitas harian di PC tanpa perlu membuka Visual Studio.

- [ ] **Music-Reactive Pet (Windows SMTC):** Deteksi Spotify / YouTube / media aktif lewat `GlobalSystemMediaTransportControlsSessionManager` → pet memakai `🎧 Headphones`, menampilkan judul singkat, dan *head-bob* santai.
- [ ] **Typing Rhythm / Bongo-Cat Energy (Privacy-Safe):** Hanya menghitung ritme/kecepatan ketukan tanpa merekam karakter, memberi animasi semangat & combo saat sedang *in the zone*.
- [ ] **Standalone Git Watcher (Multi-IDE):** Pantau folder `.git/logs` dari satu atau beberapa project lokal agar commit/push di VS Code, Cursor, Rider, atau terminal tetap dirayakan di Desktop.
- [ ] **App-Context Mood (Opt-in):** Menyesuaikan perilaku santai/fokus berdasarkan kategori jendela aktif.

---

## Fase 4 — Ekosistem Kustomisasi, Sanctuary Interaktif & AI Companion (v4.0-M4)
**Tujuan:** Memberi alat kreasi yang kaya, ruang 2.5D yang hidup, dan asisten *rubber duck* opsional.

- [ ] **Pixel Skin Studio v2:** Animasi multi-frame (`Idle`, `Walk`, `Climb`, `Glide`), tool *bucket fill / mirror / undo-redo*, **Import PNG → auto pixel-art 16×9**, dan format `.petpack`.
- [ ] **Interactive 2.5D Room & Dynamic Weather:** Siklus warna langit Pagi/Sore/Malam otomatis, visual hujan saat *Soft Rain* aktif, dan interaksi pet langsung dengan dekorasi (`🐠 Akuarium`, `🕯️ Lilin`, `🎸 Gitar`, `🪴 Monstera`).
- [ ] **AI Rubber Duck Pet (Opt-in):** Chat singkat dari bubble pet / baca error dari clipboard (dengan redaksi secret otomatis), mendukung **Ollama lokal** maupun API kustom sesuai kepribadian spesies.
- [ ] **GitHub Releases Auto-Updater:** Pemeriksaan & unduhan versi Desktop terbaru secara otomatis.
