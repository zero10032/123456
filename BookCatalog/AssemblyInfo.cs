using System.Windows;

// Атрибут сборки ThemeInfo задаёт расположение словарей ресурсов тем для WPF.
// ResourceDictionaryLocation.None — отдельные словари тем Windows (Aero/Luna и т.д.)
// в проекте не используются, так как применяется собственная тема оформления.
// ResourceDictionaryLocation.SourceAssembly — резервный словарь ищется в текущей сборке.
[assembly: ThemeInfo(
    ResourceDictionaryLocation.None,
    ResourceDictionaryLocation.SourceAssembly
)]
