using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;

namespace Client_My_Messenger.Models
{
    public class MessageUserInChat
    {
        public int IdMessage { get; set; }
        public int IdChat { get; set; }
        public int IdUser { get; set; }

        // Новые поля (раньше были внутри Message)
        public DateTime DateAndTime { get; set; }
        public bool IsDeleted { get; set; }
        public bool IsRead { get; set; }
        public bool IsUpdate { get; set; }
        public int? IdMessagesReferred { get; set; }
        private FileAttachment _file;
        public FileAttachment File
        {
            get => _file;
            set { _file = value; OnPropertyChanged(); }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string name = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

        private string? _referredMessagePreview;
        public string? ReferredMessagePreview
        {
            get => _referredMessagePreview;
            set { _referredMessagePreview = value; OnPropertyChanged(); }
        }

        // Основные свойства
        public MessageObj Message { get; set; }
        public UserObj User { get; set; }
        public ChatObj Chat { get; set; }

        private bool _isDeleteButtonVisible = true;
        public bool IsDeleteButtonVisible
        {
            get => _isDeleteButtonVisible;
            set { _isDeleteButtonVisible = value; OnPropertyChanged(); }
        }

        private bool _isRestoreButtonVisible;
        public bool IsRestoreButtonVisible
        {
            get => _isRestoreButtonVisible;
            set { _isRestoreButtonVisible = value; OnPropertyChanged(); }
        }

        // Алиасы (опционально)
        [System.Text.Json.Serialization.JsonIgnore]
        public MessageObj IdMessageNavigation { get => Message; set => Message = value; }
        [System.Text.Json.Serialization.JsonIgnore]
        public UserObj IdUserNavigation { get => User; set => User = value; }
        [System.Text.Json.Serialization.JsonIgnore]
        public ChatObj IdChatNavigation { get => Chat; set => Chat = value; }

        private bool _isActionsVisible;
        public bool IsActionsVisible
        {
            get => _isActionsVisible;
            set { _isActionsVisible = value; OnPropertyChanged(); }
        }

        private bool _isEditing;
        public bool IsEditing
        {
            get => _isEditing;
            set { _isEditing = value; OnPropertyChanged(); }
        }

        private string _editText;
        public string EditText
        {
            get => _editText;
            set { _editText = value; OnPropertyChanged(); }
        }

        public ICommand EditCommand { get; set; }

        private bool _canReply = true;
        public bool CanReply
        {
            get => _canReply;
            set { _canReply = value; OnPropertyChanged(); }
        }

        private bool _canEdit;
        public bool CanEdit
        {
            get => _canEdit;
            set { _canEdit = value; OnPropertyChanged(); }
        }

        private bool _canDelete;
        public bool CanDelete
        {
            get => _canDelete;
            set { _canDelete = value; OnPropertyChanged(); }
        }

        private bool _canForward = true;
        public bool CanForward
        {
            get => _canForward;
            set { _canForward = value; OnPropertyChanged(); }
        }
    }
}