# MyCodingPet — Interactive Visual Studio Coding Pet (Per-User VSIX)

Extension Visual Studio 2022 (64-bit) berbentuk **coding pet interaktif** di dalam Tool Window (`View > Other Windows > My Coding Pet`), dirancang khusus dengan `AllUsers="false"` dan `DeployExtension="false"` agar bisa dipasang **secara manual tanpa VSIXInstaller.exe dan tanpa hak Administrator** (Opsi 2).

## Fitur Utama (v2.0.0 — 60fps Spring Physics, Expressive Acting & Unlockable Hats)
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
  - Pilih bebas 1–4 dari 9 pet untuk tampil bersama di tab kode! Klik **`✨ Pilih Party`** di Tool Window (atau **klik kanan** chip spesies, atau menu **`👥 Anggota Party`** saat klik kanan pet di editor).
- **Reaksi Error Merah Live (`🐛 Error: ON`):**
  - Pet otomatis mendeteksi garis merah error (*squiggles*) yang terlihat di editor, melompat ke baris error tersebut dengan ekspresi cemas (`🐛`), lalu bersorak saat semua error beres (`Error beres! Mantap ✨`).
- **Pomodoro Focus Timer (`🍅 Fokus 25m`) & Coding Streak (`🔥`):**
  - Selesaikan sesi fokus 25 menit untuk dapat `+20 XP`, confetti, +5 menit pengingat istirahat, serta catat **daily coding streak** di footer Tool Window (plus pengingat cozy saat ngoding larut malam).
- **Ikon VSIX Pixel-Art & `Clawd` 2-Tone:** paket `.vsix` dilengkapi `icon.png` (`128×128`) bergaya maskot pixel-art Claude Code, dan sprite `👾 Clawd` 2-tone dengan aura glow hangat serta kaki melangkah.
- **3 Tema Panggung Cozy (`🎨 Tema`):** suasana chill terinspirasi **Stardew Valley** & **Dave the Diver** (`🌾 Meadow`, `🌊 Lagoon`, `🌙 Midnight`).
- **Manjat & Lompat di Baris Kode (`🧗 Panjat: ON` / `🪜 Baris: ON`):** setiap baris kode menjadi pijakan interaktif untuk berjalan, memanjat, dan bertengger di samping kursor mengetik (`+1 XP` tiap 4 detik).
- **9 Pilihan Pet (Grid 3×3 di Tool Window):** `🐱 Mochi`, `🦊 Kitsune`, `🤖 Byte`, `✳ Claude`, `👾 Clawd`, `⚡ Volty`, `🐈 Kuro`, `🌱 Sprout`, `🤿 Finny`.
- **Reaksi IDE & Persistensi State:** Save (`+10 XP`), Build Succeeded (`+25 XP`), Build Failed, dan data tersimpan di `%LocalAppData%\MyCodingPet\pet-state.json`.

> **Catatan Merek Dagang & IP:** Karakter `Claude` (starburst) dan `Clawd` (maskot pixel-art) terinspirasi dari Claude / Claude Code (merek dagang milik Anthropic). `Volty` adalah penghormatan orisinal bertema tikus listrik (Pokémon adalah hak milik Nintendo / The Pokémon Company), sedangkan `Sprout`, `Finny`, serta tema `Meadow` / `Lagoon` terinspirasi dari nuansa cozy game seperti Stardew Valley dan Dave the Diver. Build ini ditujukan **hanya untuk penggunaan pribadi** — jangan mempublikasikan ke Visual Studio Marketplace publik dengan branding pihak ketiga.

---

## Cara Build `.vsix`
1. Buka `MyCodingPet.sln` di **Visual Studio 2022** (pastikan workload *Visual Studio extension development* terpasang, atau cukup NuGet restore `Microsoft.VSSDK.BuildTools`).
2. Pilih konfigurasi **Release**, lalu **Build Solution** (`Ctrl+Shift+B`).
3. File hasil build akan muncul di:
   `MyCodingPet\bin\Release\net472\MyCodingPet.vsix`

*(Catatan: `<DeployExtension>false</DeployExtension>` sudah diset agar proses build tidak memicu `VSIXInstaller.exe` / UAC.)*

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
