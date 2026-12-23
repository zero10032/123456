using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using BookCatalog.Services;

namespace BookCatalog.Converters
{
    /// <summary>
    /// Преобразует относительный путь к обложке книги в декодированный <see cref="System.Windows.Media.Imaging.BitmapImage"/>.
    /// Ширина декодирования задаётся через <c>ConverterParameter</c> (120 для таблицы, 360 для карточек, 540 для инспектора).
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
    /// Возвращает цвет текста статуса чтения (спокойный тёмно-зелёный для прочитанных
    /// книг и приглушённый графитовый для запланированных).
    /// </summary>
    public class ReadStatusToForegroundConverter : IValueConverter
    {
        private static readonly SolidColorBrush ReadBrush = Freeze(0x28, 0x54, 0x3B);
        private static readonly SolidColorBrush UnreadBrush = Freeze(0x57, 0x53, 0x4E);

        public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
            => value is true ? ReadBrush : UnreadBrush;

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => Binding.DoNothing;

        private static SolidColorBrush Freeze(byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }
    }

    /// <summary>
    /// Возвращает спокойный плоский фон плашки статуса чтения без рамок и градиентов.
    /// </summary>
    public class ReadStatusToBackgroundConverter : IValueConverter
    {
        private static readonly SolidColorBrush ReadBg = Freeze(0xEB, 0xF3, 0xEE);
        private static readonly SolidColorBrush UnreadBg = Freeze(0xEF, 0xED, 0xE8);

        public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
            => value is true ? ReadBg : UnreadBg;

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => Binding.DoNothing;

        private static SolidColorBrush Freeze(byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }
    }

    /// <summary>
    /// Палитра однотонных матовых «переплётных» цветов для заглушек обложек
    /// (без градиентов), а также приглушённых текстовых меток жанров.
    /// Все кисти создаются один раз и замораживаются (<c>Freeze</c>).
    /// </summary>
    public class GenrePalette
    {
        /// <summary>Сплошной цвет тканевой обложки-заглушки.</summary>
        public SolidColorBrush CoverFill { get; }

        /// <summary>Цвет текста на обложке-заглушке (высокий контраст ≥ 4,5:1).</summary>
        public SolidColorBrush CoverInk { get; }

        /// <summary>Приглушённый цвет подписи автора на обложке-заглушке.</summary>
        public SolidColorBrush CoverMutedInk { get; }

        /// <summary>Тёмный спокойный цвет текста метки жанра в таблице и инспекторе.</summary>
        public SolidColorBrush TagForeground { get; }

        /// <summary>Светлый пастельный фон метки жанра.</summary>
        public SolidColorBrush TagBackground { get; }

        public GenrePalette(Color coverFill, Color coverInk, Color coverMutedInk, Color tagBg, Color tagFg)
        {
            CoverFill = Freeze(coverFill);
            CoverInk = Freeze(coverInk);
            CoverMutedInk = Freeze(coverMutedInk);
            TagBackground = Freeze(tagBg);
            TagForeground = Freeze(tagFg);
        }

        private static SolidColorBrush Freeze(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        // Спокойная издательская палитра в духе матовых книжных переплётов.
        private static readonly Dictionary<string, GenrePalette> Map = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Фантастика"] = new(
                Color.FromRgb(0xDF, 0xE5, 0xEB),
                Color.FromRgb(0x1E, 0x2B, 0x38),
                Color.FromRgb(0x4E, 0x5E, 0x6E),
                Color.FromRgb(0xEC, 0xF0, 0xF4),
                Color.FromRgb(0x2F, 0x42, 0x56)),

            ["Фэнтези"] = new(
                Color.FromRgb(0xE6, 0xE2, 0xEB),
                Color.FromRgb(0x2E, 0x26, 0x3A),
                Color.FromRgb(0x5E, 0x55, 0x6B),
                Color.FromRgb(0xF0, 0xED, 0xF3),
                Color.FromRgb(0x46, 0x3B, 0x56)),

            ["Детектив"] = new(
                Color.FromRgb(0xEB, 0xE4, 0xD6),
                Color.FromRgb(0x36, 0x2C, 0x1E),
                Color.FromRgb(0x6B, 0x5F, 0x4D),
                Color.FromRgb(0xF2, 0xEE, 0xE5),
                Color.FromRgb(0x54, 0x44, 0x2D)),

