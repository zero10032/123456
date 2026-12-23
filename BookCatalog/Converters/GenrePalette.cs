using System;
using System.Collections.Generic;
using System.Windows.Media;
using BookCatalog.Services;

namespace BookCatalog.Converters
{
    /// <summary>
    /// Неизменяемая палитра однотонных матовых «переплётных» цветов для заглушек обложек
    /// и приглушённых меток жанров. Поддерживает согласованные светлый и тёмный варианты
    /// (все текстовые пары выверены под контрастность WCAG AA ≥ 4,5:1).
    /// Все кисти создаются один раз и замораживаются (<c>Freeze</c>).
    /// </summary>
    public sealed class GenrePalette
    {
        /// <summary>Сплошной цвет тканевой обложки-заглушки.</summary>
        public SolidColorBrush CoverFill { get; }

        /// <summary>Цвет заголовка книги на обложке-заглушке.</summary>
        public SolidColorBrush CoverInk { get; }

        /// <summary>Приглушённый цвет подписи автора на обложке-заглушке.</summary>
        public SolidColorBrush CoverMutedInk { get; }

        /// <summary>Фон текстовой метки жанра в таблице и инспекторе.</summary>
        public SolidColorBrush TagBackground { get; }

        /// <summary>Цвет текста метки жанра.</summary>
        public SolidColorBrush TagForeground { get; }

        private GenrePalette(
            string coverFillHex,
            string coverInkHex,
            string coverMutedInkHex,
            string tagBgHex,
            string tagFgHex)
        {
            CoverFill = Freeze(coverFillHex);
            CoverInk = Freeze(coverInkHex);
            CoverMutedInk = Freeze(coverMutedInkHex);
            TagBackground = Freeze(tagBgHex);
            TagForeground = Freeze(tagFgHex);
        }

        private static SolidColorBrush Freeze(string hex)
        {
            var color = (Color)ColorConverter.ConvertFromString(hex);
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }

        // Светлая палитра матовых книжных переплётов.
        private static readonly Dictionary<string, GenrePalette> LightMap = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Фантастика"] = new("#DFE5EB", "#1E2B38", "#4E5E6E", "#ECF0F4", "#2F4256"),
            ["Фэнтези"]    = new("#E6E2EB", "#2E263A", "#5E556B", "#F0EDF3", "#463B56"),
            ["Детектив"]   = new("#EBE4D6", "#362C1E", "#6B5F4D", "#F2EEE5", "#54442D"),
            ["Роман"]      = new("#ECDFDF", "#3D2324", "#6E4F50", "#F4ECEC", "#5B3335"),
            ["Ужасы"]      = new("#DEDDDA", "#242220", "#57534E", "#ECEBE8", "#3A3734"),
            ["Классика"]   = new("#E8E4DC", "#2B2824", "#5E5951", "#F0EDE7", "#454038"),
            ["Научпоп"]    = new("#DCE6E3", "#1E342F", "#4A625C", "#EBF1EF", "#2B4B43"),
            ["История"]    = new("#E9DFD3", "#39291D", "#6A5647", "#F2ECE5", "#523B29"),
            ["Психология"] = new("#E3E2EC", "#28263B", "#56536C", "#EEEDF4", "#3E3A5A"),
            ["Биография"]  = new("#E1E7DF", "#263323", "#53614F", "#EDF1EC", "#394C35")
        };

        private static readonly GenrePalette LightDefault =
            new("#E9E7E2", "#282623", "#5E5A54", "#F1EFEB", "#47433E");

        // Тёмная палитра глубоких тканевых переплётов, сбалансированная со светлой.
        private static readonly Dictionary<string, GenrePalette> DarkMap = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Фантастика"] = new("#212A33", "#DCE6F0", "#A4B5C6", "#1F2730", "#A8C2DB"),
            ["Фэнтези"]    = new("#292431", "#E5DFEC", "#B3A9C2", "#26212E", "#C3B3D6"),
            ["Детектив"]   = new("#2E281F", "#EDE4D6", "#BCAD97", "#2A251D", "#D4BE9B"),
            ["Роман"]      = new("#322224", "#F0DFE0", "#C4A5A7", "#2D2021", "#E0B0B3"),
            ["Ужасы"]      = new("#262523", "#E6E4DF", "#B0ACA4", "#232220", "#C5C1B9"),
            ["Классика"]   = new("#2B2721", "#EAE4DA", "#B8AFA1", "#27241E", "#CFC4B2"),
            ["Научпоп"]    = new("#1F2D29", "#DCEAE5", "#A1B9B1", "#1D2926", "#9EC9BA"),
            ["История"]    = new("#2F261F", "#EEE1D6", "#BFA997", "#2B231D", "#D6B89E"),
            ["Психология"] = new("#252433", "#E0DFEE", "#ABA9C4", "#22212E", "#B8B5DB"),
            ["Биография"]  = new("#232C22", "#DFE9DD", "#A6B8A3", "#20281F", "#A9C9A4")
        };

        private static readonly GenrePalette DarkDefault =
            new("#262521", "#E8E5DF", "#B3AEA5", "#23221F", "#C6C1B8");

        /// <summary>
        /// Возвращает палитру для указанного жанра и активной темы оформления.
        /// </summary>
        public static GenrePalette Get(string? genre, AppTheme theme)
        {
            var map = theme == AppTheme.Dark ? DarkMap : LightMap;
            var fallback = theme == AppTheme.Dark ? DarkDefault : LightDefault;

            if (string.IsNullOrWhiteSpace(genre))
                return fallback;

            return map.TryGetValue(genre.Trim(), out var palette) ? palette : fallback;
        }

        /// <summary>
        /// Возвращает конкретную кисть палитры по имени слота.
        /// </summary>
        public SolidColorBrush GetSlot(string? slot) => slot switch
        {
            "CoverInk" => CoverInk,
            "CoverMutedInk" => CoverMutedInk,
            "TagBackground" => TagBackground,
            "TagForeground" => TagForeground,
            _ => CoverFill
        };
    }
}
