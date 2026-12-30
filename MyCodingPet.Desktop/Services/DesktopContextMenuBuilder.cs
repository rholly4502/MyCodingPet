using System;
using System.Windows.Controls;
using MyCodingPet.Services;
using FormsScreen = System.Windows.Forms.Screen;

namespace MyCodingPet.Desktop.Services
{
    /// <summary>
    /// Builds the interactive right-click ContextMenu for desktop floating pets,
    /// including Focus Studio launch, live Focus Pet controls, Focus Ambience,
    /// desktop ball-toss mini-game, multi-monitor picker, coin-shop hats, party selection,
    /// desktop size (S/M/L), click-through mode, and cozy toggles.
    /// </summary>
    internal static class DesktopContextMenuBuilder
    {
        public static ContextMenu Build(
            Action onOpenDashboard,
            Action onFeed,
            Action onLaunchBall,
            Action onWallClimb,
            Func<bool> isLaserActive,
            Action onToggleLaser,
            Action<DesktopSnackKind> onDropSnack,
            Action onDance,
            Action onTrick,
            Action onToggleSleep,
            Func<int> getTargetMonitorIndex,
            Action<int> onSelectMonitor,
            Func<bool> isClickThrough,
            Action onToggleClickThrough,
            Action onHideOverlay,
            Action onExitApp,
            Action<string> showBubble)
        {
            var menu = new ContextMenu();

            var openStudioItem = new MenuItem { Header = "🖥 Buka Focus Studio" };
            openStudioItem.Click += (_, _) => onOpenDashboard();

            var rubberDuckItem = new MenuItem { Header = "🦆 Tanya Pet (AI Rubber Duck)" };
            rubberDuckItem.Click += (_, _) => DesktopAppHost.OpenRubberDuck();

            var showcaseItem = new MenuItem { Header = "🏆 Trophy & Wardrobe" };
            showcaseItem.Click += (_, _) => DesktopAppHost.OpenTrophyShowcase();

            var focusMenu = new MenuItem { Header = "🍅 Focus Pet" };
            focusMenu.SubmenuOpened += (_, _) => PopulateFocusMenu(focusMenu, showBubble);
            PopulateFocusMenu(focusMenu, showBubble);

            var ambienceMenu = new MenuItem { Header = "🌧 Focus Ambience" };
            ambienceMenu.SubmenuOpened += (_, _) => PopulateAmbienceMenu(ambienceMenu, showBubble);
            PopulateAmbienceMenu(ambienceMenu, showBubble);

            var weatherMenu = new MenuItem { Header = "🌦️ Cuaca Desktop (Opt-in)" };
            weatherMenu.SubmenuOpened += (_, _) => PopulateWeatherMenu(weatherMenu, showBubble);
            PopulateWeatherMenu(weatherMenu, showBubble);

            var feedItem = new MenuItem { Header = "🍖 Kasih Makan (+25 Hunger)" };
            feedItem.Click += (_, _) => onFeed();

            var toyboxMenu = new MenuItem { Header = "🧸 Mainan Desktop" };
            var ballItem = new MenuItem { Header = "🎾 Lempar Bola Tenis" };
            ballItem.Click += (_, _) => onLaunchBall();

            var laserToggle = new MenuItem { Header = "🔴 Laser Pointer (Kejar Kursor)", IsCheckable = true };
            laserToggle.Click += (_, _) => onToggleLaser();

            var cookieItem = new MenuItem { Header = "🍪 Jatuhkan Kukis (+20 Hunger)" };
            cookieItem.Click += (_, _) => onDropSnack(DesktopSnackKind.Cookie);

            var fishItem = new MenuItem { Header = "🐟 Jatuhkan Ikan (+15 Hunger, +14 Mood)" };
            fishItem.Click += (_, _) => onDropSnack(DesktopSnackKind.Fish);

            var coffeeItem = new MenuItem { Header = "☕ Jatuhkan Kopi (+18 Energy, Zoomies!)" };
            coffeeItem.Click += (_, _) => onDropSnack(DesktopSnackKind.Coffee);

            var trampolineToggle = new MenuItem { Header = "🎪 Trampolin Taskbar", IsCheckable = true };
            trampolineToggle.Click += (_, _) =>
            {
                DesktopPetStore.Mutate(s => s.DesktopTrampolineEnabled = !s.DesktopTrampolineEnabled);
                showBubble(DesktopPetStore.State.DesktopTrampolineEnabled ? "Trampolin Taskbar: ON 🎪" : "Trampolin Taskbar: OFF");
            };

            var climbNowItem = new MenuItem { Header = "🧗 Panjat & Melayang!" };
            climbNowItem.Click += (_, _) => onWallClimb();

            var boxToggle = new MenuItem { Header = "📦 Kardus Cozy", IsCheckable = true };
            boxToggle.Click += (_, _) =>
            {
                DesktopPetStore.Mutate(s => s.DesktopCardboardBoxEnabled = !s.DesktopCardboardBoxEnabled);
                showBubble(DesktopPetStore.State.DesktopCardboardBoxEnabled ? "Kardus Cozy: ON 📦" : "Kardus Cozy: OFF");
            };

            var bubbleItem = new MenuItem { Header = "🫧 Tiup Gelembung Sabun" };
            bubbleItem.Click += (_, _) => DesktopAppHost.SpawnSoapBubbles(6);

            var congaItem = new MenuItem { Header = "🚂 Conga Parade!" };
            congaItem.Click += (_, _) => DesktopAppHost.StartCongaParade();

            var quickBarItem = new MenuItem { Header = "⚡ Quick Bar (Ctrl+Alt+Shift+K)" };
            quickBarItem.Click += (_, _) => DesktopAppHost.OpenQuickBar();

            var presetMenu = new MenuItem { Header = "🎛 Preset Mode Cepat" };
            var pDeep = new MenuItem { Header = "🎯 Deep Work (Tenang + Click-Through + Ambience)" };
            pDeep.Click += (_, _) => DesktopPetStore.ApplyDeskPreset(DeskPresetMode.DeepWork);
            var pPlay = new MenuItem { Header = "🎉 Playtime (Party 6 + Trampolin + Kardus)" };
            pPlay.Click += (_, _) => DesktopPetStore.ApplyDeskPreset(DeskPresetMode.Playtime);
            var pLight = new MenuItem { Header = "🔋 Ultra-Light (1 Pet + Low Power)" };
            pLight.Click += (_, _) => DesktopPetStore.ApplyDeskPreset(DeskPresetMode.UltraLight);
            presetMenu.Items.Add(pDeep);
            presetMenu.Items.Add(pPlay);
            presetMenu.Items.Add(pLight);

            toyboxMenu.Items.Add(ballItem);
            toyboxMenu.Items.Add(laserToggle);
            toyboxMenu.Items.Add(new Separator());
            toyboxMenu.Items.Add(cookieItem);
            toyboxMenu.Items.Add(fishItem);
            toyboxMenu.Items.Add(coffeeItem);
            toyboxMenu.Items.Add(new Separator());
            toyboxMenu.Items.Add(trampolineToggle);
            toyboxMenu.Items.Add(boxToggle);
            toyboxMenu.Items.Add(bubbleItem);
            toyboxMenu.Items.Add(congaItem);
            toyboxMenu.Items.Add(climbNowItem);
            toyboxMenu.Items.Add(new Separator());
            toyboxMenu.Items.Add(quickBarItem);
            toyboxMenu.Items.Add(presetMenu);

            var danceItem = new MenuItem { Header = "💃 Dance!" };
            danceItem.Click += (_, _) => onDance();

            var trickItem = new MenuItem { Header = "✨ Lakukan Trik" };
            trickItem.Click += (_, _) => onTrick();

            var sleepToggle = new MenuItem { Header = "💤 Tidur / Bangun" };
            sleepToggle.Click += (_, _) => onToggleSleep();

            var hatMenu = new MenuItem { Header = "🎩 Topi & Toko Koin" };
            hatMenu.SubmenuOpened += (_, _) => PopulateHatMenu(hatMenu, showBubble);
            PopulateHatMenu(hatMenu, showBubble);

            var gliderMenu = new MenuItem { Header = "🪂 Glider & Toko Koin" };
            gliderMenu.SubmenuOpened += (_, _) => PopulateGliderMenu(gliderMenu, showBubble);
            PopulateGliderMenu(gliderMenu, showBubble);

            var switchMenu = new MenuItem { Header = "🔄 Ganti Pet Utama" };
            switchMenu.SubmenuOpened += (_, _) => PopulateSpeciesMenu(switchMenu);
            PopulateSpeciesMenu(switchMenu);

            var partyMenu = new MenuItem { Header = "👥 Anggota Party (1–6)" };
            partyMenu.SubmenuOpened += (_, _) => PopulatePartyMenu(partyMenu);
            PopulatePartyMenu(partyMenu);

            var themeMenu = new MenuItem { Header = "🎨 Tema Cozy" };
            themeMenu.SubmenuOpened += (_, _) => PopulateThemeMenu(themeMenu, showBubble);
            PopulateThemeMenu(themeMenu, showBubble);

            var sizeMenu = new MenuItem { Header = "📐 Ukuran Pet (S / M / L)" };
            sizeMenu.SubmenuOpened += (_, _) => PopulateSizeMenu(sizeMenu, showBubble);
            PopulateSizeMenu(sizeMenu, showBubble);

            var monitorMenu = new MenuItem { Header = "🖥 Pilih Monitor" };
            monitorMenu.SubmenuOpened += (_, _) => PopulateMonitorMenu(monitorMenu, getTargetMonitorIndex, onSelectMonitor);
            PopulateMonitorMenu(monitorMenu, getTargetMonitorIndex, onSelectMonitor);

            var clickThroughToggle = new MenuItem
            {
                Header = "🖱 Mode Click-Through (Tembus Klik)",
                IsCheckable = true,
            };
            clickThroughToggle.Click += (_, _) => onToggleClickThrough();

            var shieldToggle = new MenuItem
            {
                Header = "🛡 Fokus Tenang (Focus Shield)",
                IsCheckable = true,
            };
            shieldToggle.Click += (_, _) =>
            {
                DesktopPetStore.Mutate(s => s.FocusShieldEnabled = !s.FocusShieldEnabled);
                if (!DesktopPetStore.State.FocusShieldEnabled)
                {
                    showBubble("Fokus Tenang: OFF ✨");
                }
            };

            var ghostToggle = new MenuItem
            {
                Header = "👻 Auto-Ghost Mode",
                IsCheckable = true,
            };
            ghostToggle.Click += (_, _) =>
            {
                DesktopPetStore.Mutate(s => s.AutoGhostMode = !s.AutoGhostMode);
                showBubble(DesktopPetStore.State.AutoGhostMode ? "Auto-Ghost: ON 👻" : "Auto-Ghost: OFF");
            };

            var soundToggle = new MenuItem
            {
                Header = "🔊 Suara Cozy",
                IsCheckable = true,
            };
            soundToggle.Click += (_, _) =>
            {
                DesktopPetStore.Mutate(s => s.SoundEffectsEnabled = !s.SoundEffectsEnabled);
                if (DesktopPetStore.State.SoundEffectsEnabled)
                {
                    DesktopSoundService.PlayPat();
                }
                showBubble(DesktopPetStore.State.SoundEffectsEnabled ? "Suara Cozy: ON 🔊" : "Suara Cozy: OFF 🔇");
            };

            var lowPowerToggle = new MenuItem
            {
                Header = "⚡ Mode Ringan (Hemat CPU)",
                IsCheckable = true,
            };
            lowPowerToggle.Click += (_, _) =>
            {
                DesktopPetStore.Mutate(s => s.LowPowerMode = !s.LowPowerMode);
                showBubble(DesktopPetStore.State.LowPowerMode ? "Mode Ringan: ON ⚡" : "Mode 60fps: ON ✨");
            };

            var wallClimbToggle = new MenuItem
            {
                Header = "🧗 Panjat Tepi Layar & Melayang",
                IsCheckable = true,
            };
            wallClimbToggle.Click += (_, _) =>
            {
                DesktopPetStore.Mutate(s => s.DesktopWallClimbEnabled = !s.DesktopWallClimbEnabled);
                showBubble(DesktopPetStore.State.DesktopWallClimbEnabled ? "Panjat Layar: ON 🧗🪂" : "Panjat Layar: OFF");
            };

            var perchToggle = new MenuItem
            {
                Header = "🪟 Parkour & Duduk di Jendela Aktif",
                IsCheckable = true,
            };
            perchToggle.Click += (_, _) =>
            {
                DesktopPetStore.Mutate(s => s.DesktopWindowPerchEnabled = !s.DesktopWindowPerchEnabled);
                showBubble(DesktopPetStore.State.DesktopWindowPerchEnabled ? "Window Parkour: ON 🪟" : "Window Parkour: OFF");
            };

            var autoMonitorToggle = new MenuItem
            {
                Header = "🖥 Auto-Pindah Monitor Bersebelahan",
                IsCheckable = true,
            };
            autoMonitorToggle.Click += (_, _) =>
            {
                DesktopPetStore.Mutate(s => s.DesktopAutoMultiMonitorRoaming = !s.DesktopAutoMultiMonitorRoaming);
                showBubble(DesktopPetStore.State.DesktopAutoMultiMonitorRoaming ? "Auto-Monitor Roaming: ON 🖥" : "Auto-Monitor Roaming: OFF");
            };

            var cozyEventsToggle = new MenuItem
            {
                Header = "🦋 Event Cozy (Ngintip & Kupu-Kupu)",
                IsCheckable = true,
            };
            cozyEventsToggle.Click += (_, _) =>
            {
                DesktopPetStore.Mutate(s => s.DesktopCozyEventsEnabled = !s.DesktopCozyEventsEnabled);
                showBubble(DesktopPetStore.State.DesktopCozyEventsEnabled ? "Event Cozy: ON 🦋" : "Event Cozy: OFF");
            };

            var fullscreenHideToggle = new MenuItem
            {
                Header = "🎬 Auto-Hide saat Fullscreen",
                IsCheckable = true,
            };
            fullscreenHideToggle.Click += (_, _) =>
            {
                DesktopPetStore.Mutate(s => s.DesktopHideInFullscreen = !s.DesktopHideInFullscreen);
                showBubble(DesktopPetStore.State.DesktopHideInFullscreen ? "Auto-Hide Fullscreen: ON 🎬" : "Auto-Hide Fullscreen: OFF");
            };

            var awarenessMenu = new MenuItem { Header = "🧠 PC & Dev Awareness" };
            var musicToggle = new MenuItem { Header = "🎧 Reaksi Musik (Spotify/YouTube)", IsCheckable = true };
            musicToggle.Click += (_, _) =>
            {
                DesktopPetStore.Mutate(s => s.DesktopMusicReactiveEnabled = !s.DesktopMusicReactiveEnabled);
                showBubble(DesktopPetStore.State.DesktopMusicReactiveEnabled ? "Reaksi Musik: ON 🎧" : "Reaksi Musik: OFF");
            };

            var typingToggle = new MenuItem { Header = "⌨️ Ritme Ketik (Anti-Keylogger)", IsCheckable = true };
            typingToggle.Click += (_, _) =>
            {
                DesktopPetStore.Mutate(s => s.DesktopTypingRhythmEnabled = !s.DesktopTypingRhythmEnabled);
                showBubble(DesktopPetStore.State.DesktopTypingRhythmEnabled ? "Ritme Ketik: ON ⌨️" : "Ritme Ketik: OFF");
            };

            var appContextToggle = new MenuItem { Header = "🧠 Mood Konteks Aplikasi (IDE/Meeting)", IsCheckable = true };
            appContextToggle.Click += (_, _) =>
            {
                DesktopPetStore.Mutate(s => s.DesktopAppContextEnabled = !s.DesktopAppContextEnabled);
                showBubble(DesktopPetStore.State.DesktopAppContextEnabled ? "Konteks Aplikasi: ON 🧠" : "Konteks Aplikasi: OFF");
            };

            var gitWatcherMenu = new MenuItem { Header = "📂 Pantau Repo Git (Multi-IDE)" };
            gitWatcherMenu.SubmenuOpened += (_, _) => PopulateGitWatcherMenu(gitWatcherMenu, showBubble);
            PopulateGitWatcherMenu(gitWatcherMenu, showBubble);

            var nightGlowToggle = new MenuItem { Header = "🌙 Night Glow (Boo/Volty/Byte)", IsCheckable = true };
            nightGlowToggle.Click += (_, _) =>
            {
                DesktopPetStore.Mutate(s => s.DesktopNightGlowEnabled = !s.DesktopNightGlowEnabled);
                showBubble(DesktopPetStore.State.DesktopNightGlowEnabled ? "Night Glow: ON 🌙✨" : "Night Glow: OFF");
            };

            var vitalsToggle = new MenuItem { Header = "💻 Reaksi CPU Berat (Opt-in, Offline)", IsCheckable = true };
            vitalsToggle.Click += (_, _) =>
            {
                DesktopPetStore.Mutate(s => s.DesktopSystemVitalsEnabled = !s.DesktopSystemVitalsEnabled);
                showBubble(DesktopPetStore.State.DesktopSystemVitalsEnabled ? "Pantau CPU: ON 💻" : "Pantau CPU: OFF");
            };

            awarenessMenu.Items.Add(musicToggle);
            awarenessMenu.Items.Add(typingToggle);
            awarenessMenu.Items.Add(appContextToggle);
            awarenessMenu.Items.Add(nightGlowToggle);
            awarenessMenu.Items.Add(vitalsToggle);
            awarenessMenu.Items.Add(new Separator());
            awarenessMenu.Items.Add(gitWatcherMenu);

            var hideItem = new MenuItem { Header = "🙈 Sembunyikan Pet" };
            hideItem.Click += (_, _) => onHideOverlay();

            var exitItem = new MenuItem { Header = "🚪 Keluar Aplikasi" };
            exitItem.Click += (_, _) => onExitApp();

            var wardrobeMenu = new MenuItem { Header = "🎽 Kostum Per-Pet (Party)" };
            wardrobeMenu.SubmenuOpened += (_, _) => PopulatePerPetWardrobeMenu(wardrobeMenu, showBubble);
            PopulatePerPetWardrobeMenu(wardrobeMenu, showBubble);

            menu.Opened += (_, _) =>
            {
                var state = DesktopPetStore.State;
                laserToggle.IsChecked = isLaserActive();
                trampolineToggle.IsChecked = state.DesktopTrampolineEnabled;
                boxToggle.IsChecked = state.DesktopCardboardBoxEnabled;
                musicToggle.IsChecked = state.DesktopMusicReactiveEnabled;
                typingToggle.IsChecked = state.DesktopTypingRhythmEnabled;
                appContextToggle.IsChecked = state.DesktopAppContextEnabled;
                nightGlowToggle.IsChecked = state.DesktopNightGlowEnabled;
                vitalsToggle.IsChecked = state.DesktopSystemVitalsEnabled;
                clickThroughToggle.IsChecked = isClickThrough();
                shieldToggle.IsChecked = state.FocusShieldEnabled;
                ghostToggle.IsChecked = state.AutoGhostMode;
                soundToggle.IsChecked = state.SoundEffectsEnabled;
                lowPowerToggle.IsChecked = state.LowPowerMode;
                wallClimbToggle.IsChecked = state.DesktopWallClimbEnabled;
                perchToggle.IsChecked = state.DesktopWindowPerchEnabled;
                autoMonitorToggle.IsChecked = state.DesktopAutoMultiMonitorRoaming;
                cozyEventsToggle.IsChecked = state.DesktopCozyEventsEnabled;
                fullscreenHideToggle.IsChecked = state.DesktopHideInFullscreen;
            };

            menu.Items.Add(openStudioItem);
            menu.Items.Add(showcaseItem);
            menu.Items.Add(rubberDuckItem);
            menu.Items.Add(focusMenu);
            menu.Items.Add(ambienceMenu);
            menu.Items.Add(weatherMenu);
            menu.Items.Add(new Separator());
            menu.Items.Add(feedItem);
            menu.Items.Add(toyboxMenu);
            menu.Items.Add(awarenessMenu);
            menu.Items.Add(danceItem);
            menu.Items.Add(trickItem);
            menu.Items.Add(sleepToggle);
            menu.Items.Add(new Separator());
            menu.Items.Add(hatMenu);
            menu.Items.Add(gliderMenu);
            menu.Items.Add(wardrobeMenu);
            menu.Items.Add(switchMenu);
            menu.Items.Add(partyMenu);
            menu.Items.Add(themeMenu);
            menu.Items.Add(sizeMenu);
            menu.Items.Add(monitorMenu);
            menu.Items.Add(new Separator());
            menu.Items.Add(clickThroughToggle);
            menu.Items.Add(wallClimbToggle);
            menu.Items.Add(perchToggle);
            menu.Items.Add(autoMonitorToggle);
            menu.Items.Add(cozyEventsToggle);
            menu.Items.Add(fullscreenHideToggle);
            menu.Items.Add(shieldToggle);
            menu.Items.Add(ghostToggle);
            menu.Items.Add(soundToggle);
            menu.Items.Add(lowPowerToggle);
            menu.Items.Add(new Separator());
            menu.Items.Add(hideItem);
            menu.Items.Add(exitItem);

            return menu;
        }

