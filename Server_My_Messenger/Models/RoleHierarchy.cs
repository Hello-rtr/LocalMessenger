namespace Server_My_Messenger.Models
{
    public partial class RoleHierarchy
    {
        public int AncestorID { get; set; }
        public int DescendantID { get; set; }
        public int Depth { get; set; }

        public virtual UserRoleInCompany Ancestor { get; set; } = null!;
        public virtual UserRoleInCompany Descendant { get; set; } = null!;
    }
}