using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using BookCatalog.Services;

namespace BookCatalog.Converters
{
    /// <summary>
    /// Преобразует относительный путь к обложке книги в декодированный
    /// <see cref="System.Windows.Media.Imaging.BitmapImage"/>.
    /// Ширина декодирования задаётся через <c>ConverterParameter</c>
    /// (120 для таблицы, 360 для карточек, 540 для инспектора).
    /// </summary>
    public class CoverPathToImageConverter : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            if (value is not string path || string.IsNullOrWhiteSpace(path))
                return null;

            int decodeWidth = 360;
            if (parameter is string paramStr && int.TryParse(paramStr, out int parsed) && parsed > 0)
            {
                decodeWidth = parsed;
            }
            else if (parameter is int paramInt && paramInt > 0)
            {
                decodeWidth = paramInt;
            }

            return CoverImageService.LoadBitmap(path, decodeWidth);
        }

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => Binding.DoNothing;
    }

    /// <summary>
    /// Преобразует логическое значение в <see cref="Visibility"/>.
    /// Параметр <c>"Invert"</c> меняет видимость на противоположную.
    /// </summary>
    public class BoolToVisibilityConverter : IValueConverter
    {
        public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            bool flag = value is bool b && b;
            if (parameter is string p && p.Equals("Invert", StringComparison.OrdinalIgnoreCase))
                flag = !flag;

            return flag ? Visibility.Visible : Visibility.Collapsed;
        }

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => value is Visibility v && v == Visibility.Visible;
    }

    /// <summary>
    /// Преобразует пустую строку или null в <see cref="Visibility.Collapsed"/>;
    /// поддерживает параметр <c>"Invert"</c>.
    /// </summary>
    public class NullOrEmptyToVisibilityConverter : IValueConverter
    {
        public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            bool hasValue = value switch
            {
                string s => !string.IsNullOrWhiteSpace(s),
                null => false,
                _ => true
            };

            if (parameter is string p && p.Equals("Invert", StringComparison.OrdinalIgnoreCase))
                hasValue = !hasValue;

            return hasValue ? Visibility.Visible : Visibility.Collapsed;
        }

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => Binding.DoNothing;
    }

    /// <summary>
    /// Форматирует целочисленную оценку (0–5) в строку звёзд либо тире «—».
    /// </summary>
    public class RatingToStarsStringConverter : IValueConverter
    {
        public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            int rating = value is int r ? Math.Clamp(r, 0, 5) : 0;
            if (rating == 0)
                return "—";

            return new string('★', rating) + new string('☆', 5 - rating);
        }

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => Binding.DoNothing;
    }

    /// <summary>
    /// Единый реактивный конвертер палитры жанров для светлой и тёмной темы.
    /// Принимает <c>[Genre, CurrentTheme]</c> и возвращает замороженную кисть
    /// для слота <c>ConverterParameter</c>: <c>CoverFill</c>, <c>CoverInk</c>,
    /// <c>CoverMutedInk</c>, <c>TagBackground</c> или <c>TagForeground</c>.
    /// </summary>
    public class GenreBrushConverter : IMultiValueConverter
    {
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            string? genre = values.Length > 0 ? values[0] as string : null;
            AppTheme theme = values.Length > 1 && values[1] is AppTheme t
                ? t
                : ThemeService.Instance.CurrentTheme;

            return GenrePalette.Get(genre, theme).GetSlot(parameter as string);
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
            => Array.Empty<object>();
    }
}
