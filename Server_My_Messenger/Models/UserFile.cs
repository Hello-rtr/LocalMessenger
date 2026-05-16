namespace Server_My_Messenger.Models
{
    public partial class UserFile
    {
        public int FileId { get; set; }
        public string FileUrl { get; set; } = null!;
        public string FileName { get; set; } = null!;
        public long FileSize { get; set; }

        public virtual ICollection<Message> Messages { get; set; } = new List<Message>();
        public virtual ICollection<User> Users { get; set; } = new List<User>();
    }
}