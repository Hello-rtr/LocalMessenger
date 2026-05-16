using Client_My_Messenger.Models;
using Client_My_Messenger.Pages;
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;

namespace Client_My_Messenger.Dialogs
{
    public partial class CreateUserDialog : Window
    {
        public string Login { get; private set; }
        public string Password { get; private set; }
        public string Name { get; private set; }
        public string Surname { get; private set; }
        public string SecondSurname { get; private set; }
        public int RoleId { get; private set; } = 3;

        private bool _rolesLoaded = false;

        public CreateUserDialog()
        {
            InitializeComponent();
            Loaded += CreateUserDialog_Loaded;
            Unloaded += CreateUserDialog_Unloaded;
        }

        private void CreateUserDialog_Loaded(object sender, RoutedEventArgs e)
        {
            if (ChatsPage.Instance != null)
                ChatsPage.Instance.MessageReceived += OnMessageReceived;
            SendAdminRequest("ADMIN_GET_ROLES");
        }

        private void CreateUserDialog_Unloaded(object sender, RoutedEventArgs e)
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

            if (type == "ADMIN_ROLES_LIST" && !_rolesLoaded)
            {
                Dispatcher.Invoke(() =>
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
                    if (RoleCombo.Items.Count > 0)
                        RoleCombo.SelectedIndex = 0;
                    _rolesLoaded = true;
                });
            }
        }

        private void Create_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(LoginBox.Text) ||
                string.IsNullOrWhiteSpace(PasswordBox.Text) ||
                string.IsNullOrWhiteSpace(NameBox.Text))
            {
                MessageBox.Show("Логин, пароль и имя обязательны.");
                return;
            }

            Login = LoginBox.Text.Trim();
            Password = PasswordBox.Text.Trim();
            Name = NameBox.Text.Trim();
            Surname = SurnameBox.Text.Trim();
            SecondSurname = SecondSurnameBox.Text.Trim();

            var selectedItem = RoleCombo.SelectedItem as ComboBoxItem;
            if (selectedItem != null && selectedItem.Tag is int tag)
                RoleId = tag;

            DialogResult = true;
            Close();
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}