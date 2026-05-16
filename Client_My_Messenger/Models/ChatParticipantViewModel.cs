using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media.Imaging;
using Client_My_Messenger.Helpers;

namespace Client_My_Messenger.Models
{
    public class ChatParticipantViewModel : INotifyPropertyChanged
    {
        private int _userId;
        private string _fullName;
        private int? _avatarImageId;
        private BitmapImage _avatarSource;

        public int UserId
        {
            get => _userId;
            set { _userId = value; OnPropertyChanged(); }
        }

        public string FullName
        {
            get => _fullName;
            set { _fullName = value; OnPropertyChanged(); }
        }

        public int? AvatarImageId
        {
            get => _avatarImageId;
            set
            {
                _avatarImageId = value;
                OnPropertyChanged();
                LoadAvatar();
            }
        }

        public BitmapImage AvatarSource
        {
            get => _avatarSource;
            set { _avatarSource = value; OnPropertyChanged(); }
        }

        private async void LoadAvatar()
        {
            if (AvatarImageId.HasValue && AvatarImageId.Value > 0)
            {
                string path = await AvatarCache.GetAvatarPathAsync(AvatarImageId.Value);
                if (!string.IsNullOrEmpty(path))
                {
                    try
                    {
                        var bitmap = new BitmapImage();
                        bitmap.BeginInit();
                        bitmap.CacheOption = BitmapCacheOption.OnLoad;
                        bitmap.UriSource = new Uri(path);
                        bitmap.EndInit();
                        bitmap.Freeze();
                        AvatarSource = bitmap;
                        return;
                    }
                    catch { }
                }
            }
            AvatarSource = null;
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string name = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}