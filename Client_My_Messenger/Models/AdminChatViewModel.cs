using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Client_My_Messenger.Models
{
    public class AdminChatViewModel
    {
        public int ChatId { get; set; }
        public string ChatName { get; set; }
        public string ChatTypeName { get; set; }
        public string Role { get; set; }
        public DateTime DateOfEntry { get; set; }
        public string? Description { get; set; }
    }
}