        private static void PopulateWeatherMenu(MenuItem weatherMenu, Action<string> showBubble)
        {
            weatherMenu.Items.Clear();
            var state = DesktopPetStore.State;
            var currentMode = (DesktopWeatherMode)state.DesktopWeatherMode;
            var currentCity = DesktopWeatherLogic.GetCityById(state.DesktopWeatherCityId);

            var modes = new (DesktopWeatherMode Mode, string Label)[]
            {
                (DesktopWeatherMode.Off, "🌤 OFF (Default — 0 koneksi)"),
                (DesktopWeatherMode.AutoAmbience, "🎵 Ikut Focus Ambience (Offline)"),
                (DesktopWeatherMode.Rain, "🌧 Hujan + Payung Mini (Offline)"),
                (DesktopWeatherMode.Snow, "❄️ Salju Lembut (Offline)"),
                (DesktopWeatherMode.Sakura, "🌸 Kelopak Sakura (Offline)"),
                (DesktopWeatherMode.Autumn, "🍃 Daun Musim Gugur (Offline)"),
                (DesktopWeatherMode.LiveCity, $"🌍 Cuaca Kota ({currentCity.DisplayName} · cache 30m)"),
            };

            for (var i = 0; i < modes.Length; i++)
            {
                var entry = modes[i];
                var item = new MenuItem
                {
                    Header = entry.Label,
                    IsCheckable = true,
                    IsChecked = currentMode == entry.Mode,
                };
                item.Click += (_, _) =>
                {
                    DesktopPetStore.Mutate(s => s.DesktopWeatherMode = (int)entry.Mode);
                    if (entry.Mode == DesktopWeatherMode.LiveCity)
                    {
                        DesktopWeatherService.ForceRefreshLiveCity();
                        showBubble($"🌍 Cuaca Kota ON: {currentCity.DisplayName} (tanpa GPS, cache 30m)");
                    }
                    else
                    {
                        showBubble($"🌦️ Cuaca Desktop: {DesktopWeatherLogic.ModeEmoji(entry.Mode)} {DesktopWeatherLogic.ModeShortLabel(entry.Mode)}");
                    }
                };
                weatherMenu.Items.Add(item);
            }

            weatherMenu.Items.Add(new Separator());

            var cityMenu = new MenuItem { Header = $"📍 Pilih Wilayah ({currentCity.DisplayName})" };
            for (var i = 0; i < DesktopWeatherLogic.CuratedCities.Length; i++)
            {
                var city = DesktopWeatherLogic.CuratedCities[i];
                var cityItem = new MenuItem
                {
                    Header = city.DisplayName,
                    IsCheckable = true,
                    IsChecked = string.Equals(city.Id, currentCity.Id, StringComparison.OrdinalIgnoreCase),
                };
                cityItem.Click += (_, _) =>
                {
                    DesktopPetStore.Mutate(s => s.DesktopWeatherCityId = city.Id);
                    if ((DesktopWeatherMode)DesktopPetStore.State.DesktopWeatherMode == DesktopWeatherMode.LiveCity)
                    {
                        DesktopWeatherService.ForceRefreshLiveCity();
                    }
                    showBubble($"📍 Wilayah cuaca diset ke {city.DisplayName}!");
                };
                cityMenu.Items.Add(cityItem);
            }
            weatherMenu.Items.Add(cityMenu);

            var batteryToggle = new MenuItem
            {
                Header = "🔋 Auto Hemat Baterai (30 FPS saat cabut charger)",
                IsCheckable = true,
                IsChecked = state.DesktopAutoBatterySaver,
            };
            batteryToggle.Click += (_, _) =>
            {
                DesktopPetStore.Mutate(s => s.DesktopAutoBatterySaver = !s.DesktopAutoBatterySaver);
                showBubble(DesktopPetStore.State.DesktopAutoBatterySaver
                    ? "🔋 Auto Hemat Baterai: ON (otomatis 30 FPS saat mode baterai)"
                    : "🔋 Auto Hemat Baterai: OFF");
            };
            weatherMenu.Items.Add(batteryToggle);
        }

