# MyCodingPet — Interactive Visual Studio Coding Pet (Per-User VSIX)

Extension Visual Studio 2022 (64-bit) berbentuk **coding pet interaktif** di dalam Tool Window (`View > Other Windows > My Coding Pet`), dirancang khusus dengan `AllUsers="false"` dan `DeployExtension="false"` agar bisa dipasang **secara manual tanpa VSIXInstaller.exe dan tanpa hak Administrator** (Opsi 2).

## Fitur Utama (v4.2.0 — Cyber-Dino Rexy, Trophy Showcase, Task Queue & Desktop Installer)
- **Pet Ke-12 `🦖 Rexy` (Desktop & VSIX, Grid 3×4 Lengkap):** Cyber-Dino kuning-emas dengan visor VR LED ekspresif (`✕ ✕`, `^ ^`, `♥ ♥`, `> <`, `? ?`, `! !`), mohawk & duri punggung *follow-through*, glider `MiniJetpack`, quirk `RexVisorOverdrive`, dan Night Glow.
- **Trophy & Wardrobe Showcase (`🏆 Showcase`):** Galeri interaktif 27 achievement, 10 topi/aksesori, dan 5 dekorasi ruangan langsung dari Focus Studio, menu pet, atau System Tray.
- **Focus Task Queue, Box Breathing & Auto Long Break:** Daftar hingga 5 task fokus harian (terintegrasi ke ringkasan standup), ritual `🌬 Napas 1m`, serta *Auto Long Break* tiap 4 sesi fokus.
- **Installer Per-User Desktop:** Jalankan `scripts\install-desktop.ps1` untuk install `MyCodingPet.Desktop.exe` ke `%LocalAppData%\MyCodingPet\app\` beserta shortcut Start Menu & Desktop tanpa Admin.
- **v4.1.0 — Pet Personalities, Toybox v2, Dual Ambience & Desk Assistant:**
- **Kepribadian Unik & Aksi Party 2–6 Pet (Baru di v4.1.0):**
  - *Signature quirk* per spesies: **Pebble** (*belly slide*), **Boo** (*ghost phase*), **Mochi/Kuro** (*cat loaf*), **Boba** (*happy spin*), **Volty** (*static dash*), **Byte** (*OLED focus*), **Sprout** (*bloom*), **Clawd** (*debug pulse*), **Finny** (*bubble blow*), **Kitsune** (*sneaky hop*).
  - **Conga Parade (`🚂`)**, **Nap Huddle** saat malam, dan **Piggyback Pet Stack** antar anggota party.
- **Kostum Per-Pet, 4 Topi Baru & Toybox v2 (Baru di v4.1.0):**
  - Setiap pet di party bisa memakai **topi & glider masing-masing** lewat menu **`🎽 Kostum Per-Pet (Party)`**!
  - 4 aksesori baru: `🧢 Beanie`, `🌸 Flower`, `🤓 Pixel Glasses`, `🧣 Winter Scarf`.
  - **📦 Kardus Cozy** (pet lompat masuk & ngintip!) dan **🫧 Gelembung Sabun Interaktif** (klik untuk pecahkan `+2 XP, +1 🪙`).
- **Cozy Desk Assistant, Dual Ambience & Night Glow (Baru di v4.1.0):**
  - **Floating Quick Bar (`Ctrl+Alt+Shift+K` / klik tengah pet):** kontrol instan snack, laser, panjat, bubble, parade, fokus, AI Duck & preset mode.
  - **Preset 1-Klik:** `🎯 Deep Work`, `🎉 Playtime (Party 6)`, dan `🔋 Ultra-Light`.
  - **Dual Ambience Mixer:** gabung 2 suara sekaligus (mis. `Soft Rain` + `Cozy Fireplace`) dengan volume terpisah.
  - **Sticky Reminder (`⏰`)**, **Night Glow (`🌙`)** untuk `Boo`/`Volty`/`Byte`, dan **Opt-in System Vitals (`💻`)** offline Win32 (reaksi saat CPU > 85%).
- **Desktop v4.0 "Living Desktop World" (`MyCodingPet.Desktop`):**
  - **Wall Climb, Ceiling Crawl & Parachute Glide:** Pet memanjat tepi monitor kiri/kanan, merayap di atas layar, lalu meluncur turun dengan parasut / leaf glider / jetpack (bisa diaktifkan langsung dari menu klik kanan atau **System Tray** `🧗 Panjat & Melayang!`).
  - **Window Parkour, Multi-Monitor & Toybox:** Melompat & duduk di atas titlebar jendela aktif, roaming antar-monitor, **Laser Pointer (`🔴`)**, **Snack Drop** (tangkap ikan/kukis/kopi di udara + *Espresso Zoomies*), **Trampoline** dengan efek pantul & suara SFX *boing/catch* dari *pre-loaded audio pool*, **Interactive Edge Peek**, jejak kaki *zoomies*, dan *contagious late-night yawn*.
  - **Cuaca Desktop Opt-In (Default `OFF`, 0 Koneksi):** Mode offline preset (`Ikut Ambience`, `Hujan`, `Salju`, `Sakura`, `Daun Gugur`) atau **Kota Live** via Open-Meteo untuk 12 kota kurasi (tanpa GPS/IP geolocation, cache 30 menit, *instant badge refresh* di dashboard & submenu di **System Tray**).
  - **Privacy-Safe Awareness & Git Watcher:** *Music-Reactive Pet*, ritme mengetik berbasis `GetLastInputInfo` + `GetCursorPos` (tanpa keylogger hook), mood adaptif per aplikasi aktif, dan *multi-IDE Git watcher* mandiri di thread background (`O(1)` `hWnd` cache).
  - **Pixel Skin Studio v2 (`🎨`) & Interactive 2.5D Room:** Editor multi-frame (`Idle`/`Walk`/`Glide`) lengkap dengan **Onion Skin**, *bucket fill*, simetri X, *flip*, undo/redo, impor PNG, ekspor/impor `.petpack`, preview hemat CPU (~30 FPS cap), dan langit dinamis (`Dawn`/`Day`/`Sunset`/`Night`).
  - **AI Rubber Duck Opt-In (`🦆`):** Chat multi-turn (menyimpan 6 pesan terakhir yang sudah disamarkan) dengan Ollama lokal / LM Studio / endpoint OpenAI-compatible dan **redaksi otomatis secret/token/password (`SecretRedactor`)** sebelum permintaan dikirim.
  - **Adaptive FPS & Zero-GC Particle Pool:** Throttle FPS adaptif (`60/30/25/~7` + *battery saver*), cache matriks DPI, pool partikel 64-slot bebas GC, serta **GitHub Releases Update Checker** on-demand.
- **Standalone Windows Desktop App (`MyCodingPet.Desktop`, v3.2.0):**
  - Overlay transparan *always-on-top* di taskbar Windows dengan dukungan **Multi-Monitor**, **Desktop Window-Perching**, **Taskbar Ball-Toss (`🎾`)**, **Auto-Hide saat Fullscreen/Presentasi**, **Global Hotkeys (`Ctrl+Alt+Shift+F/P/G`)**, **Run at Startup**, dan **Smart Single-Instance** (langsung memunculkan Focus Studio tanpa popup).
  - **Procedural Focus Ambience Mixer:** 4 soundscape tanpa NuGet (`Brown Noise`, `Soft Rain`, `Cozy Fireplace`, `Soft Lo-Fi Hum`) dengan **Volume Slider** & adaptive fade saat Break.
  - **Live Focus Sync VSIX ↔ Desktop (`focus-live.json`):** Sesi Fokus yang dimulai di Desktop otomatis tampil di Status Bar & Editor Visual Studio (dan sebaliknya), plus **Privacy-Safe Idle Auto-Pause** (`GetLastInputInfo`).
  - **Toko Dekorasi Panggung 2.5D (`🪴`), Target Fokus Harian & Copy Ringkasan Standup (`📋`):** Beli/pajang hingga 3 dekorasi (`Monstera`, `Buku`, `Lilin`, `Akuarium`, `Gitar`), pantau log 5 sesi terakhir, dan salin ringkasan harian untuk standup.
- **Focus Pet Complete Edition (v3.1.0):**
  - **Focus Hero Card & 3-Plane 2.5D Parallax Stage:** Panggung pet dengan 3 layer kedalaman vector (`z-far` sky/atmosfer, `z-mid` horizon + lampu meja fokus / cangkir kopi, `z-near` foreground), circular progress ring murni WPF, angka *tabular* anti-jitter, segmented preset `15m | 25m | 50m`, dan label niat sesi (*"Lagi ngerjain apa?"*).
  - **Package-Level 5-State Engine (`Idle` / `Focusing` / `Paused` / `Overtime` / `Break`):** Timer tetap jalan saat pindah tab ke `Solution Explorer`, mendukung **Pause/Resume**, **`+5m` Flow Extension**, **Soft Overtime** (tidak memotong flow debugging secara paksa), **Zero-Guilt partial credit** (`>= 5m`), dan **Auto-Pause saat Windows Lock/Sleep**.
  - **Editor Overlay & VS Status Bar:** Pill timer non-flipped khusus leader pet (`🍅 mm:ss` / `✨ +mm:ss` / `☕ mm:ss`), mode tenang *body-doubling*, submenu klik kanan **`🍅 Focus Pet`**, indikator sopan di Status Bar Visual Studio, ritual micro-break (`👀 Mata 20s` / `💧 Minum` / `🤸 Regang`), Focus Streak, dan 4 achievement fokus baru (total 14).
- **Kesadaran IDE, TFS/TFVC & Git (v3.0.0):**
  - **TFS/TFVC Check-in & Git Commit/Push:** Pet otomatis bersorak & memberi XP/koin saat TFS check-in, Git commit, atau push (termasuk TFS Git / Azure DevOps) lewat Output Pane & `.git/logs`.
  - **Exception Detective & Test Explorer:** Mode detektif spesifik per jenis exception (`NullReference`, `Timeout`, `SqlException`, dll.), reaksi hasil Test Explorer, dan pengingat warning/TODO.
  - **Custom 16×9 Pixel Skins & Dashboard Kesehatan:** Muat skin JSON dari `%LocalAppData%\MyCodingPet\skins\`, pantau heatmap 28 hari, pengingat mata 20-20-20, preset Pomodoro (`15/25/50m`), dan `Tools > Options > My Coding Pet`.
- **Ekonomi Koin (`🪙`), Quest Harian, Achievement & Evolusi (Baru di v2.5.0):**
  - Dapatkan koin dari aktivitas coding & interaksi pet, selesaikan 3 Quest Harian, buka 8 Achievement, dan beli topi di toko mini.
  - **Visual Tier Evolution:** `🥚 Baby` → `🐾 Dewasa` → `✨ Star` (sparkle aura) → `👑 Legend` (golden halo).
- **Kenyamanan Editor & Personalisasi (Baru di v2.5.0):**
  - **Auto-Ghost (`👻`)** memudar otomatis saat kursor/ketikan mendekat (+ tahan `Alt` untuk *click-through*), **Mode Fokus Tenang (`🛡`)**, **Ukuran Pet (`S/M/L`)**, **Rename Pet Kustom (`✏`)**, **Quip Khas Per-Spesies**, **Cozy SFX Opsional (`🔊`)**, dan **Export/Import Save JSON**.
- **Fondasi Aman, Anti-Farm XP & Teruji (Baru di v2.1.0):**
  - *Atomic Save & Backup:* state disimpan lewat `.tmp` → replace, file korup otomatis di-backup ke `.bak`, lengkap dengan `SchemaVersion` migrasi dan logging ke `ActivityLog` VS.
  - *Anti-Farm XP (`XpRewardGuard`):* cooldown save per-file (`90s`) & global (`15s`), mengabaikan `Clean`, dan maksimal 1 reward per sesi build.
  - *Unit Test & CI:* logika domain dipisah ke `MyCodingPet.Core` (`net472;net10.0`) dengan test xUnit di `MyCodingPet.Tests` dan workflow GitHub Actions.
- **60fps VSync & Zero-Layout Thrashing:**
  - Loop animasi memakai `CompositionTarget.Rendering` (VSync 60fps) dengan *adaptive throttling* ke ~25fps di **Mode Ringan (`⚡ Ringan: ON`)**, ~6fps saat tidur tanpa partikel, dan `0` render hook saat dimatikan (`⏻ OFF`).
  - Seluruh pergerakan pet, speech bubble, dan partikel memakai `TranslateTransform` / `ScaleTransform` / `RotateTransform` tanpa `Canvas.SetLeft/Top` per-frame dan seluruh brush di-*freeze* agar bebas *layout thrashing* dan minim GC.
- **Animasi Kartun Ekspresif (terinspirasi `ClaudeAnimationBase`):**
  - *Spring physics* (`Spring1D`) untuk *squash & stretch*, kemiringan badan, pantulan pendaratan (*overshoot*), *anticipation crouch* sebelum melompat, serta *follow-through* pada telinga, antena, snorkel, ekor, daun, dan topi.
  - *Eyes lead the action:* tatapan mata mengikuti kursor mouse, arah lompatan, bola tenis, dan baris error merah secara halus, disertai transisi ekspresi (*squint + pop*) dan *volume-preserving breathing*.
  - *Anti-twinning* & 4 gaya dance (*Bounce Groove*, *Side Shuffle*, *Spin & Hop*, *Happy Wiggle*) + 3 interaksi sosial saat pet bertemu (*Heart Greet*, *High-Five Jump*, *Tag Chase*).
  - **20 Ekspresi** termasuk `Thinking`, `Idea` (`💡`), `Proud`, `Surprised`, `Furious` (`💢` + uap saat build gagal beruntun), `Relieved`, `Cool`, dan `Shy`, serta rig ekspresif `👾 Clawd` dengan alis & mulut pixel.
- **Topi & Aksesoris Unlockable (`🎩 Topi`):**
  - Buka 6 topi/aksesoris dari progres **Level & Coding Streak**: `🎧 Headphones` (Lv 1), `🎀 Ribbon` (Lv 2), `😎 Shades` (Lv 3), `🕵️ Detective` (Lv 4), `🧙 Wizard` (Lv 5), dan `👑 Crown` (Lv 7 atau Streak 7 hari).
- **Mode Detektif Debugger (`DebuggerEvents`):**
  - Saat kena **Breakpoint** (*Break Mode*), pet otomatis memakai topi detektif & ikon `🔍`, lalu bersorak lega saat eksekusi dilanjutkan.
- **Tombol Master `⏻ ON/OFF` Tanpa Disable Extension:**
  - Matikan atau nyalakan ulang seluruh animasi, overlay editor, partikel, dan reaksi IDE langsung dari tombol **`⏻ ON/OFF`** di header Tool Window, menu Visual Studio **`View > Other Windows > Toggle My Coding Pet (ON/OFF)`**, atau menu klik kanan pet di editor.
- **Custom Party Picker (`✨ Pilih Party` & Klik Kanan):**
  - Pilih bebas 1–6 dari 11 pet untuk tampil bersama di Desktop maupun tab kode! Klik **`✨ Pilih Party`** di Tool Window (atau **klik kanan** chip spesies, atau menu **`👥 Anggota Party`** saat klik kanan pet).
- **Reaksi Error Merah Live (`🐛 Error: ON`):**
  - Pet otomatis mendeteksi garis merah error (*squiggles*) yang terlihat di editor, melompat ke baris error tersebut dengan ekspresi cemas (`🐛`), lalu bersorak saat semua error beres (`Error beres! Mantap ✨`).
- **Pomodoro Focus Timer (`🍅 Fokus 25m`) & Coding Streak (`🔥`):**
  - Selesaikan sesi fokus 25 menit untuk dapat `+20 XP`, confetti, +5 menit pengingat istirahat, serta catat **daily coding streak** di footer Tool Window (plus pengingat cozy saat ngoding larut malam).
- **Ikon VSIX Pixel-Art & `Clawd` 2-Tone:** paket `.vsix` dilengkapi `icon.png` (`128×128`) bergaya maskot pixel-art Claude Code, dan sprite `👾 Clawd` 2-tone dengan aura glow hangat serta kaki melangkah.
- **3 Tema Panggung Cozy (`🎨 Tema`):** suasana chill terinspirasi **Stardew Valley** & **Dave the Diver** (`🌾 Meadow`, `🌊 Lagoon`, `🌙 Midnight`).
- **Manjat & Lompat di Baris Kode (`🧗 Panjat: ON` / `🪜 Baris: ON`):** setiap baris kode menjadi pijakan interaktif untuk berjalan, memanjat, dan bertengger di samping kursor mengetik (`+1 XP` tiap 4 detik).
- **11 Pilihan Pet Chibi 2.5D:** `🐱 Mochi`, `🦊 Kitsune`, `🤖 Byte`, `👾 Clawd`, `⚡ Volty`, `🐈 Kuro`, `🌱 Sprout`, `🤿 Finny`, `👻 Boo`, `🐧 Pebble`, `🐕 Boba`.
- **Reaksi IDE & Persistensi State:** Save (`+10 XP`), Build Succeeded (`+25 XP`), Build Failed, dan data tersimpan di `%LocalAppData%\MyCodingPet\pet-state.json`.

> **Catatan Merek Dagang & IP:** Karakter `Clawd` (maskot pixel-art) terinspirasi dari Claude Code (merek dagang milik Anthropic). `Volty` adalah penghormatan orisinal bertema tikus listrik (Pokémon adalah hak milik Nintendo / The Pokémon Company), sedangkan `Sprout`, `Finny`, serta tema `Meadow` / `Lagoon` terinspirasi dari nuansa cozy game seperti Stardew Valley dan Dave the Diver. Build ini ditujukan **hanya untuk penggunaan pribadi** — jangan mempublikasikan ke Visual Studio Marketplace publik dengan branding pihak ketiga.

---

## Cara Build `.vsix` (Jalur Resmi)
Gunakan script CLI resmi agar seluruh aset (`MyCodingPet.dll`, `MyCodingPet.Core.dll`, `MyCodingPet.pkgdef`, `icon.png`, `manifest.json`, `catalog.json`) terkemas lengkap:
```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\build-vsix.ps1
```
Output Release akan tersimpan di `release\MyCodingPet.vsix`.

Untuk menjalankan unit test:
```powershell
dotnet test .\MyCodingPet.Tests\MyCodingPet.Tests.csproj -c Release
```

*(Catatan: `<DeployExtension>false</DeployExtension>` sudah diset agar proses build tidak memicu `VSIXInstaller.exe` / UAC. Target manifest `[17.0,19.0)` `amd64`, telah diuji di Visual Studio 2022 17.x.)*

---

## Cara Pasang Manual Tanpa Admin (Opsi 2)

### Cara Cepat (Otomatis via PowerShell biasa — bukan Admin)
1. Tutup semua jendela Visual Studio.
2. Jalankan dari PowerShell biasa:
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\scripts\install-manual.ps1
   ```
