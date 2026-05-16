using System;

namespace Server_My_Messenger.Models
{
    public partial class UserInChat
    {
        public int UserId { get; set; }
        public int ChatId { get; set; }
        public DateTime DateOfEntry { get; set; }
        public DateTime? DateRelease { get; set; }

        // Новые поля
        public string NameRole { get; set; } = null!;           // Например "Administrator", "Member"
        public bool SendingMessages { get; set; }
        public bool DeletingMessages { get; set; }
        public bool SendingMedia { get; set; }

        // Навигационные свойства
        public virtual Chat Chat { get; set; } = null!;
        public virtual User User { get; set; } = null!;
    }
}