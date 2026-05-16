using Client_My_Messenger.Models;
using Client_My_Messenger.Pages;
using System;
using System.ComponentModel;
using System.IO;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;

namespace Client_My_Messenger.Dialogs
{
    public partial class SettingsWindow : Window, INotifyPropertyChanged
    {
        private AppSettings _settings;
        private string _avatarPath;
        public string AvatarPath
        {
            get => _avatarPath;
            set { _avatarPath = value; OnPropertyChanged(); }
        }

        public SettingsWindow()
        {
            InitializeComponent();
            DataContext = this;
            _settings = AppSettings.Load();
            FolderPathTextBox.Text = _settings.DownloadFolder;
            Loaded += SettingsWindow_Loaded;
        }

        private async void SettingsWindow_Loaded(object sender, RoutedEventArgs e)
        {
            var currentUser = AutorizationPage.currentUser;
            if (currentUser?.AvatarImageId != null)
            {
                await LoadAvatarAsync(currentUser.AvatarImageId.Value);
            }
        }

        private async Task LoadAvatarAsync(int avatarImageId)
        {
            string avatarFolder = Path.Combine(_settings.DownloadFolder, "Avatars");
            if (!Directory.Exists(avatarFolder)) Directory.CreateDirectory(avatarFolder);

            string extension = ".jpg";
            using var http = new HttpClient();
            try
            {
                var infoResponse = await http.GetAsync($"http://localhost:812/api/files/{avatarImageId}/info");
                if (infoResponse.IsSuccessStatusCode)
                {
                    var infoJson = await infoResponse.Content.ReadAsStringAsync();
                    var info = JsonSerializer.Deserialize<FileInform>(infoJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    if (info != null && !string.IsNullOrEmpty(info.FileName))
                        extension = Path.GetExtension(info.FileName);
                }
            }
            catch { }

            string localPath = Path.Combine(avatarFolder, $"avatar_{avatarImageId}{extension}");
            if (!File.Exists(localPath))
            {
                var bytes = await http.GetByteArrayAsync($"http://localhost:812/api/files/{avatarImageId}");
                await File.WriteAllBytesAsync(localPath, bytes);
            }

            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.UriSource = new Uri(localPath);
            image.EndInit();
            AvatarImage.Source = image;
        }

        private void BrowseButton_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.OpenFolderDialog
            {
                Title = "Выберите папку для сохранения файлов",
                InitialDirectory = _settings.DownloadFolder
            };
            if (dialog.ShowDialog() == true)
            {
                _settings.DownloadFolder = dialog.FolderName;
                FolderPathTextBox.Text = _settings.DownloadFolder;
            }
        }

        private async void SelectAvatar_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Title = "Выберите изображение для аватара" };
            dlg.Filter = "Image Files|*.jpg;*.jpeg;*.png;*.gif;*.bmp";
            if (dlg.ShowDialog() == true)
            {
                var fileId = await UploadAvatarAsync(dlg.FileName);
                if (fileId.HasValue)
                {
                    var updateRequest = new { type = "UPLOAD_AVATAR", avatarImageId = fileId.Value };
                    var json = JsonSerializer.Serialize(updateRequest);
                    await GlobalMetods.SendJsonAsync(AutorizationPage.ws, AutorizationPage.cts, json);

                    // Обновляем глобального пользователя
                    AutorizationPage.currentUser.AvatarImageId = fileId.Value;

                    // Обновляем отображение в этом окне
                    await LoadAvatarAsync(fileId.Value);

                    // Уведомляем другие окна
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        if (ChatsPage.Instance != null)
                        {
                            ChatsPage.Instance.OnUserAvatarUpdated(fileId.Value);
                        }
                        foreach (Window win in Application.Current.Windows)
                        {
                            if (win is AdminPanelWindow adminWin)
                            {
                                adminWin.RefreshUsersList();
                            }
                            if (win is UserDetailsWindow userDetailsWin)
                            {
                                userDetailsWin.RefreshUserData();
                            }
                        }
                    });

                    MessageBox.Show("Аватар успешно обновлён", "Успех", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
        }

        private async Task<int?> UploadAvatarAsync(string filePath)
        {
            using var http = new HttpClient { BaseAddress = new Uri("http://localhost:812") };
            using var form = new MultipartFormDataContent();
            using var stream = File.OpenRead(filePath);
            form.Add(new StreamContent(stream), "file", Path.GetFileName(filePath));
            var response = await http.PostAsync("/api/upload", form);
            if (response.IsSuccessStatusCode)
            {
                var json = await response.Content.ReadAsStringAsync();
                var result = JsonSerializer.Deserialize<UploadResponse>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                return result?.FileId;
            }
            return null;
        }

        private async void RemoveAvatar_Click(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show("Удалить аватар?", "Подтверждение", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
            {
                var updateRequest = new { type = "UPLOAD_AVATAR", avatarImageId = (int?)null };
                var json = JsonSerializer.Serialize(updateRequest);
                await GlobalMetods.SendJsonAsync(AutorizationPage.ws, AutorizationPage.cts, json);
                AutorizationPage.currentUser.AvatarImageId = null;
                AvatarImage.Source = null;

                // Уведомляем другие окна
                Application.Current.Dispatcher.Invoke(() =>
                {
                    if (ChatsPage.Instance != null)
                        ChatsPage.Instance.OnUserAvatarUpdated(null);
                    foreach (Window win in Application.Current.Windows)
                    {
                        if (win is AdminPanelWindow adminWin) adminWin.RefreshUsersList();
                        if (win is UserDetailsWindow userDetailsWin) userDetailsWin.RefreshUserData();
                    }
                });
            }
        }

        private void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            var selected = ThemeCombo.SelectedItem as ComboBoxItem;
            string newTheme = selected?.Tag as string ?? "Light";
            _settings.Theme = newTheme;
            _settings.Save();

            // Применяем тему глобально
            ((App)Application.Current).ApplyTheme(newTheme);

            DialogResult = true;
            Close();
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string name = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}