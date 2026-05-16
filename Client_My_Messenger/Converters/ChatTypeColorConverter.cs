using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace Client_My_Messenger.Converters
{
    public class ChatTypeColorConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            int? chatTypeId = null;
            double similarity = 0.0;

            if (value is Models.Chat chat)
            {
                chatTypeId = chat.ChatTypeId;
                // similarity = chat.Similarity; // если есть свойство Similarity
            }
            else if (value is int id)
            {
                chatTypeId = id;
            }

            Color color = Colors.LightBlue;
            switch (chatTypeId)
            {
                case 1: color = (Color)ColorConverter.ConvertFromString("#1976D2"); break;
                case 2: color = (Color)ColorConverter.ConvertFromString("#42A5F5"); break;
                case 3: color = (Color)ColorConverter.ConvertFromString("#64B5F6"); break;
                case 4: color = (Color)ColorConverter.ConvertFromString("#90CAF9"); break;
                case 5: color = (Color)ColorConverter.ConvertFromString("#BBDEFB"); break;
                default: color = Colors.LightSteelBlue; break;
            }

            if (similarity > 0)
            {
                double darkenFactor = 0.5 + similarity * 0.5; // от 0.5 до 1.0
                byte r = (byte)Math.Max(0, Math.Min(255, color.R * darkenFactor));
                byte g = (byte)Math.Max(0, Math.Min(255, color.G * darkenFactor));
                byte b = (byte)Math.Max(0, Math.Min(255, color.B * darkenFactor));
                color = Color.FromRgb(r, g, b);
            }

            return new SolidColorBrush(color);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }
}