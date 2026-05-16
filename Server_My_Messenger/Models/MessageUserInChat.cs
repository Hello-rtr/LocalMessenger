using System;

namespace Server_My_Messenger.Models
{
    public partial class MessageUserInChat
    {
        public int IdMessage { get; set; }
        public int IdChat { get; set; }
        public int IdUser { get; set; }

        // Новые поля, перенесённые из Messages
        public DateTime DateAndTime { get; set; }
        public bool IsDeleted { get; set; }
        public bool IsRead { get; set; }
        public bool IsUpdate { get; set; }
        public int? IdMessagesReferred { get; set; }

        // Навигационные свойства
        public virtual Chat IdChatNavigation { get; set; } = null!;
        public virtual Message IdMessageNavigation { get; set; } = null!;
        public virtual User IdUserNavigation { get; set; } = null!;
    }
}