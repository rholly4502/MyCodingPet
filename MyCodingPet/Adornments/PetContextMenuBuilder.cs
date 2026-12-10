using System;
using System.Windows.Controls;
using MyCodingPet.Services;

namespace MyCodingPet.Adornments
{
    /// <summary>
    /// Builds the interactive right-click ContextMenu for editor pets, including coin-shop hat purchasing,
    /// party selection, Focus Shield, Auto-Ghost, editor size (S/M/L), and cozy SFX toggles.
    /// </summary>
    internal static class PetContextMenuBuilder
    {
        public static ContextMenu Build(
            Action onFeed,
            Action onDance,
            Action onTrick,
            Action onToggleSleep,
            Action<string> showBubble)
        {
            var menu = new ContextMenu();

            var feedItem = new MenuItem { Header = "🍖 Kasih Makan (+25 Hunger)" };
            feedItem.Click += (_, _) => onFeed();

            var danceItem = new MenuItem { Header = "💃 Dance!" };
            danceItem.Click += (_, _) => onDance();

            var trickItem = new MenuItem { Header = "✨ Lakukan Trik" };
            trickItem.Click += (_, _) => onTrick();

            var hatMenu = new MenuItem { Header = "🎩 Topi & Toko Aksesoris" };
            hatMenu.SubmenuOpened += (_, _) => PopulateHatMenu(hatMenu, showBubble);
            PopulateHatMenu(hatMenu, showBubble);

            var switchMenu = new MenuItem { Header = "🔄 Ganti Pet Utama" };
            foreach (var sp in PetNames.SpeciesList)
            {
                switchMenu.Items.Add(CreateSpeciesMenuItem(sp));
            }

            var partyMenu = new MenuItem { Header = "👥 Anggota Party (maks 4)" };
            partyMenu.SubmenuOpened += (_, _) => PopulatePartyMenu(partyMenu);
            PopulatePartyMenu(partyMenu);

            var shieldToggle = new MenuItem { Header = "🛡 Toggle Fokus Tenang (Shield)" };
            shieldToggle.Click += (_, _) =>
            {
                PetStore.Mutate(s => s.FocusShieldEnabled = !s.FocusShieldEnabled);
                if (!PetStore.State.FocusShieldEnabled)
                {
                    showBubble("Fokus Tenang: OFF ✨");
                }
            };

            var ghostToggle = new MenuItem { Header = "👻 Toggle Auto-Ghost Mode" };
            ghostToggle.Click += (_, _) =>
            {
                PetStore.Mutate(s => s.AutoGhostMode = !s.AutoGhostMode);
                showBubble(PetStore.State.AutoGhostMode ? "Auto-Ghost: ON 👻" : "Auto-Ghost: OFF");
            };

            var sizeMenu = new MenuItem { Header = "📐 Ukuran Pet Editor (S / M / L)" };
            foreach (EditorPetSize sz in Enum.GetValues(typeof(EditorPetSize)))
            {
                var size = sz;
                var item = new MenuItem
                {
                    Header = $"Ukuran {PetNames.EditorSizeLabel(size)}",
                    IsCheckable = true,
                    IsChecked = PetStore.State.EditorSize == (int)size,
                };
                item.Click += (_, _) => PetStore.Mutate(s => s.EditorSize = (int)size);
                sizeMenu.Items.Add(item);
            }
            sizeMenu.SubmenuOpened += (_, _) =>
            {
                for (var i = 0; i < sizeMenu.Items.Count; i++)
                {
                    if (sizeMenu.Items[i] is MenuItem mi)
                    {
                        mi.IsChecked = PetStore.State.EditorSize == i;
                    }
                }
            };

            var soundToggle = new MenuItem { Header = "🔊 Toggle Suara Cozy" };
            soundToggle.Click += (_, _) =>
            {
                PetStore.Mutate(s => s.SoundEffectsEnabled = !s.SoundEffectsEnabled);
                if (PetStore.State.SoundEffectsEnabled) PetSoundService.PlayPat();
                showBubble(PetStore.State.SoundEffectsEnabled ? "Suara Cozy: ON 🔊" : "Suara Cozy: OFF 🔇");
            };

            var climbToggle = new MenuItem { Header = "🧗 Toggle Panjat Kode" };
            climbToggle.Click += (_, _) =>
            {
                PetStore.Mutate(s => s.ClimbCode = !s.ClimbCode);
                showBubble(PetStore.State.ClimbCode ? "Panjat Kode: ON 🧗" : "Panjat Kode: OFF");
            };

            var perchToggle = new MenuItem { Header = "🪜 Toggle Lompat ke Baris" };
            perchToggle.Click += (_, _) =>
            {
                PetStore.Mutate(s => s.PerchOnCaretLine = !s.PerchOnCaretLine);
                showBubble(PetStore.State.PerchOnCaretLine ? "Lompat ke Baris: ON 🪜" : "Lompat ke Baris: OFF");
            };

            var errorToggle = new MenuItem { Header = "🐛 Toggle Deteksi Error" };
            errorToggle.Click += (_, _) =>
            {
                PetStore.Mutate(s => s.ReactToErrors = !s.ReactToErrors);
                showBubble(PetStore.State.ReactToErrors ? "Deteksi Error: ON 🐛" : "Deteksi Error: OFF");
            };

            var lowPowerToggle = new MenuItem { Header = "⚡ Toggle Mode Ringan" };
            lowPowerToggle.Click += (_, _) =>
            {
                PetStore.Mutate(s => s.LowPowerMode = !s.LowPowerMode);
                showBubble(PetStore.State.LowPowerMode ? "Mode Ringan: ON ⚡" : "Mode 60fps: ON ✨");
            };

            var sleepToggle = new MenuItem { Header = "💤 Tidur / Bangun" };
            sleepToggle.Click += (_, _) => onToggleSleep();

            var themeMenuItem = new MenuItem { Header = "🎨 Ganti Tema Cozy" };
            themeMenuItem.Click += (_, _) =>
            {
                PetStore.Mutate(s => s.Theme = (s.Theme + 1) % 3);
                showBubble($"Tema: {PetNames.ThemeLabel((CozyTheme)PetStore.State.Theme)}");
            };

            var hideItem = new MenuItem { Header = "🙈 Sembunyikan di Editor" };
            hideItem.Click += (_, _) => PetStore.Mutate(s => s.EditorOverlayEnabled = false);

            var powerOffItem = new MenuItem { Header = "⏻ Matikan MyCodingPet" };
            powerOffItem.Click += (_, _) => PetStore.ToggleEnabled();

            menu.Items.Add(feedItem);
            menu.Items.Add(danceItem);
            menu.Items.Add(trickItem);
            menu.Items.Add(new Separator());
            menu.Items.Add(hatMenu);
            menu.Items.Add(switchMenu);
            menu.Items.Add(partyMenu);
            menu.Items.Add(themeMenuItem);
            menu.Items.Add(sizeMenu);
            menu.Items.Add(new Separator());
            menu.Items.Add(shieldToggle);
            menu.Items.Add(ghostToggle);
            menu.Items.Add(soundToggle);
            menu.Items.Add(climbToggle);
            menu.Items.Add(perchToggle);
            menu.Items.Add(errorToggle);
            menu.Items.Add(lowPowerToggle);
            menu.Items.Add(sleepToggle);
            menu.Items.Add(hideItem);
            menu.Items.Add(powerOffItem);
            return menu;
        }

