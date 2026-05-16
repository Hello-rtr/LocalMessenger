using Client_My_Messenger.Models;
using Client_My_Messenger.Pages;
using System.Collections.ObjectModel;
using System.Text.Json;
using System.Windows;

namespace Client_My_Messenger.Dialogs
{
    public partial class CreateRoleDialog : Window
    {
        public int? ParentRoleId { get; private set; }
        public string RoleName { get; private set; }
        public string Description { get; private set; }

        private ObservableCollection<RoleNode> _roles = new();

        public CreateRoleDialog()
        {
            InitializeComponent();
            Loaded += CreateRoleDialog_Loaded;
            Unloaded += CreateRoleDialog_Unloaded;
        }

        private void CreateRoleDialog_Loaded(object sender, RoutedEventArgs e)
        {
            if (ChatsPage.Instance != null)
                ChatsPage.Instance.MessageReceived += OnMessageReceived;
            SendAdminRequest("ADMIN_GET_ROLES_TREE");
        }

        private void CreateRoleDialog_Unloaded(object sender, RoutedEventArgs e)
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
            if (type == "ADMIN_ROLES_TREE")
            {
                Dispatcher.Invoke(() =>
                {
                    _roles.Clear();
                    if (root.TryGetProperty("roles", out var rolesArray))
                    {
                        foreach (var item in rolesArray.EnumerateArray())
                        {
                            _roles.Add(new RoleNode
                            {
                                Id = item.GetProperty("id").GetInt32(),
                                Name = item.GetProperty("name").GetString(),
                                ParentId = item.TryGetProperty("parentId", out var p) && p.ValueKind != JsonValueKind.Null ? p.GetInt32() : (int?)null,
                                Depth = item.GetProperty("depth").GetInt32()
                            });
                        }
                    }
                    ParentRoleCombo.ItemsSource = _roles;
                    ParentRoleCombo.DisplayMemberPath = "DisplayName";
                    ParentRoleCombo.SelectedValuePath = "Id";
                    if (ParentRoleCombo.Items.Count > 0) ParentRoleCombo.SelectedIndex = 0;
                });
            }
        }

        private void Create_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(RoleNameBox.Text))
            {
                MessageBox.Show("Введите название роли");
                return;
            }
            ParentRoleId = (int?)ParentRoleCombo.SelectedValue;
            RoleName = RoleNameBox.Text.Trim();
            Description = DescriptionBox.Text.Trim();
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