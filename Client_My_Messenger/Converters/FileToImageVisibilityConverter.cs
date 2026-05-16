using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace Client_My_Messenger.Converters
{
    public class FileToImageVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is Models.FileAttachment file)
                return file.IsDownloaded && file.IsImage ? Visibility.Visible : Visibility.Collapsed;
            return Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotImplementedException();
    }
}