        private static void PopulateAmbienceMenu(MenuItem ambienceMenu, Action<string> showBubble)
        {
            ambienceMenu.Items.Clear();
            var current = FocusAmbienceService.Mode;

            var modes = new (FocusAmbienceMode Mode, string Label)[]
            {
                (FocusAmbienceMode.Off, "🔇 OFF"),
                (FocusAmbienceMode.BrownNoise, "🌊 Brown Noise"),
                (FocusAmbienceMode.SoftRain, "🌧 Soft Rain"),
                (FocusAmbienceMode.CozyFireplace, "🔥 Cozy Fireplace"),
                (FocusAmbienceMode.SoftLoFiHum, "🌙 Soft Lo-Fi Hum"),
            };

            for (var i = 0; i < modes.Length; i++)
            {
                var entry = modes[i];
                var item = new MenuItem
                {
                    Header = entry.Label,
                    IsCheckable = true,
                    IsChecked = current == entry.Mode,
                };
                item.Click += (_, _) =>
                {
                    FocusAmbienceService.SetMode(entry.Mode);
                    showBubble(entry.Mode == FocusAmbienceMode.Off
                        ? "🔇 Focus Ambience: OFF"
                        : $"🌧 Ambience: {FocusAmbienceService.ModeLabel}");
                };
                ambienceMenu.Items.Add(item);
            }
        }

