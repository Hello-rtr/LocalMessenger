using Client_My_Messenger.Helpers;
using Client_My_Messenger.Models;
using Client_My_Messenger.Pages;
using System;
using System.Collections.ObjectModel;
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
    public partial class UserDetailsWindow : Window, INotifyPropertyChanged
    {
        private readonly AdminUserViewModel _user;
        private ObservableCollection<AdminChatViewModel> _userChats = new();
        public ObservableCollection<AdminChatViewModel> UserChats
        {
            get => _userChats;
            set { _userChats = value; OnPropertyChanged(); }
        }

        private bool _rolesLoaded = false;
        private int? _newAvatarFileId;

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string name = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

        public UserDetailsWindow(AdminUserViewModel user)
        {
            InitializeComponent();
            DataContext = this;
            _user = user;

            LoginBox.Text = user.Login;
            PasswordBox.Text = user.Password;
            NameBox.Text = user.Name;
            SurnameBox.Text = user.Surname;
            SecondSurnameBox.Text = user.SecondSurname;
            ActivedCheckBox.IsChecked = user.Actived;

            Loaded += UserDetailsWindow_Loaded;
            Unloaded += UserDetailsWindow_Unloaded;
            LoadAvatarAsync();
        }

        private async void LoadAvatarAsync()
        {
            if (_user.AvatarImageId.HasValue)
            {
                string path = await AvatarCache.GetAvatarPathAsync(_user.AvatarImageId.Value);
                if (!string.IsNullOrEmpty(path))
                {
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.UriSource = new Uri(path);
                    bitmap.EndInit();
                    AvatarImage.Source = bitmap;
                }
            }
        }


        private void UserDetailsWindow_Loaded(object sender, RoutedEventArgs e)
        {
            if (ChatsPage.Instance != null)
                ChatsPage.Instance.MessageReceived += OnMessageReceived;
            SendAdminRequest("ADMIN_GET_ROLES");
            SendAdminRequest("ADMIN_GET_USER_CHATS", new { type = "ADMIN_GET_USER_CHATS", userId = _user.Id });
        }

        private void UserDetailsWindow_Unloaded(object sender, RoutedEventArgs e)
        {
            if (ChatsPage.Instance != null)
                ChatsPage.Instance.MessageReceived -= OnMessageReceived;
        }

        private async void SendAdminRequest(string type, object payload = null)
        {
            var request = payload ?? new { type };
            var json = JsonSerializer.Serialize(request, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
            await GlobalMetods.SendJsonAsync(AutorizationPage.ws, AutorizationPage.cts, json);
        }

        private void OnMessageReceived(object sender, JsonElement root)
        {
            if (!root.TryGetProperty("type", out var typeProp)) return;
            var type = typeProp.GetString();

            Dispatcher.Invoke(() =>
            {
                if (type == "ADMIN_ROLES_LIST" && !_rolesLoaded)
                {
                    RoleCombo.Items.Clear();
                    if (root.TryGetProperty("roles", out var rolesArray))
                    {
                        foreach (var role in rolesArray.EnumerateArray())
                        {
                            var id = role.GetProperty("id").GetInt32();
                            var name = role.GetProperty("roleName").GetString();
                            RoleCombo.Items.Add(new ComboBoxItem { Tag = id, Content = name });
                        }
                    }
                    foreach (ComboBoxItem item in RoleCombo.Items)
                    {
                        if (item.Tag is int roleId && roleId == _user.RoleId)
                        {
                            RoleCombo.SelectedItem = item;
                            break;
                        }
                    }
                    _rolesLoaded = true;
                }
                else if (type == "ADMIN_USER_CHATS" && root.TryGetProperty("userId", out var uid) && uid.GetInt32() == _user.Id)
                {
                    UserChats.Clear();
                    if (root.TryGetProperty("chats", out var chatsArray))
                    {
                        foreach (var chat in chatsArray.EnumerateArray())
                        {
                            UserChats.Add(new AdminChatViewModel
                            {
                                ChatId = chat.GetProperty("chatId").GetInt32(),
                                ChatName = chat.GetProperty("chatName").GetString(),
                                ChatTypeName = chat.GetProperty("chatTypeName").GetString(),
                                Role = chat.GetProperty("role").GetString(),
                                DateOfEntry = chat.GetProperty("dateOfEntry").GetDateTime()
                            });
                        }
                    }
                }
                else if (type == "ADMIN_USER_BANNED")
                {
                    MessageBox.Show("Статус активности пользователя изменён", "Успех", MessageBoxButton.OK, MessageBoxImage.Information);
                    RefreshUserData();
                }
                else if (type == "ADMIN_USER_KICKED")
                {
                    MessageBox.Show("Пользователь исключён из чата", "Успех", MessageBoxButton.OK, MessageBoxImage.Information);
                    RefreshUserData();
                }
            });
        }

        private async void Save_Click(object sender, RoutedEventArgs e)
        {
            var selectedItem = RoleCombo.SelectedItem as ComboBoxItem;
            if (selectedItem == null) return;

            int roleId = (int)selectedItem.Tag;
            int? avatarId = _newAvatarFileId;
            if (avatarId == null && _user.AvatarImageId != null && _newAvatarFileId != -1)
                avatarId = _user.AvatarImageId;

            var payload = new
            {
                type = "ADMIN_UPDATE_USER",
                userId = _user.Id,
                login = LoginBox.Text.Trim(),
                password = PasswordBox.Text.Trim(),
                name = NameBox.Text.Trim(),
                surname = SurnameBox.Text.Trim(),
                secondSurname = SecondSurnameBox.Text.Trim(),
                roleId,
                actived = ActivedCheckBox.IsChecked == true,
                avatarImageId = avatarId
            };
            SendAdminRequest("ADMIN_UPDATE_USER", payload);
            MessageBox.Show("Изменения сохранены.");
            DialogResult = true;
            Close();
        }

        private async void UploadAvatar_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Title = "Выберите изображение для аватара" };
            dlg.Filter = "Image Files|*.jpg;*.jpeg;*.png;*.gif;*.bmp";
            if (dlg.ShowDialog() == true)
            {
                var fileId = await UploadAvatarFileAsync(dlg.FileName);
                if (fileId.HasValue)
                {
                    _newAvatarFileId = fileId.Value;
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.UriSource = new Uri(dlg.FileName);
                    bitmap.EndInit();
                    AvatarImage.Source = bitmap;
                }
            }
        }

        private async Task<int?> UploadAvatarFileAsync(string filePath)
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

        private async void ResetAvatar_Click(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show("Сбросить аватар?", "Подтверждение", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
            {
                _newAvatarFileId = -1; // маркер удаления
                AvatarImage.Source = null;
            }
        }

        private async void KickFromChat_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            if (button?.Tag is AdminChatViewModel chat)
            {
                var result = MessageBox.Show($"Исключить пользователя из чата \"{chat.ChatName}\"?", "Подтверждение", MessageBoxButton.YesNo);
                if (result == MessageBoxResult.Yes)
                {
                    var payload = new { type = "ADMIN_KICK_USER_FROM_CHAT", userId = _user.Id, chatId = chat.ChatId };
                    SendAdminRequest("ADMIN_KICK_USER_FROM_CHAT", payload);
                }
            }
        }

        public void RefreshUserData()
        {
            SendAdminRequest("ADMIN_GET_USER_CHATS", new { type = "ADMIN_GET_USER_CHATS", userId = _user.Id });
            SendAdminRequest("ADMIN_GET_ROLES");
        }
    }
}