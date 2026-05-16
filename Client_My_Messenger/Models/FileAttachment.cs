using System;
using System.IO;
using System.Text.Json.Serialization;

namespace Client_My_Messenger.Models
{
    public class FileAttachment
    {
        public int FileId { get; set; }
        public string FileName { get; set; }
        public long FileSize { get; set; }
        public string SizeDisplay => FileSize switch
        {
            < 1024 => $"{FileSize} Б",
            < 1024 * 1024 => $"{FileSize / 1024.0:F1} КБ",
            _ => $"{FileSize / 1024.0 / 1024.0:F1} МБ"
        };

        // Локальный путь, если файл скачан
        private string _localFilePath;
        [JsonIgnore]
        public string LocalFilePath
        {
            get => _localFilePath;
            set { _localFilePath = value; OnPropertyChanged(); }
        }

        [JsonIgnore]
        public bool IsDownloaded => !string.IsNullOrEmpty(LocalFilePath) && File.Exists(LocalFilePath);

        [JsonIgnore]
        public bool IsImage
        {
            get
            {
                if (string.IsNullOrEmpty(FileName)) return false;
                var ext = Path.GetExtension(FileName).ToLower();
                return ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".gif" || ext == ".bmp";
            }
        }

        // Реализация INotifyPropertyChanged для обновления UI при изменении LocalFilePath
        public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged([System.Runtime.CompilerServices.CallerMemberName] string name = null)
            => PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(name));
    }
}