using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using MyCodingPet.Desktop.Services;
using MyCodingPet.Services;
using MyCodingPet.Visuals;

namespace MyCodingPet.Desktop.Windows
{
    public partial class FocusDashboardWindow
    {
        private void OpenShowcaseButton_Click(object sender, RoutedEventArgs e)
        {
            DesktopAppHost.OpenTrophyShowcase();
        }

        private void BreakBreatheButton_Click(object sender, RoutedEventArgs e)
        {
            SetSpeech("🌬 Box Breathing 4-4-4-4: Tarik napas 4d → tahan 4d → hembuskan 4d → tahan 4d. Rileks ya~");
            TriggerReaction("🌬", Color.FromRgb(137, 220, 235), PetExpression.Relieved, 4.0);
        }

        private void NewTaskBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                AddTaskFromBox();
                e.Handled = true;
            }
        }

        private void AddTaskButton_Click(object sender, RoutedEventArgs e)
        {
            AddTaskFromBox();
        }

        private void AddTaskFromBox()
        {
            var title = (NewTaskBox.Text ?? string.Empty).Trim();
            if (title.Length == 0) return;
            if (DesktopPetStore.AddFocusTask(title))
            {
                NewTaskBox.Text = string.Empty;
                SetSpeech($"✅ Task ditambahkan: \"{title}\"");
            }
            else
            {
                SetSpeech("Daftar task penuh (maks 5). Centang atau hapus salah satu dulu ya!");
            }
        }

        private void RefreshFocusTasksUi(PetState state)
        {
            FocusTasksPanel.Children.Clear();
            var tasks = state.FocusTasks;
            var count = tasks?.Count ?? 0;
            TaskCountText.Text = $"{count}/5";
            if (tasks == null || count == 0)
            {
                FocusTasksPanel.Children.Add(new TextBlock
                {
                    Text = "Belum ada task. Tulis di atas lalu Enter!",
                    FontSize = 9.5,
                    Foreground = new SolidColorBrush(Color.FromRgb(108, 112, 134)),
                    Margin = new Thickness(2, 2, 0, 0),
                });
                return;
            }

            for (var i = 0; i < tasks.Count; i++)
            {
                var task = tasks[i];
                if (task == null) continue;
                var row = new Grid { Margin = new Thickness(0, 2, 0, 2) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var cb = new CheckBox
                {
                    IsChecked = task.IsCompleted,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 6, 0),
                };
                var taskId = task.Id;
                var taskTitle = task.Title;
                cb.Click += (_, _) =>
                {
                    if (DesktopPetStore.ToggleFocusTask(taskId))
                    {
                        DesktopSoundService.PlayCoin();
                        SetSpeech($"🎉 Task selesai (+10 XP, +5 🪙): {taskTitle}");
                    }
                };
                Grid.SetColumn(cb, 0);

                var titleBtn = new Button
                {
                    Content = task.Title,
                    Background = Brushes.Transparent,
                    BorderThickness = new Thickness(0),
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Cursor = Cursors.Hand,
                    FontSize = 10.5,
                    Foreground = new SolidColorBrush(task.IsCompleted ? Color.FromRgb(108, 112, 134) : Color.FromRgb(205, 214, 244)),
                    ToolTip = "Klik untuk jadikan intention sesi fokus",
                };
                titleBtn.Click += (_, _) =>
                {
                    FocusIntentionBox.Text = taskTitle;
                    SetSpeech($"🎯 Intention diset: \"{taskTitle}\"");
                };
                Grid.SetColumn(titleBtn, 1);

                var delBtn = new Button
                {
                    Content = "×",
                    Width = 20,
                    Height = 18,
                    Background = Brushes.Transparent,
                    BorderThickness = new Thickness(0),
                    Foreground = new SolidColorBrush(Color.FromRgb(147, 153, 178)),
                    Cursor = Cursors.Hand,
                    ToolTip = "Hapus task",
                };
                delBtn.Click += (_, _) => DesktopPetStore.RemoveFocusTask(taskId);
                Grid.SetColumn(delBtn, 2);

                row.Children.Add(cb);
                row.Children.Add(titleBtn);
                row.Children.Add(delBtn);
                FocusTasksPanel.Children.Add(row);
            }
        }
    }
}
