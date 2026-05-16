namespace Server_My_Messenger.Models
{
    public partial class Message
    {
        public int Id { get; set; }
        public string Data { get; set; } = null!;
        public int? FileId { get; set; }                    // FK к UserFiles
        public virtual UserFile? File { get; set; }
        public virtual ICollection<MessageUserInChat> MessageUserInChats { get; set; } = new List<MessageUserInChat>();
    }
}