        private static void PopulateMonitorMenu(
            MenuItem monitorMenu,
            Func<int> getTargetMonitorIndex,
            Action<int> onSelectMonitor)
        {
            monitorMenu.Items.Clear();
            var screens = FormsScreen.AllScreens;
            if (screens == null || screens.Length == 0)
            {
                monitorMenu.Items.Add(new MenuItem { Header = "Monitor 1 (Utama)", IsEnabled = false });
                return;
            }

            var currentIdx = getTargetMonitorIndex();
            for (var i = 0; i < screens.Length; i++)
            {
                var idx = i;
                var sc = screens[i];
                var primaryTag = sc.Primary ? " (Utama)" : string.Empty;
                var bounds = sc.Bounds;
                var item = new MenuItem
                {
                    Header = $"Monitor {i + 1}{primaryTag} · {bounds.Width}×{bounds.Height}",
                    IsCheckable = true,
                    IsChecked = i == currentIdx,
                };
                item.Click += (_, _) => onSelectMonitor(idx);
                monitorMenu.Items.Add(item);
            }
        }

        private static void PopulateFocusMenu(MenuItem focusMenu, Action<string> showBubble)
        {
            focusMenu.Items.Clear();
            var snap = DesktopPetStore.FocusSnapshot;
            var state = DesktopPetStore.State;

            switch (snap.Phase)
            {
                case FocusPhase.Idle:
                {
                    var startItem = new MenuItem { Header = $"🍅 Mulai Fokus {state.PomodoroWorkMinutes}m" };
                    startItem.Click += (_, _) =>
                    {
                        if (DesktopPetStore.StartFocus())
                        {
                            showBubble($"🍅 Fokus {state.PomodoroWorkMinutes}m dimulai!");
                        }
                    };
                    focusMenu.Items.Add(startItem);

                    var p15 = new MenuItem
                    {
                        Header = "⏱ Preset 15m / 3m",
                        IsCheckable = true,
                        IsChecked = state.PomodoroWorkMinutes <= 15,
                    };
                    p15.Click += (_, _) => DesktopPetStore.SetPomodoroPreset(15, 3);

                    var p25 = new MenuItem
                    {
                        Header = "⏱ Preset 25m / 5m",
                        IsCheckable = true,
                        IsChecked = state.PomodoroWorkMinutes > 15 && state.PomodoroWorkMinutes < 45,
                    };
                    p25.Click += (_, _) => DesktopPetStore.SetPomodoroPreset(25, 5);

                    var p50 = new MenuItem
                    {
                        Header = "⏱ Preset 50m / 10m",
                        IsCheckable = true,
                        IsChecked = state.PomodoroWorkMinutes >= 45,
                    };
                    p50.Click += (_, _) => DesktopPetStore.SetPomodoroPreset(50, 10);

                    focusMenu.Items.Add(new Separator());
                    focusMenu.Items.Add(p15);
                    focusMenu.Items.Add(p25);
                    focusMenu.Items.Add(p50);
                    focusMenu.Items.Add(new Separator());

                    var breakItem = new MenuItem { Header = $"☕ Istirahat {state.PomodoroBreakMinutes}m" };
                    breakItem.Click += (_, _) => DesktopPetStore.StartBreak();
                    focusMenu.Items.Add(breakItem);
                    break;
                }

                case FocusPhase.Focusing:
                {
                    var pauseItem = new MenuItem { Header = $"⏸ Jeda Fokus ({snap.FormattedClock})" };
                    pauseItem.Click += (_, _) => DesktopPetStore.PauseFocus();

                    var extendItem = new MenuItem { Header = "⏱ Tambah +5 Menit" };
                    extendItem.Click += (_, _) => DesktopPetStore.ExtendFocusMinutes(5);

                    var breakItem = new MenuItem { Header = $"☕ Masuk Break ({state.PomodoroBreakMinutes}m)" };
                    breakItem.Click += (_, _) => DesktopPetStore.StartBreak();

                    var stopItem = new MenuItem { Header = "⏹ Hentikan Sesi" };
                    stopItem.Click += (_, _) => DesktopPetStore.StopFocus();

                    focusMenu.Items.Add(pauseItem);
                    focusMenu.Items.Add(extendItem);
                    focusMenu.Items.Add(breakItem);
                    focusMenu.Items.Add(new Separator());
                    focusMenu.Items.Add(stopItem);
                    break;
                }

                case FocusPhase.Paused:
                {
                    var resumeItem = new MenuItem { Header = $"▶ Lanjut Fokus ({snap.FormattedClock})" };
                    resumeItem.Click += (_, _) => DesktopPetStore.ResumeFocus();

                    var extendItem = new MenuItem { Header = "⏱ Tambah +5 Menit" };
                    extendItem.Click += (_, _) => DesktopPetStore.ExtendFocusMinutes(5);

                    var stopItem = new MenuItem { Header = "⏹ Hentikan Sesi" };
                    stopItem.Click += (_, _) => DesktopPetStore.StopFocus();

                    focusMenu.Items.Add(resumeItem);
                    focusMenu.Items.Add(extendItem);
                    focusMenu.Items.Add(new Separator());
                    focusMenu.Items.Add(stopItem);
                    break;
                }

                case FocusPhase.Overtime:
                {
                    var breakItem = new MenuItem { Header = $"☕ Mulai Break ({snap.FormattedClock} flow)" };
                    breakItem.Click += (_, _) => DesktopPetStore.StartBreak();

                    var stopItem = new MenuItem { Header = "⏹ Selesaikan Flow" };
                    stopItem.Click += (_, _) => DesktopPetStore.StopFocus();

                    focusMenu.Items.Add(breakItem);
                    focusMenu.Items.Add(stopItem);
                    break;
                }

                case FocusPhase.Break:
                {
                    var skipItem = new MenuItem { Header = $"⏭ Lewati Break ({snap.FormattedClock})" };
                    skipItem.Click += (_, _) => DesktopPetStore.SkipBreak();

                    var startNewItem = new MenuItem { Header = $"🍅 Mulai Fokus {state.PomodoroWorkMinutes}m" };
                    startNewItem.Click += (_, _) => DesktopPetStore.StartFocus();

                    focusMenu.Items.Add(skipItem);
                    focusMenu.Items.Add(startNewItem);
                    break;
                }
            }
        }

