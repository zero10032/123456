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
    /// Преобразует строковый путь к обложке книги в декодированный <see cref="System.Windows.Media.Imaging.BitmapImage"/>.
    /// Ширина декодирования может передаваться через <c>ConverterParameter</c> (например, 120 для таблицы,
    /// 360 для карточек, 540 для панели инспектора).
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

        // Односторонняя привязка: обратное преобразование не требуется.
        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => Binding.DoNothing;
    }

    /// <summary>
    /// Преобразует логическое значение в <see cref="Visibility"/>.
    /// При передаче параметра <c>"Invert"</c> инвертирует логику (удобно для переключения заглушек).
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
    /// Преобразует строку или объект в <see cref="Visibility"/>: непустое значение отображается,
    /// пустое скрывается (<see cref="Visibility.Collapsed"/>). Поддерживает параметр <c>"Invert"</c>.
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
    /// Форматирует целочисленную оценку (0–5) в строку из символов звёзд (например, <c>★★★★☆</c>)
    /// либо тире «—» при отсутствии оценки.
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
    /// Возвращает цвет текста/индикатора статуса чтения: изумрудный для прочитанных книг,
    /// голубой для книг «В планах». Кисти заморожены (Freeze) для повторного использования без аллокаций.
    /// </summary>
    public class ReadStatusToForegroundConverter : IValueConverter
    {
        private static readonly SolidColorBrush ReadBrush = CreateFrozenBrush(0xFF, 0x6E, 0xE7, 0xB7);
        private static readonly SolidColorBrush UnreadBrush = CreateFrozenBrush(0xFF, 0x93, 0xC5, 0xFD);

        public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
            => value is true ? ReadBrush : UnreadBrush;

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => Binding.DoNothing;

        private static SolidColorBrush CreateFrozenBrush(byte a, byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            brush.Freeze();
            return brush;
        }
    }

    /// <summary>
    /// Возвращает полупрозрачный цвет фона бейджа статуса чтения.
    /// </summary>
    public class ReadStatusToBackgroundConverter : IValueConverter
    {
        private static readonly SolidColorBrush ReadBg = CreateFrozenBrush(0x28, 0x10, 0xB9, 0x81);
        private static readonly SolidColorBrush UnreadBg = CreateFrozenBrush(0x24, 0x38, 0xBD, 0xF8);

        public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
            => value is true ? ReadBg : UnreadBg;

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => Binding.DoNothing;

        private static SolidColorBrush CreateFrozenBrush(byte a, byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            brush.Freeze();
            return brush;
        }
    }

    /// <summary>
    /// Возвращает цвет рамки бейджа статуса чтения.
    /// </summary>
    public class ReadStatusToBorderConverter : IValueConverter
    {
        private static readonly SolidColorBrush ReadBorder = CreateFrozenBrush(0x66, 0x6E, 0xE7, 0xB7);
        private static readonly SolidColorBrush UnreadBorder = CreateFrozenBrush(0x55, 0x93, 0xC5, 0xFD);

        public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
            => value is true ? ReadBorder : UnreadBorder;

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => Binding.DoNothing;

        private static SolidColorBrush CreateFrozenBrush(byte a, byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            brush.Freeze();
            return brush;
        }
    }

    /// <summary>
    /// Неизменяемая цветовая палитра для конкретного литературного жанра:
    /// акцентный цвет текста, фон и рамка бейджа, а также градиент заглушки обложки.
    /// Все кисти создаются один раз при инициализации типа и замораживаются (<c>Freeze</c>).
    /// </summary>
    public class GenrePalette
    {
        /// <summary>Цвет акцента для текста бейджа жанра.</summary>
        public SolidColorBrush Accent { get; }

        /// <summary>Полупрозрачный фон бейджа жанра.</summary>
        public SolidColorBrush BadgeBackground { get; }

        /// <summary>Полупрозрачная рамка бейджа жанра.</summary>
        public SolidColorBrush BadgeBorder { get; }

        /// <summary>Градиентная заливка постера-заглушки при отсутствии загруженной обложки.</summary>
        public LinearGradientBrush PosterGradient { get; }

        public GenrePalette(Color accent, Color start, Color mid, Color end)
        {
            Accent = Freeze(new SolidColorBrush(accent));
            BadgeBackground = Freeze(new SolidColorBrush(Color.FromArgb(0x28, accent.R, accent.G, accent.B)));
            BadgeBorder = Freeze(new SolidColorBrush(Color.FromArgb(0x5C, accent.R, accent.G, accent.B)));

            var grad = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 1)
            };
            grad.GradientStops.Add(new GradientStop(start, 0.0));
            grad.GradientStops.Add(new GradientStop(mid, 0.55));
            grad.GradientStops.Add(new GradientStop(end, 1.0));
            grad.Freeze();
            PosterGradient = grad;
        }

        private static SolidColorBrush Freeze(SolidColorBrush b)
        {
            b.Freeze();
            return b;
        }

        // Регистронезависимый словарь палитр для стандартных жанров каталога.
        private static readonly Dictionary<string, GenrePalette> Map = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Фантастика"] = new(
                Color.FromRgb(0x7D, 0xD3, 0xFC),
                Color.FromArgb(0xCC, 0x0C, 0x4A, 0x6E),
                Color.FromArgb(0xCC, 0x1D, 0x4E, 0xD8),
                Color.FromArgb(0xCC, 0x0F, 0x17, 0x2A)),

            ["Фэнтези"] = new(
                Color.FromRgb(0xC4, 0xB5, 0xFD),
                Color.FromArgb(0xCC, 0x4C, 0x1D, 0x95),
                Color.FromArgb(0xCC, 0x6D, 0x28, 0xD9),
                Color.FromArgb(0xCC, 0x1E, 0x1B, 0x4B)),

            ["Детектив"] = new(
                Color.FromRgb(0xFC, 0xD3, 0x4D),
                Color.FromArgb(0xCC, 0x78, 0x35, 0x0F),
                Color.FromArgb(0xCC, 0x33, 0x41, 0x55),
                Color.FromArgb(0xCC, 0x0F, 0x17, 0x2A)),

            ["Роман"] = new(
                Color.FromRgb(0xFD, 0xA4, 0xAF),
                Color.FromArgb(0xCC, 0x88, 0x13, 0x37),
                Color.FromArgb(0xCC, 0x9D, 0x17, 0x4D),
                Color.FromArgb(0xCC, 0x1F, 0x10, 0x2B)),

            ["Ужасы"] = new(
                Color.FromRgb(0xFC, 0xA5, 0xA5),
                Color.FromArgb(0xCC, 0x45, 0x0A, 0x0A),
                Color.FromArgb(0xCC, 0x7F, 0x1D, 0x1D),
                Color.FromArgb(0xCC, 0x09, 0x0D, 0x16)),

            ["Классика"] = new(
                Color.FromRgb(0xE2, 0xE8, 0xF0),
                Color.FromArgb(0xCC, 0x33, 0x41, 0x55),
                Color.FromArgb(0xCC, 0x47, 0x55, 0x69),
                Color.FromArgb(0xCC, 0x0F, 0x17, 0x2A)),

            ["Научпоп"] = new(
                Color.FromRgb(0x5E, 0xEA, 0xD4),
                Color.FromArgb(0xCC, 0x11, 0x5E, 0x59),
                Color.FromArgb(0xCC, 0x0E, 0x74, 0x90),
                Color.FromArgb(0xCC, 0x0B, 0x19, 0x26)),

            ["История"] = new(
                Color.FromRgb(0xFB, 0xBF, 0x24),
                Color.FromArgb(0xCC, 0x71, 0x3F, 0x12),
                Color.FromArgb(0xCC, 0x44, 0x40, 0x3C),
                Color.FromArgb(0xCC, 0x1C, 0x19, 0x17)),

            ["Психология"] = new(
                Color.FromRgb(0xF0, 0xAB, 0xFC),
                Color.FromArgb(0xCC, 0x70, 0x1A, 0x75),
                Color.FromArgb(0xCC, 0x4F, 0x46, 0xE5),
                Color.FromArgb(0xCC, 0x13, 0x16, 0x29)),

            ["Биография"] = new(
                Color.FromRgb(0x86, 0xEF, 0xAC),
                Color.FromArgb(0xCC, 0x14, 0x53, 0x2D),
                Color.FromArgb(0xCC, 0x15, 0x5E, 0x75),
                Color.FromArgb(0xCC, 0x0F, 0x17, 0x2A)),
        };

        // Резервная палитра для пользовательских или неизвестных жанров.
        private static readonly GenrePalette DefaultPalette = new(
            Color.FromRgb(0x93, 0xC5, 0xFD),
            Color.FromArgb(0xCC, 0x1E, 0x29, 0x3B),
            Color.FromArgb(0xCC, 0x33, 0x41, 0x55),
            Color.FromArgb(0xCC, 0x0F, 0x17, 0x2A));

        /// <summary>Возвращает палитру для переданного названия жанра.</summary>
        public static GenrePalette Get(string? genre)
        {
            if (string.IsNullOrWhiteSpace(genre))
                return DefaultPalette;

            return Map.TryGetValue(genre.Trim(), out var palette) ? palette : DefaultPalette;
        }
    }

    /// <summary>Конвертер названия жанра в акцентную кисть текста бейджа.</summary>
    public class GenreToAccentBrushConverter : IValueConverter
    {
        public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
            => GenrePalette.Get(value as string).Accent;

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => Binding.DoNothing;
    }

    /// <summary>Конвертер названия жанра в кисть фона бейджа.</summary>
    public class GenreToBadgeBackgroundConverter : IValueConverter
    {
        public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
            => GenrePalette.Get(value as string).BadgeBackground;

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => Binding.DoNothing;
    }

    /// <summary>Конвертер названия жанра в кисть рамки бейджа.</summary>
    public class GenreToBadgeBorderConverter : IValueConverter
    {
        public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
            => GenrePalette.Get(value as string).BadgeBorder;

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => Binding.DoNothing;
    }

    /// <summary>Конвертер названия жанра в градиент постера-заглушки при отсутствии обложки.</summary>
    public class GenreToPosterGradientConverter : IValueConverter
    {
        public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
            => GenrePalette.Get(value as string).PosterGradient;

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => Binding.DoNothing;
    }

    /// <summary>Возвращает подпись действия для переключения статуса прочтения на противоположный.</summary>
    public class InverseReadToLabelConverter : IValueConverter
    {
        public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
            => value is true ? "Отметить как непрочитанную" : "Отметить как прочитанную";

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => Binding.DoNothing;
    }
}
