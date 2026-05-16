using Client_My_Messenger.Models;
using Client_My_Messenger.Pages;
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Windows;

namespace Client_My_Messenger.Dialogs
{
    public partial class AdminPanelWindow : Window, INotifyPropertyChanged
    {
        private ObservableCollection<AdminUserViewModel> _usersView = new();
        public ObservableCollection<AdminUserViewModel> UsersView
        {
            get => _usersView;
            set { _usersView = value; OnPropertyChanged(); }
        }

        public AdminPanelWindow()
        {
            InitializeComponent();
            DataContext = this;
            Loaded += AdminPanelWindow_Loaded;
            Unloaded += AdminPanelWindow_Unloaded;
        }

        private void AdminPanelWindow_Loaded(object sender, RoutedEventArgs e)
        {
            if (ChatsPage.Instance != null)
                ChatsPage.Instance.MessageReceived += OnMessageReceived;
            SendAdminRequest("ADMIN_GET_USERS");
        }

        private void AdminPanelWindow_Unloaded(object sender, RoutedEventArgs e)
        {
            if (ChatsPage.Instance != null)
                ChatsPage.Instance.MessageReceived -= OnMessageReceived;
        }

        private async void SendAdminRequest(string type, object payload = null)
        {
            var request = payload ?? new { type };
            var json = JsonSerializer.Serialize(request, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            });
            await GlobalMetods.SendJsonAsync(AutorizationPage.ws, AutorizationPage.cts, json);
        }

        private void OnMessageReceived(object sender, JsonElement root)
        {
            if (!root.TryGetProperty("type", out var typeProp)) return;
            var type = typeProp.GetString();

            Dispatcher.Invoke(() =>
            {
                switch (type)
                {
                    case "ADMIN_USERS_LIST":
                        ProcessUsersList(root);
                        break;
                    case "ADMIN_USER_CREATED":
                        // обновляем список пользователей
                        SendAdminRequest("ADMIN_GET_USERS");
                        break;
                    case "ADMIN_USER_UPDATED":
                        // обновляем список пользователей
                        SendAdminRequest("ADMIN_GET_USERS");
                        break;
                }
            });
        }

        private void ProcessUsersList(JsonElement root)
        {
            if (root.TryGetProperty("users", out var usersArray))
            {
                UsersView.Clear();
                foreach (var user in usersArray.EnumerateArray())
                {
                    var vm = new AdminUserViewModel
                    {
                        Id = user.GetProperty("id").GetInt32(),
                        Login = user.GetProperty("login").GetString(),
                        Password = user.GetProperty("password").GetString(),
                        Name = user.GetProperty("name").GetString(),
                        Surname = user.GetProperty("surname").GetString(),
                        SecondSurname = user.TryGetProperty("secondSurname", out var ss) ? ss.GetString() ?? "" : "",
                        RoleId = user.GetProperty("roleId").GetInt32(),
                        RoleName = user.TryGetProperty("roleName", out var rn) ? rn.GetString() ?? "" : "",
                        DateOfLastActivity = user.TryGetProperty("dateOfLastActivity", out var d) ? d.GetDateTime() : (DateTime?)null,
                        Status = user.TryGetProperty("status", out var st) ? st.GetBoolean() : false,
                        AvatarImageId = user.TryGetProperty("avatarImageId", out var av) && av.ValueKind != JsonValueKind.Null ? av.GetInt32() : (int?)null,
                        Actived = user.TryGetProperty("actived", out var ac) ? ac.GetBoolean() : true
                    };
                    UsersView.Add(vm);
                }
            }
        }

        public void RefreshUsersList()
        {
            SendAdminRequest("ADMIN_GET_USERS");
        }

        private void ManageRoles_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new RoleHierarchyWindow();
            dialog.Owner = this;
            dialog.ShowDialog();
        }

        private void CreateUser_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new CreateUserDialog();
            dlg.Owner = this;
            if (dlg.ShowDialog() == true)
            {
                var payload = new
                {
                    type = "ADMIN_CREATE_USER",
                    login = dlg.Login,
                    password = dlg.Password,
                    name = dlg.Name,
                    surname = dlg.Surname,
                    secondSurname = dlg.SecondSurname,
                    roleId = dlg.RoleId
                };
                SendAdminRequest("ADMIN_CREATE_USER", payload);
            }
        }

        private void EditUser_Click(object sender, RoutedEventArgs e)
        {
            var selected = UsersListView.SelectedItem as AdminUserViewModel;
            if (selected == null) return;

            var dlg = new UserDetailsWindow(selected);
            dlg.Owner = this;
            if (dlg.ShowDialog() == true)
            {
                // после закрытия обновим список (возможно, были изменения)
                SendAdminRequest("ADMIN_GET_USERS");
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string name = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}