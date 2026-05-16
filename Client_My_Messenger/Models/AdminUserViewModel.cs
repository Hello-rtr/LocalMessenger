using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Client_My_Messenger.Models
{
    public class AdminUserViewModel : INotifyPropertyChanged
    {
        public int Id { get; set; }
        public string Login { get; set; }
        public string Password { get; set; }
        public string Name { get; set; }
        public string Surname { get; set; }
        public string SecondSurname { get; set; }
        public int RoleId { get; set; }
        public string RoleName { get; set; }
        public DateTime? DateOfLastActivity { get; set; }
        public bool Status { get; set; }
        public int? AvatarImageId { get; set; }
        private bool _actived;
        public bool Actived
        {
            get => _actived;
            set { _actived = value; OnPropertyChanged(); }
        }
        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string name = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}