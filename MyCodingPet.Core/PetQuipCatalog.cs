using System;

namespace MyCodingPet.Services
{
    /// <summary>
    /// Per-species personality quips so each pet has a distinct voice while coding.
    /// </summary>
    public static class PetQuipCatalog
    {
        public static string IdleQuip(PetSpecies species, Random rng)
        {
            var pool = species switch
            {
                PetSpecies.ClaudeCode => new[]
                {
                    "Terminal siap! Ada bug yang perlu di-refactor? 👾",
                    "Diff bersih bikin hati tenang~ ⚡",
                    "Jangan lupa jalankan unit test setelah edit ya! 🧪",
                },
                PetSpecies.Ghost => new[]
                {
                    "Booo~ jangan takut, aku cuma hantu penjaga bug! 👻",
                    "Melayang santai sambil cari memory leak~ ✨",
                    "Kode yang bersih bikin aku makin bercahaya! 🌙",
                },
                PetSpecies.Penguin => new[]
                {
                    "Waddle waddle~ tetap adem & santai pas debugging! 🐧",
                    "Es batu dingin + fokus hangat = commit lancar ❄️",
                    "Ayo meluncur selesaikan fitur hari ini! ✨",
                },
                PetSpecies.Shiba => new[]
                {
                    "Woof! Semangat terus ya, kamu pasti bisa! 🐶",
                    "Much clean, very refactor, wow! ✨",
                    "Habis build hijau, lempar bola dong! 🎾",
                },
                PetSpecies.Bot => new[]
                {
                    "Beep boop! CPU & kopi terdeteksi optimal 🤖",
                    "0 warning, 0 error adalah musik favoritku ⚙",
                    "Status memori: siap membantu compile! 🔋",
                },
                PetSpecies.Finny => new[]
                {
                    "Menyelam cari bug kayak di Blue Hole 🤿",
                    "Blub blub~ arus kode hari ini tenang banget 🌊",
                    "Hati-hati null reference di palung terdalam! 🐟",
                },
                PetSpecies.Sprout => new[]
                {
                    "Panen kode bersih hari ini 🌱",
                    "Anginnya sejuk... pelan-pelan aja debug-nya 🍃",
                    "Siram kode dengan refactor kecil tiap hari ✿",
                },
                PetSpecies.Volty => new[]
                {
                    "Energi penuh! Ayo kebut fitur ini ⚡",
                    "Bzzzt! Ada bug? Sini aku setrum! ⚡",
                    "Fokus kayak petir, tapi tetap stretch bahu ya!",
                },
                PetSpecies.Kuro => new[]
                {
                    "Hmph... bukan berarti aku nungguin kamu save ya 🐈",
                    "Kodenya lumayan rapi sih... dikit 🌙",
                    "Kalau ngantuk, Nap dulu sana, aku jagain editor.",
                },
                PetSpecies.Fox => new[]
                {
                    "Lincah kayak rubah! Commit kecil & sering lebih aman 🦊",
                    "Waktunya berburu edge case di kode ini ✨",
                    "Klik panggung buat lempar bola dong! 🎾",
                },
                PetSpecies.Rex => new[]
                {
                    "RAWR~ Mode cyber-dino aktif! Bug siap dilibas 🦖",
                    "Visor LED terkunci ke target refactor berikutnya! ⚡",
                    "Lempar baterai atau cookie ke layar dong! 🔋🍪",
                },
                _ => new[]
                {
                    "Meow~ secangkir teh hangat dulu yuk ☕",
                    "Sudah stretch bahu 10 detik hari ini? 🐱",
                    "Di tab kode kamu bisa drag & lempar aku lho! 🎢",
                },
            };

            return pool[rng.Next(pool.Length)];
        }

        public static string FlowQuip(PetSpecies species, Random rng)
        {
            var pool = species switch
            {
                PetSpecies.ClaudeCode => new[] { "Token speed maksimal! 👾⚡", "Refactor mulus! ✨" },
                PetSpecies.Ghost => new[] { "Spooky fast coding!! 👻✨", "Bug langsung kabur! 🌙" },
                PetSpecies.Penguin => new[] { "Meluncur mulus di atas es! 🐧❄️", "Dingin & presisi! ✨" },
                PetSpecies.Shiba => new[] { "Such speed, very flow! 🐶🚀", "Good boy coding! ✨" },
                PetSpecies.Bot => new[] { "Turbo mode: ENGAGED! 🤖🚀", "Throughput optimal! ⚙" },
                PetSpecies.Finny => new[] { "Menyelam super dalam! 🤿🐟", "Tangkapan bug bersih! 🌊" },
                PetSpecies.Sprout => new[] { "Panen kode bersih! 🌱✨", "Kebun kode mekar! ✿" },
                PetSpecies.Volty => new[] { "Voltase penuh!! ⚡🚀", "Kecepatan cahaya! ⚡" },
                PetSpecies.Kuro => new[] { "Not bad... cepet juga ngetiknya 🐈✨", "Lumayan keren~ 🌙" },
                PetSpecies.Rex => new[] { "ROAR! Turbo cyber-dino! 🦖⚡", "Visor overdrive! ✨" },
                _ => new[] { "On fire! 🔥", "In the zone! ✨", "Mantap jiwa! 🚀" },
            };

            return pool[rng.Next(pool.Length)];
        }

        public static string LowHungerQuip(PetSpecies species) => species switch
        {
            PetSpecies.Bot => "Baterai nutrisi rendah... butuh 🍖 Feed! 🤖",
            PetSpecies.Kuro => "Perutku bunyi... cepat kasih makan 🍖",
            PetSpecies.Finny => "Lapar nih habis menyelam... kasih ikan/🍖 dong 🤿",
            PetSpecies.Penguin => "Kwek~ butuh ikan segar nih! 🐟🐧",
            PetSpecies.Ghost => "Energi arwah menipis... kasih camilan dong 👻🍪",
            PetSpecies.Shiba => "Woof... perut Boba keroncongan nih 🍖🐶",
            PetSpecies.Rex => "Dino lapar! Lempar baterai atau cookie dong 🦖🔋",
            _ => "Perutku bunyi nih... kasih makan dong 🍖",
        };

        public static string LowEnergyQuip(PetSpecies species) => species switch
        {
            PetSpecies.Volty => "Muatan listrik tinggal dikit... butuh 💤 Nap ⚡",
            PetSpecies.Kuro => "Ngantuk berat... aku tidur sebentar ya 💤",
            PetSpecies.Ghost => "Waktunya melayang tidur siang sebentar~ 👻💤",
            PetSpecies.Penguin => "Siripku pegal... istirahat di atas es dulu ya 🐧💤",
            PetSpecies.Rex => "Visor LED mulai redup... butuh 💤 Nap bentar 🦖",
            _ => "Energi menipis... klik 💤 Nap buat isi tenaga yuk!",
        };
    }
}
