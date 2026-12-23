using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using BookCatalog.Helpers;

namespace BookCatalog.Services
{
    /// <summary>
    /// Поддерживаемые темы оформления интерфейса.
    /// </summary>
    public enum AppTheme
    {
        /// <summary>Светлая редакционная тема (тёплая бумага и графитовый текст).</summary>
        Light,

        /// <summary>Тёмная редакционная тема (тёплый графит и светлый текст цвета слоновой кости).</summary>
        Dark
    }

    /// <summary>
    /// Централизованный сервис управления темой оформления приложения.
    /// Поддерживает мгновенное переключение светлой и тёмной палитры без перезапуска,
    /// синхронизирует системную рамку окна Windows и сохраняет выбор пользователя
    /// в <c>Data/settings.json</c>.
    /// </summary>
    public sealed class ThemeService : INotifyPropertyChanged
    {
        private const string LightDictionaryUri = "/BookCatalog;component/Themes/Colors.Light.xaml";
        private const string DarkDictionaryUri = "/BookCatalog;component/Themes/Colors.Dark.xaml";

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true,
            Converters = { new JsonStringEnumConverter() }
        };

        /// <summary>Единственный экземпляр сервиса темы для привязок XAML и кода.</summary>
        public static ThemeService Instance { get; } = new();

        private string? _settingsFilePath;
        private AppTheme _currentTheme = AppTheme.Light;

        /// <summary>Событие изменения активной темы для реактивного обновления XAML-привязок.</summary>
        public event PropertyChangedEventHandler? PropertyChanged;

        /// <summary>Событие, возникающее сразу после переключения словаря ресурсов темы.</summary>
        public event EventHandler<AppTheme>? ThemeChanged;

        /// <summary>Текущая активная тема оформления.</summary>
        public AppTheme CurrentTheme => _currentTheme;

        /// <summary>Признак активности тёмной темы.</summary>
        public bool IsDark => _currentTheme == AppTheme.Dark;

        /// <summary>Подсказка для кнопки переключения темы.</summary>
        public string ToggleToolTip => IsDark ? "Включить светлую тему" : "Включить тёмную тему";

        private ThemeService()
        {
        }

        /// <summary>
        /// Загружает сохранённую тему из <c>settings.json</c> и применяет её до показа главного окна.
        /// </summary>
        /// <param name="dataDirectory">Каталог данных приложения (рядом с <c>books.json</c>).</param>
        public void Initialize(string dataDirectory)
        {
            _settingsFilePath = Path.Combine(dataDirectory, "settings.json");
            AppTheme savedTheme = LoadSavedTheme(_settingsFilePath);
            ApplyTheme(savedTheme, persist: false);
        }

        /// <summary>
        /// Переключает тему между светлой и тёмной и сохраняет выбор на диск.
        /// </summary>
        public void ToggleTheme()
        {
            AppTheme next = IsDark ? AppTheme.Light : AppTheme.Dark;
            ApplyTheme(next, persist: true);
        }

        /// <summary>
        /// Применяет указанную тему, заменяя словарь цветовых токенов и обновляя
        /// системное обрамление всех открытых окон.
        /// </summary>
        /// <param name="theme">Целевая тема.</param>
        /// <param name="persist">Нужно ли сохранять выбор в <c>settings.json</c>.</param>
        public void ApplyTheme(AppTheme theme, bool persist = true)
        {
            SwapColorDictionary(theme);

            _currentTheme = theme;

            if (Application.Current != null)
            {
                foreach (Window window in Application.Current.Windows)
                {
                    if (!window.AllowsTransparency)
                    {
                        WindowChromeHelper.ApplyChrome(window, theme == AppTheme.Dark);
                    }
                }
            }

            if (persist)
            {
                SaveTheme(theme);
            }

            OnPropertyChanged(nameof(CurrentTheme));
            OnPropertyChanged(nameof(IsDark));
            OnPropertyChanged(nameof(ToggleToolTip));
            ThemeChanged?.Invoke(this, theme);
        }

        private static void SwapColorDictionary(AppTheme theme)
        {
            var app = Application.Current;
            if (app == null)
                return;

            var merged = app.Resources.MergedDictionaries;
            string targetUri = theme == AppTheme.Dark ? DarkDictionaryUri : LightDictionaryUri;

            // Ищем текущий цветовой словарь по пути источника, чтобы не зависеть от порядка слияния.
            int existingIndex = -1;
            for (int i = 0; i < merged.Count; i++)
            {
                string? source = merged[i].Source?.OriginalString;
                if (source != null &&
                    (source.EndsWith("Colors.Light.xaml", StringComparison.OrdinalIgnoreCase) ||
                     source.EndsWith("Colors.Dark.xaml", StringComparison.OrdinalIgnoreCase)))
                {
                    existingIndex = i;
                    break;
                }
            }

            if (existingIndex >= 0 &&
                merged[existingIndex].Source?.OriginalString.EndsWith(
                    theme == AppTheme.Dark ? "Colors.Dark.xaml" : "Colors.Light.xaml",
                    StringComparison.OrdinalIgnoreCase) == true)
            {
                return;
            }

            var newDictionary = new ResourceDictionary
            {
                Source = new Uri(targetUri, UriKind.Relative)
            };

            if (existingIndex >= 0)
            {
                merged[existingIndex] = newDictionary;
            }
            else
            {
                merged.Insert(0, newDictionary);
            }
        }

        private static AppTheme LoadSavedTheme(string filePath)
        {
            if (!File.Exists(filePath))
                return AppTheme.Light;

            try
            {
                string json = File.ReadAllText(filePath);
                var settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                return settings != null && Enum.IsDefined(settings.Theme)
                    ? settings.Theme
                    : AppTheme.Light;
            }
            catch
            {
                return AppTheme.Light;
            }
        }

        private void SaveTheme(AppTheme theme)
        {
            if (string.IsNullOrWhiteSpace(_settingsFilePath))
                return;

            try
            {
                string json = JsonSerializer.Serialize(new AppSettings { Theme = theme }, JsonOptions);
                AtomicFileHelper.WriteUtf8NoBom(_settingsFilePath, json);
            }
            catch
            {
                // Сбой записи настроек темы не должен прерывать работу пользователя.
            }
        }

        private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        private sealed class AppSettings
        {
            public AppTheme Theme { get; set; } = AppTheme.Light;
        }
    }
}
