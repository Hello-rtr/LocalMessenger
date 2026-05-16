using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Client_My_Messenger.Models
{
    public class User
    {
        public int Id { get; set; }
        public string Login { get; set; } = null!;
        public string Password { get; set; } = null!;
        public string Name { get; set; } = null!;
        public string Surname { get; set; } = null!;
        public string SecondSurname { get; set; } = null!;
        public string FullName => $"{Name} {Surname}";
        public DateOnly CreateDate { get; set; }
        public DateTime? DateOfLastActivity { get; set; }
        public int? AvatarImageId { get; set; }
        public bool Status { get; set; }   // true = online
        public bool Actived { get; set; } = true;
        public int RoleId { get; set; }
        public string? RoleName { get; set; }
        public bool? IsOnline { get; set; }
        public DateTime? LastSeen { get; set; }
    }
}
