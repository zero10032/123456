# BookCatalog — Liquid Glass (.NET 10 WPF)

Современный менеджер книжной коллекции на **WPF (.NET 10)** с дизайном **Liquid Glass**, поддержкой загрузки собственных обложек, рейтингом, заметками, статистикой чтения и переключением режимов стеклянного фона окна (**Аврора / Акрил / Mica**).

## Структура проекта

```text
BookCatalog/
├── BookCatalog.slnx
└── BookCatalog/
    ├── App.xaml / App.xaml.cs          # Точка входа, подключение темы, глобальный перехват ошибок
    ├── AssemblyInfo.cs
    ├── BookCatalog.csproj              # net10.0-windows, UseWPF=true, автокопирование Data\books.json
    ├── Converters/
    │   └── Converters.cs               # Конвертеры обложек, жанров, статусов, звёздного рейтинга
    ├── Data/
    │   ├── JsonBookStorage.cs          # Атомарное UTF-8 хранилище с резервным копированием при ошибках
    │   └── books.json                  # Стартовая коллекция книг
    ├── Helpers/
    │   ├── DragDropHelper.cs           # Общий helper для Drag & Drop изображений
    │   ├── GlassBackdropHelper.cs      # GPU-ускоренный VisualBrush + BlurEffect без рекурсии
    │   └── WindowBlurHelper.cs         # Нативный DWM Windows 11 Acrylic/Mica + Windows 10 fallback
    ├── Interfaces/
    │   └── IBookStorage.cs             # Контракт хранилища
    ├── Models/
    │   ├── Author.cs                   # Реактивная модель автора (INotifyPropertyChanged)
    │   └── Book.cs                     # Реактивная модель книги (обложка, описание, рейтинг 0–5)
    ├── Services/
    │   ├── BookManager.cs              # CRUD, поиск, фильтрация, live-статистика, автосохранение
    │   └── CoverImageService.cs        # Валидация, импорт, кэш BitmapImage, очистка неиспользуемых обложек
    ├── Themes/
    │   ├── Colors.xaml                 # Палитра, градиенты, specular-блики, тени, размытие
    │   ├── Converters.xaml             # Экземпляры конвертеров
    │   ├── Controls.xaml               # Кастомные шаблоны всех контролов (Zero Aero fallback)
    │   └── LiquidGlassTheme.xaml       # Единая точка подключения словарей темы
    └── Views/
        ├── MainWindow.xaml(.cs)        # Карточки / таблица, поиск, фильтры, сортировка, инспектор
        ├── AddEditBookWindow.xaml(.cs) # Добавление/редактирование с загрузкой обложки и звёздами
        └── GlassMessageDialog.xaml(.cs)# Стеклянные модальные диалоги вместо системного MessageBox
```

## Как реализован эффект Liquid Glass

Сейчас проект использует **встроенный гибридный движок без сторонних NuGet-зависимостей**:
1. **Уровень ОС (DWM):** `Helpers/WindowBlurHelper.cs` вызывает `DwmExtendFrameIntoClientArea` (`-1`) + `DwmSetWindowAttribute(DWMWA_SYSTEMBACKDROP_TYPE)` на Windows 11 22H2+ для настоящего **Acrylic** / **Mica** размытия рабочего стола, включает скруглённые углы (`DWMWCP_ROUND`) и тёмную рамку, а на Windows 10 использует fallback через `SetWindowCompositionAttribute`.
2. **Уровень приложения (GPU Blur):** `Helpers/GlassBackdropHelper.cs` применяет `VisualBrush` + `BlurEffect` к выделенному фоновому слою `AuroraBackdropLayer` (без рекурсии и без размытия текста).
3. **Оптическая проработка XAML:** градиентные specular-блики, преломляющие кромки (`GlassRimBrush` / `GlassRimActiveBrush`), отдельные слои теней для идеально чёткого ClearType-текста.

### Опциональное подключение сторонней библиотеки (на Windows с .NET 10 SDK)

Если позже захочется **настоящую оптическую шейдерную рефракцию / линзовое искажение** в стиле Apple Liquid Glass, можно подключить пакет:

| Пакет NuGet | Что даёт | Компромисс |
|---|---|---|
| **`LiquidGlass.Wpf` `1.0.0`** (`shayann07/liquidglass`) | SkiaSharp-шейдеры с реальной рефракцией и дисперсией | Требует `net10.0-windows10.0.19041.0` + SkiaSharp и ручного захвата backdrop через `VisualBackdrop.Capture` |
| **`BlurredBackground.WPF` `1.1.0`** (`V4SS3UR`) | Attached property `EnableBlur` для размытия за любым `Border` | Возможны просадки FPS при быстром скролле/ресайзе |
| **`MicaWPF`** | Обёртка `MicaWindow` для Windows 11 Mica/Acrylic | Повторяет то, что уже делает `WindowBlurHelper.cs` |
| **`WPF-UI` `4.3.0`** (`lepoco/wpfui`) | Полный набор контролов Windows 11 Fluent 2 | Заменяет кастомный стиль Liquid Glass на стандартный Win11 Fluent |

## Запуск на Windows

Требуется **.NET 10 SDK** (Visual Studio 2026 / Rider / CLI):

```powershell
dotnet run --project BookCatalog/BookCatalog.csproj
```

