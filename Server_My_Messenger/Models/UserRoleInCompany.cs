using System;
using System.Collections.Generic;

namespace Server_My_Messenger.Models
{
    public partial class UserRoleInCompany
    {
        public int Id { get; set; }
        public string RoleName { get; set; } = null!;
        public string? Description { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }

        // Иерархия
        public virtual ICollection<RoleHierarchy> AncestorRoles { get; set; } = new List<RoleHierarchy>();
        public virtual ICollection<RoleHierarchy> DescendantRoles { get; set; } = new List<RoleHierarchy>();

        // Пользователи с этой ролью
        public virtual ICollection<User> Users { get; set; } = new List<User>();

        public virtual ICollection<RoleHierarchy> RoleHierarchiesAncestor { get; set; } = new List<RoleHierarchy>();
        public virtual ICollection<RoleHierarchy> RoleHierarchiesDescendant { get; set; } = new List<RoleHierarchy>();
    }
}