        private static void PopulateHatMenu(MenuItem hatMenu, Action<string> showBubble)
        {
            hatMenu.Items.Clear();
            var state = PetStore.State;
            var current = (PetHat)state.SelectedHat;

            var coinsHeader = new MenuItem
            {
                Header = $"🪙 Koin Kamu: {state.Coins}",
                IsEnabled = false,
            };
            hatMenu.Items.Add(coinsHeader);
            hatMenu.Items.Add(new Separator());

            foreach (var hat in PetNames.HatList)
            {
                var h = hat;
                var unlocked = PetNames.IsHatUnlocked(h, state);
                var label = PetNames.HatLabel(h);
                var price = PetNames.HatPriceCoins(h);

                if (unlocked)
                {
                    var item = new MenuItem
                    {
                        Header = label,
                        IsCheckable = true,
                        IsChecked = h == current,
                    };
                    item.Click += (_, _) =>
                    {
                        PetStore.Mutate(s => s.SelectedHat = (int)h);
                        showBubble(h == PetHat.None ? "Topi dilepas ✨" : $"Pakai {label}!");
                    };
                    hatMenu.Items.Add(item);
                }
                else
                {
                    var canAfford = price > 0 && state.Coins >= price;
                    var item = new MenuItem
                    {
                        Header = canAfford
                            ? $"🛒 Beli {label} ({price} 🪙)"
                            : $"🔒 {label} ({PetNames.HatUnlockHint(h)} / {price} 🪙)",
                        IsEnabled = canAfford,
                    };
                    item.Click += (_, _) =>
                    {
                        var bought = false;
                        PetStore.Mutate(s => bought = PetNames.TryBuyHat(h, s));
                        if (bought)
                        {
                            PetSoundService.PlayCoin();
                            showBubble($"Terbeli & dipakai: {label}! 🎉");
                        }
                    };
                    hatMenu.Items.Add(item);
                }
            }
        }

        private static void PopulatePartyMenu(MenuItem partyMenu)
        {
            partyMenu.Items.Clear();
            var leader = (PetSpecies)PetStore.State.Species;
            var active = PetStore.State.GetActiveParty();

            foreach (var sp in PetNames.SpeciesList)
            {
                var species = sp;
                var isLeader = species == leader;
                var isChecked = active.Contains(species);
                var name = PetNames.DefaultName(species);
                var item = new MenuItem
                {
                    Header = isLeader ? $"{PetNames.Emoji(species)} {name} (Utama)" : $"{PetNames.Emoji(species)} {name}",
                    IsCheckable = true,
                    IsChecked = isChecked,
                    IsEnabled = !isLeader,
                };
                item.Click += (_, _) => PetStore.Mutate(s => s.TogglePartyMember(species));
                partyMenu.Items.Add(item);
            }

            partyMenu.Items.Add(new Separator());
            var resetItem = new MenuItem { Header = "🔄 Reset ke Default Party" };
            resetItem.Click += (_, _) => PetStore.Mutate(s => s.PartyMembers = null);
            partyMenu.Items.Add(resetItem);
        }

        private static MenuItem CreateSpeciesMenuItem(PetSpecies species)
        {
            var name = PetNames.DefaultName(species);
            var item = new MenuItem { Header = $"{PetNames.Emoji(species)} {name}" };
            item.Click += (_, _) =>
            {
                PetStore.Mutate(s =>
                {
                    s.Species = (int)species;
                    if (!s.CustomNameSet)
                    {
                        s.Name = name;
                    }
                });
            };
            return item;
        }
    }
}
