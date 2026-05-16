using Client_My_Messenger.Models;
using Client_My_Messenger.Pages;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Client_My_Messenger.Dialogs
{
    public partial class RoleHierarchyWindow : Window, INotifyPropertyChanged
    {
        private ObservableCollection<RoleNode> _roles = new();
        public ObservableCollection<RoleNode> Roles
        {
            get => _roles;
            set { _roles = value; OnPropertyChanged(); }
        }

        private RoleNode _draggedItem;

        public RoleHierarchyWindow()
        {
            InitializeComponent();
            DataContext = this;
            Loaded += RoleHierarchyWindow_Loaded;
            Unloaded += RoleHierarchyWindow_Unloaded;
        }

        private void RoleHierarchyWindow_Loaded(object sender, RoutedEventArgs e)
        {
            if (ChatsPage.Instance != null)
                ChatsPage.Instance.MessageReceived += OnMessageReceived;
            SendAdminRequest("ADMIN_GET_ROLES_TREE");
        }

        private void RoleHierarchyWindow_Unloaded(object sender, RoutedEventArgs e)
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
                switch (type)
                {
                    case "ADMIN_ROLES_TREE":
                        ProcessRolesTree(root);
                        break;
                    case "ADMIN_ROLE_CREATED":
                        // Обновить дерево
                        SendAdminRequest("ADMIN_GET_ROLES_TREE");
                        break;
                    case "ADMIN_ROLE_MOVED":
                        SendAdminRequest("ADMIN_GET_ROLES_TREE");
                        break;
                }
            });
        }

        private void ProcessRolesTree(JsonElement root)
        {
            if (root.TryGetProperty("roles", out var rolesArray))
            {
                Roles.Clear();
                foreach (var item in rolesArray.EnumerateArray())
                {
                    Roles.Add(new RoleNode
                    {
                        Id = item.GetProperty("id").GetInt32(),
                        Name = item.GetProperty("name").GetString(),
                        ParentId = item.TryGetProperty("parentId", out var p) && p.ValueKind != JsonValueKind.Null ? p.GetInt32() : (int?)null,
                        Depth = item.GetProperty("depth").GetInt32()
                    });
                }
            }
        }

        private void CreateRole_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new CreateRoleDialog();
            dialog.Owner = this;
            if (dialog.ShowDialog() == true && dialog.ParentRoleId.HasValue)
            {
                var payload = new
                {
                    type = "ADMIN_CREATE_ROLE",
                    parentId = dialog.ParentRoleId.Value,
                    roleName = dialog.RoleName,
                    description = dialog.Description
                };
                SendAdminRequest("ADMIN_CREATE_ROLE", payload);
            }
        }

        private void RolesListBox_PreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed)
            {
                var item = FindVisualParent<ListBoxItem>(e.OriginalSource as DependencyObject);
                if (item != null)
                {
                    _draggedItem = item.DataContext as RoleNode;
                    if (_draggedItem != null)
                        DragDrop.DoDragDrop(item, _draggedItem, DragDropEffects.Move);
                }
            }
        }

        private void RolesListBox_PreviewDragOver(object sender, DragEventArgs e)
        {
            e.Effects = DragDropEffects.Move;
            e.Handled = true;
        }

        private void RolesListBox_Drop(object sender, DragEventArgs e)
        {
            var targetItem = FindVisualParent<ListBoxItem>(e.OriginalSource as DependencyObject)?.DataContext as RoleNode;
            if (_draggedItem != null && targetItem != null && _draggedItem.Id != targetItem.Id)
            {
                // Перемещаем draggedItem под targetItem как дочернюю роль
                var payload = new
                {
                    type = "ADMIN_MOVE_ROLE",
                    movingRoleId = _draggedItem.Id,
                    newParentRoleId = targetItem.Id
                };
                SendAdminRequest("ADMIN_MOVE_ROLE", payload);
            }
            _draggedItem = null;
        }

        private T FindVisualParent<T>(DependencyObject child) where T : DependencyObject
        {
            while (child != null)
            {
                if (child is T) return (T)child;
                child = VisualTreeHelper.GetParent(child);
            }
            return null;
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string name = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}