        private static void PopulateHatMenu(MenuItem hatMenu, Action<string> showBubble)
        {
            hatMenu.Items.Clear();
            var state = DesktopPetStore.State;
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
                        DesktopPetStore.Mutate(s => s.SelectedHat = (int)h);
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
                        DesktopPetStore.Mutate(s => bought = PetNames.TryBuyHat(h, s));
                        if (bought)
                        {
                            DesktopSoundService.PlayCoin();
                            showBubble($"Terbeli & dipakai: {label}! 🎉");
                        }
                    };
                    hatMenu.Items.Add(item);
                }
            }
        }

        private static void PopulateGliderMenu(MenuItem gliderMenu, Action<string> showBubble)
        {
            gliderMenu.Items.Clear();
            var state = DesktopPetStore.State;
            var current = (PetGlider)state.SelectedGlider;

            var coinsHeader = new MenuItem
            {
                Header = $"🪙 Koin Kamu: {state.Coins} · 🪂 Glider",
                IsEnabled = false,
            };
            gliderMenu.Items.Add(coinsHeader);
            gliderMenu.Items.Add(new Separator());

            foreach (var glider in PetGliderCatalog.All)
            {
                var g = glider;
                var unlocked = PetGliderCatalog.IsUnlocked(g, state);
                var label = PetGliderCatalog.Label(g);
                var price = PetGliderCatalog.PriceCoins(g);

                if (unlocked)
                {
                    var item = new MenuItem
                    {
                        Header = label,
                        IsCheckable = true,
                        IsChecked = g == current,
                    };
                    item.Click += (_, _) =>
                    {
                        DesktopPetStore.Mutate(s => s.SelectedGlider = (int)g);
                        showBubble($"🪂 Glider: {label}");
                    };
                    gliderMenu.Items.Add(item);
                }
                else
                {
                    var canAfford = price > 0 && state.Coins >= price;
                    var item = new MenuItem
                    {
                        Header = canAfford
                            ? $"🛒 Beli {label} ({price} 🪙)"
                            : $"🔒 {label} ({PetGliderCatalog.UnlockHint(g)} / {price} 🪙)",
                        IsEnabled = canAfford,
                    };
                    item.Click += (_, _) =>
                    {
                        var bought = false;
                        DesktopPetStore.Mutate(s => bought = PetGliderCatalog.TryBuyGlider(g, s));
                        if (bought)
                        {
                            DesktopSoundService.PlayCoin();
                            showBubble($"Terbeli & dipakai: {label}! 🪂🎉");
                        }
                    };
                    gliderMenu.Items.Add(item);
                }
            }
        }

        private static void PopulateSpeciesMenu(MenuItem switchMenu)
        {
            switchMenu.Items.Clear();
            var current = (PetSpecies)DesktopPetStore.State.Species;

            foreach (var sp in PetNames.SpeciesList)
            {
                var species = sp;
                var name = PetNames.DefaultName(species);
                var item = new MenuItem
                {
                    Header = $"{PetNames.Emoji(species)} {name}",
                    IsCheckable = true,
                    IsChecked = species == current,
                };
                item.Click += (_, _) =>
                {
                    DesktopPetStore.Mutate(s =>
                    {
                        s.Species = (int)species;
                        if (!s.CustomNameSet)
                        {
                            s.Name = name;
                        }
                    });
                };
                switchMenu.Items.Add(item);
            }
        }

        private static void PopulatePartyMenu(MenuItem partyMenu)
        {
            partyMenu.Items.Clear();
            var leader = (PetSpecies)DesktopPetStore.State.Species;
            var active = DesktopPetStore.State.GetActiveParty();

            foreach (var sp in PetNames.SpeciesList)
            {
                var species = sp;
                var isLeader = species == leader;
                var isChecked = active.Contains(species);
                var name = PetNames.DefaultName(species);
                var item = new MenuItem
                {
                    Header = isLeader
                        ? $"{PetNames.Emoji(species)} {name} (Utama)"
                        : $"{PetNames.Emoji(species)} {name}",
                    IsCheckable = true,
                    IsChecked = isChecked,
                    IsEnabled = !isLeader,
                };
                item.Click += (_, _) => DesktopPetStore.Mutate(s => s.TogglePartyMember(species));
                partyMenu.Items.Add(item);
            }

            partyMenu.Items.Add(new Separator());
            var resetItem = new MenuItem { Header = "🔄 Reset ke Default Party" };
            resetItem.Click += (_, _) => DesktopPetStore.Mutate(s => s.PartyMembers = null);
            partyMenu.Items.Add(resetItem);
        }

        private static void PopulateThemeMenu(MenuItem themeMenu, Action<string> showBubble)
        {
            themeMenu.Items.Clear();
            var current = (CozyTheme)DesktopPetStore.State.Theme;

            foreach (var theme in PetNames.ThemeList)
            {
                var t = theme;
                var label = PetNames.ThemeLabel(t);
                var item = new MenuItem
                {
                    Header = label,
                    IsCheckable = true,
                    IsChecked = t == current,
                };
                item.Click += (_, _) =>
                {
                    DesktopPetStore.Mutate(s => s.Theme = (int)t);
                    showBubble($"Tema: {label}");
                };
                themeMenu.Items.Add(item);
            }
        }

        private static void PopulateSizeMenu(MenuItem sizeMenu, Action<string> showBubble)
        {
            sizeMenu.Items.Clear();
            var current = DesktopPetStore.State.EditorSize;

            foreach (EditorPetSize sz in Enum.GetValues(typeof(EditorPetSize)))
            {
                var size = sz;
                var px = size switch
                {
                    EditorPetSize.Small => 56,
                    EditorPetSize.Large => 92,
                    _ => 72,
                };
                var item = new MenuItem
                {
                    Header = $"Ukuran {PetNames.EditorSizeLabel(size)} ({px}px)",
                    IsCheckable = true,
                    IsChecked = current == (int)size,
                };
                item.Click += (_, _) =>
                {
                    DesktopPetStore.Mutate(s => s.EditorSize = (int)size);
                    showBubble($"Ukuran Pet: {PetNames.EditorSizeLabel(size)}");
                };
                sizeMenu.Items.Add(item);
            }
        }

        private static void PopulateGitWatcherMenu(MenuItem gitMenu, Action<string> showBubble)
        {
            gitMenu.Items.Clear();

            var addItem = new MenuItem { Header = "➕ Tambah Folder Repo Git..." };
            addItem.Click += (_, _) =>
            {
                using var dlg = new System.Windows.Forms.FolderBrowserDialog
                {
                    Description = "Pilih folder repositori Git untuk dipantau commit & push:",
                    UseDescriptionForTitle = true,
                    ShowNewFolderButton = false,
                };
                if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK || string.IsNullOrWhiteSpace(dlg.SelectedPath))
                {
                    return;
                }
                if (!DesktopGitWatcherService.TryResolveGitLogsDir(dlg.SelectedPath, out _, out var repoName))
                {
                    showBubble("Folder itu belum memiliki .git/logs 😅");
                    return;
                }
                if (DesktopPetStore.AddWatchedGitRepo(dlg.SelectedPath))
                {
                    DesktopSoundService.PlayPat();
                    showBubble($"📂 Memantau repo '{repoName}'! 🚀");
                }
                else
                {
                    showBubble($"📂 '{repoName}' sudah dipantau.");
                }
            };
            gitMenu.Items.Add(addItem);

            var repos = DesktopPetStore.State.DesktopWatchedGitRepos;
            if (repos != null && repos.Count > 0)
            {
                gitMenu.Items.Add(new Separator());
                for (var i = 0; i < repos.Count; i++)
                {
                    var repoPath = repos[i];
                    var name = System.IO.Path.GetFileName(repoPath);
                    if (string.IsNullOrEmpty(name)) name = repoPath;
                    var item = new MenuItem
                    {
                        Header = $"🗑 Hapus: {name}",
                        ToolTip = repoPath,
                    };
                    item.Click += (_, _) =>
                    {
                        if (DesktopPetStore.RemoveWatchedGitRepo(repoPath))
                        {
                            showBubble($"📂 Berhenti memantau '{name}'.");
                        }
                    };
                    gitMenu.Items.Add(item);
                }
            }
            else
            {
                gitMenu.Items.Add(new Separator());
                gitMenu.Items.Add(new MenuItem { Header = "(Belum ada repo dipantau)", IsEnabled = false });
            }
        }

        private static void PopulatePerPetWardrobeMenu(MenuItem wardrobeMenu, Action<string> showBubble)
        {
            wardrobeMenu.Items.Clear();
            var state = DesktopPetStore.State;
            var party = state.GetActiveParty();

            for (var i = 0; i < party.Count; i++)
            {
                var sp = party[i];
                var petMenu = new MenuItem { Header = $"{PetNames.Emoji(sp)} {PetNames.DefaultName(sp)}" };

                var hatsSub = new MenuItem { Header = $"🎩 Topi ({PetNames.HatLabel(state.GetHatForSpecies(sp))})" };
                var resetHat = new MenuItem
                {
                    Header = "↩ Ikut Default Global",
                    IsChecked = V41FeaturesLogic.GetMappedEnumValue(state.PerPetHats, (int)sp) == null,
                };
                resetHat.Click += (_, _) =>
                {
                    DesktopPetStore.Mutate(s => s.SetHatForSpecies(sp, null));
                    showBubble($"{PetNames.DefaultName(sp)}: topi ikut default 🎩");
                };
                hatsSub.Items.Add(resetHat);
                hatsSub.Items.Add(new Separator());

                foreach (var hat in PetNames.HatList)
                {
                    if (!PetNames.IsHatUnlocked(hat, state)) continue;
                    var item = new MenuItem
                    {
                        Header = PetNames.HatLabel(hat),
                        IsChecked = V41FeaturesLogic.GetMappedEnumValue(state.PerPetHats, (int)sp) == (int)hat,
                    };
                    item.Click += (_, _) =>
                    {
                        DesktopPetStore.Mutate(s => s.SetHatForSpecies(sp, hat));
                        showBubble($"{PetNames.DefaultName(sp)} memakai {PetNames.HatLabel(hat)}!");
                    };
                    hatsSub.Items.Add(item);
                }

                var gliderSub = new MenuItem { Header = $"🪂 Glider ({PetGliderCatalog.Label(state.GetGliderForSpecies(sp))})" };
                var resetGlider = new MenuItem
                {
                    Header = "↩ Ikut Default Global",
                    IsChecked = V41FeaturesLogic.GetMappedEnumValue(state.PerPetGliders, (int)sp) == null,
                };
                resetGlider.Click += (_, _) =>
                {
                    DesktopPetStore.Mutate(s => s.SetGliderForSpecies(sp, null));
                    showBubble($"{PetNames.DefaultName(sp)}: glider ikut default 🪂");
                };
                gliderSub.Items.Add(resetGlider);
                gliderSub.Items.Add(new Separator());

                foreach (var g in PetGliderCatalog.All)
                {
                    if (!PetGliderCatalog.IsUnlocked(g, state)) continue;
                    var item = new MenuItem
                    {
                        Header = PetGliderCatalog.Label(g),
                        IsChecked = V41FeaturesLogic.GetMappedEnumValue(state.PerPetGliders, (int)sp) == (int)g,
                    };
                    item.Click += (_, _) =>
                    {
                        DesktopPetStore.Mutate(s => s.SetGliderForSpecies(sp, g));
                        showBubble($"{PetNames.DefaultName(sp)} memilih {PetGliderCatalog.Label(g)}!");
                    };
                    gliderSub.Items.Add(item);
                }

                petMenu.Items.Add(hatsSub);
                petMenu.Items.Add(gliderSub);
                wardrobeMenu.Items.Add(petMenu);
            }
        }
    }
}
