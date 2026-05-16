using System.Windows;
using Client_My_Messenger.Models;
using System.Linq;

namespace Client_My_Messenger
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            LoadTheme();
        }

        /// <summary>
        /// Загружает сохранённую тему из настроек
        /// </summary>
        private void LoadTheme()
        {
            var settings = AppSettings.Load();
            ApplyTheme(settings.Theme);
        }

        /// <summary>
        /// Применяет указанную тему ("Light" или "Dark")
        /// </summary>
        public void ApplyTheme(string themeName)
        {
            // Формируем путь к словарю темы
            var uri = new System.Uri($"Themes/{themeName}Theme.xaml", System.UriKind.Relative);
            var newThemeDict = new ResourceDictionary() { Source = uri };

            // Находим текущий словарь темы (тот, у которого в Source есть "Theme.xaml")
            var oldThemeDict = Resources.MergedDictionaries
                .FirstOrDefault(d => d.Source?.OriginalString?.Contains("Theme.xaml") == true);

            if (oldThemeDict != null)
                Resources.MergedDictionaries.Remove(oldThemeDict);

            Resources.MergedDictionaries.Insert(0, newThemeDict);
        }
    }
}