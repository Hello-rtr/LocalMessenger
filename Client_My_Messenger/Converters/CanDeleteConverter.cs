using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using Client_My_Messenger.Models;
using Client_My_Messenger.Pages;

namespace Client_My_Messenger.Converters
{
    public class CanDeleteConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is MessageUserInChat msg)
            {
                var currentUser = AutorizationPage.currentUser;
                if (currentUser == null) return Visibility.Collapsed;

                // Администратор (RoleId == 1) может удалить любое сообщение
                if (currentUser.RoleId == 1) return Visibility.Visible;

                // Обычный пользователь – только свои
                if (msg.IdUser == currentUser.Id) return Visibility.Visible;
            }
            return Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }
}