3. Script akan otomatis:
   - Mengekstrak `MyCodingPet.vsix` ke `%LocalAppData%\Microsoft\VisualStudio\<versi_id>\Extensions\MyCodingPet\`
   - Memverifikasi `extension.vsixmanifest` berada langsung di root folder
   - Menjalankan `devenv.exe /updateconfiguration` tanpa Admin

### Cara Manual Step-by-Step
1. Ubah ekstensi `MyCodingPet.vsix` menjadi `MyCodingPet.zip`.
2. Buka `%LocalAppData%\Microsoft\VisualStudio\<versi_id>\Extensions\` (contoh `17.0_xxxxxxxx`, bukan yang berakhiran `Exp`).
3. Ekstrak isi zip ke folder baru `MyCodingPet\` (pastikan `extension.vsixmanifest` ada langsung di dalam `Extensions\MyCodingPet\`).
4. Tutup Visual Studio, lalu jalankan di Command Prompt biasa:
   ```cmd
   "C:\Program Files\Microsoft Visual Studio\2022\Professional\Common7\IDE\devenv.exe" /updateconfiguration
   ```
   *(Sesuaikan edisi: Community / Professional / Enterprise.)*
5. Buka Visual Studio → cek **Extensions > Manage Extensions > Installed** → buka pet dari **View > Other Windows > My Coding Pet**.