            ["Роман"] = new(
                Color.FromRgb(0xEC, 0xDF, 0xDF),
                Color.FromRgb(0x3D, 0x23, 0x24),
                Color.FromRgb(0x6E, 0x4F, 0x50),
                Color.FromRgb(0xF4, 0xEC, 0xEC),
                Color.FromRgb(0x5B, 0x33, 0x35)),

            ["Ужасы"] = new(
                Color.FromRgb(0xDE, 0xDD, 0xDA),
                Color.FromRgb(0x24, 0x22, 0x20),
                Color.FromRgb(0x57, 0x53, 0x4E),
                Color.FromRgb(0xEC, 0xEB, 0xE8),
                Color.FromRgb(0x3A, 0x37, 0x34)),

            ["Классика"] = new(
                Color.FromRgb(0xE8, 0xE4, 0xDC),
                Color.FromRgb(0x2B, 0x28, 0x24),
                Color.FromRgb(0x5E, 0x59, 0x51),
                Color.FromRgb(0xF0, 0xED, 0xE7),
                Color.FromRgb(0x45, 0x40, 0x38)),

            ["Научпоп"] = new(
                Color.FromRgb(0xDC, 0xE6, 0xE3),
                Color.FromRgb(0x1E, 0x34, 0x2F),
                Color.FromRgb(0x4A, 0x62, 0x5C),
                Color.FromRgb(0xEB, 0xF1, 0xEF),
                Color.FromRgb(0x2B, 0x4B, 0x43)),

            ["История"] = new(
                Color.FromRgb(0xE9, 0xDF, 0xD3),
                Color.FromRgb(0x39, 0x29, 0x1D),
                Color.FromRgb(0x6A, 0x56, 0x47),
                Color.FromRgb(0xF2, 0xEC, 0xE5),
                Color.FromRgb(0x52, 0x3B, 0x29)),

            ["Психология"] = new(
                Color.FromRgb(0xE3, 0xE2, 0xEC),
                Color.FromRgb(0x28, 0x26, 0x3B),
                Color.FromRgb(0x56, 0x53, 0x6C),
                Color.FromRgb(0xEE, 0xED, 0xF4),
                Color.FromRgb(0x3E, 0x3A, 0x5A)),

            ["Биография"] = new(
                Color.FromRgb(0xE1, 0xE7, 0xDF),
                Color.FromRgb(0x26, 0x33, 0x23),
                Color.FromRgb(0x53, 0x61, 0x4F),
                Color.FromRgb(0xED, 0xF1, 0xEC),
                Color.FromRgb(0x39, 0x4C, 0x35)),
        };

        private static readonly GenrePalette DefaultPalette = new(
            Color.FromRgb(0xE9, 0xE7, 0xE2),
            Color.FromRgb(0x28, 0x26, 0x23),
            Color.FromRgb(0x5E, 0x5A, 0x54),
            Color.FromRgb(0xF1, 0xEF, 0xEB),
            Color.FromRgb(0x47, 0x43, 0x3E));

        /// <summary>Возвращает палитру для переданного названия жанра.</summary>
        public static GenrePalette Get(string? genre)
        {
            if (string.IsNullOrWhiteSpace(genre))
                return DefaultPalette;

            return Map.TryGetValue(genre.Trim(), out var palette) ? palette : DefaultPalette;
        }
    }

    /// <summary>Конвертер названия жанра в плоский цвет фона обложки-заглушки.</summary>
    public class GenreToCoverFillConverter : IValueConverter
    {
        public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
            => GenrePalette.Get(value as string).CoverFill;

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => Binding.DoNothing;
    }

    /// <summary>Конвертер названия жанра в цвет заголовка на обложке-заглушке.</summary>
    public class GenreToCoverInkConverter : IValueConverter
    {
        public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
            => GenrePalette.Get(value as string).CoverInk;

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => Binding.DoNothing;
    }

    /// <summary>Конвертер названия жанра в цвет подписи автора на обложке-заглушке.</summary>
    public class GenreToCoverMutedInkConverter : IValueConverter
    {
        public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
            => GenrePalette.Get(value as string).CoverMutedInk;

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => Binding.DoNothing;
    }

    /// <summary>Конвертер названия жанра в фон метки жанра.</summary>
    public class GenreToTagBackgroundConverter : IValueConverter
    {
        public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
            => GenrePalette.Get(value as string).TagBackground;

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => Binding.DoNothing;
    }

    /// <summary>Конвертер названия жанра в цвет текста метки жанра.</summary>
    public class GenreToTagForegroundConverter : IValueConverter
    {
        public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
            => GenrePalette.Get(value as string).TagForeground;

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => Binding.DoNothing;
    }
}
