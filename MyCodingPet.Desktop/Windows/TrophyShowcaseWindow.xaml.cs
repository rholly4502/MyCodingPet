using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MyCodingPet.Desktop.Services;
using MyCodingPet.Services;

namespace MyCodingPet.Desktop.Windows
{
    public partial class TrophyShowcaseWindow : Window
    {
        public TrophyShowcaseWindow()
        {
            InitializeComponent();
            DesktopPetStore.Changed += OnStoreChanged;
            Closed += (_, _) => DesktopPetStore.Changed -= OnStoreChanged;
            Render();
        }

        private void OnStoreChanged(object? sender, EventArgs e)
        {
            Render();
        }

        private void Render()
        {
            var s = DesktopPetStore.State;
            var unlockedList = s.UnlockedAchievements;
            var unlockedCount = unlockedList?.Count ?? 0;
            var allAch = PetAchievementCatalog.All;

            SummaryText.Text = $"{unlockedCount}/{allAch.Count} Achievement · {PetNames.CountUnlockedHats(s)}/{PetNames.TotalUnlockableHats} Topi · {RoomDecorCatalog.CountUnlocked(s)}/{RoomDecorCatalog.All.Length} Dekorasi";
            CoinsBadge.Text = $"🪙 {s.Coins}";

            AchievementsGrid.Children.Clear();
            for (var i = 0; i < allAch.Count; i++)
            {
                var a = allAch[i];
                var isUnlocked = unlockedList != null && unlockedList.Contains(a.Id);
                var card = new Border
                {
                    Margin = new Thickness(3),
                    Padding = new Thickness(8, 6, 8, 6),
                    CornerRadius = new CornerRadius(8),
                    Background = new SolidColorBrush(isUnlocked ? Color.FromRgb(49, 50, 68) : Color.FromRgb(24, 24, 37)),
                    BorderBrush = new SolidColorBrush(isUnlocked ? Color.FromRgb(249, 226, 175) : Color.FromRgb(54, 58, 79)),
                    BorderThickness = new Thickness(1),
                    Opacity = isUnlocked ? 1.0 : 0.65,
                };
                var sp = new StackPanel();
                sp.Children.Add(new TextBlock
                {
                    Text = isUnlocked ? $"{a.Emoji} {a.Title}" : $"🔒 {a.Title}",
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = new SolidColorBrush(isUnlocked ? Color.FromRgb(249, 226, 175) : Color.FromRgb(166, 173, 200)),
                    TextTrimming = TextTrimming.CharacterEllipsis,
                });
                sp.Children.Add(new TextBlock
                {
                    Text = $"{a.Description} (+{a.CoinReward} 🪙)",
                    FontSize = 9.5,
                    Foreground = new SolidColorBrush(Color.FromRgb(147, 153, 178)),
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 2, 0, 0),
                });
                card.Child = sp;
                AchievementsGrid.Children.Add(card);
            }

            HatsGrid.Children.Clear();
            foreach (var hat in PetNames.HatList)
            {
                if (hat == PetHat.None) continue;
                var h = hat;
                var unlocked = PetNames.IsHatUnlocked(h, s);
                var equipped = (PetHat)s.SelectedHat == h;
                var price = PetNames.HatPriceCoins(h);

                var btn = new Button
                {
                    Margin = new Thickness(3),
                    Padding = new Thickness(6, 7, 6, 7),
                    Cursor = System.Windows.Input.Cursors.Hand,
                    Background = new SolidColorBrush(equipped
                        ? Color.FromRgb(69, 71, 90)
                        : unlocked ? Color.FromRgb(49, 50, 68) : Color.FromRgb(24, 24, 37)),
                    BorderBrush = new SolidColorBrush(equipped
                        ? Color.FromRgb(203, 166, 247)
                        : unlocked ? Color.FromRgb(137, 180, 250) : Color.FromRgb(54, 58, 79)),
                    BorderThickness = new Thickness(equipped ? 1.6 : 1),
                    Foreground = new SolidColorBrush(Color.FromRgb(205, 214, 244)),
                    FontSize = 10.5,
                    Content = equipped
                        ? $"{PetNames.HatLabel(h)}\n✓ Dipakai"
                        : unlocked
                            ? $"{PetNames.HatLabel(h)}\nPakai"
                            : $"{PetNames.HatLabel(h)}\n{price} 🪙",
                };
                btn.Click += (_, _) =>
                {
                    if (PetNames.IsHatUnlocked(h, DesktopPetStore.State))
                    {
                        DesktopPetStore.Mutate(st => st.SelectedHat = (int)(st.SelectedHat == (int)h ? PetHat.None : h));
                    }
                    else
                    {
                        var bought = false;
                        DesktopPetStore.Mutate(st => bought = PetNames.TryBuyHat(h, st));
                        if (bought) DesktopSoundService.PlayCoin();
                    }
                };
                HatsGrid.Children.Add(btn);
            }

            DecorsGrid.Children.Clear();
            foreach (var decor in RoomDecorCatalog.All)
            {
                var d = decor;
                var unlocked = RoomDecorCatalog.IsUnlocked(d, s);
                var equipped = RoomDecorCatalog.IsEquipped(d, s);
                var price = RoomDecorCatalog.PriceCoins(d);

                var btn = new Button
                {
                    Margin = new Thickness(3),
                    Padding = new Thickness(6, 7, 6, 7),
                    Cursor = System.Windows.Input.Cursors.Hand,
                    Background = new SolidColorBrush(equipped
                        ? Color.FromRgb(69, 71, 90)
                        : unlocked ? Color.FromRgb(49, 50, 68) : Color.FromRgb(24, 24, 37)),
                    BorderBrush = new SolidColorBrush(equipped
                        ? Color.FromRgb(166, 227, 161)
                        : unlocked ? Color.FromRgb(137, 180, 250) : Color.FromRgb(54, 58, 79)),
                    BorderThickness = new Thickness(equipped ? 1.6 : 1),
                    Foreground = new SolidColorBrush(Color.FromRgb(205, 214, 244)),
                    FontSize = 10.5,
                    Content = equipped
                        ? $"{RoomDecorCatalog.Label(d)}\n✓ Dipajang"
                        : unlocked
                            ? $"{RoomDecorCatalog.Label(d)}\nPajang"
                            : $"{RoomDecorCatalog.Label(d)}\n{price} 🪙",
                };
                btn.Click += (_, _) =>
                {
                    if (DesktopPetStore.TryBuyOrToggleDecor(d, out _))
                    {
                        DesktopSoundService.PlayCoin();
                    }
                };
                DecorsGrid.Children.Add(btn);
            }
        }
    }
}
