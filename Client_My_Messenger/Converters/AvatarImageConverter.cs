using System;
using System.Globalization;
using System.IO;
using System.Windows.Data;
using System.Windows.Media.Imaging;
using Client_My_Messenger.Helpers;

namespace Client_My_Messenger.Converters
{
    public class AvatarImageConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            int? avatarId = null;

            if (value is int)
            {
                avatarId = (int)value;
            }
            else if (value is int?)
            {
                int? temp = (int?)value;
                if (temp.HasValue)
                    avatarId = temp.Value;
            }

            if (avatarId.HasValue && avatarId.Value > 0)
            {
                string path = AvatarCache.GetAvatarPath(avatarId.Value);
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    try
                    {
                        var bitmap = new BitmapImage();
                        bitmap.BeginInit();
                        bitmap.CacheOption = BitmapCacheOption.OnLoad;
                        bitmap.UriSource = new Uri(path);
                        bitmap.EndInit();
                        bitmap.Freeze();
                        return bitmap;
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"AvatarImageConverter: Ошибка загрузки изображения {path}: {ex.Message}");
                        return null;
                    }
                }
            }
            return null;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}