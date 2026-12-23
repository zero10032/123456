using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace BookCatalog.Models
{
    /// <summary>
    /// Реактивная модель автора книги.
    /// Реализует <see cref="INotifyPropertyChanged"/>, чтобы изменения имени или фамилии
    /// мгновенно отражались во всех привязанных элементах WPF-интерфейса (карточках,
    /// таблице и панели инспектора), включая вычисляемые свойства <see cref="FullName"/>
    /// и <see cref="Initials"/>.
    /// </summary>
    public class Author : INotifyPropertyChanged
    {
        /// <summary>
        /// Событие уведомления системы привязки данных об изменении свойства.
        /// </summary>
        public event PropertyChangedEventHandler? PropertyChanged;

        // Внутренние поля для хранения значений и проверки фактического изменения (dirty-check).
        private int _id;
        private string _firstName = string.Empty;
        private string _lastName = string.Empty;

        /// <summary>
        /// Уникальный числовой идентификатор автора в каталоге.
        /// Присваивается автоматически сервисом <see cref="Services.BookManager"/> при добавлении.
        /// </summary>
        public int Id
        {
            get => _id;
            set
            {
                if (_id != value)
                {
                    _id = value;
                    OnPropertyChanged();
                }
            }
        }

        /// <summary>
        /// Имя автора. Автоматически очищается от начальных и конечных пробелов.
        /// </summary>
        public string FirstName
        {
            get => _firstName;
            set
            {
                // Нормализуем строку, чтобы исключить null и случайные пробелы по краям.
                string normalized = value?.Trim() ?? string.Empty;
                if (_firstName != normalized)
                {
                    _firstName = normalized;
                    OnPropertyChanged();
                    // Уведомляем зависимые вычисляемые свойства, чтобы UI обновил отображение.
                    OnPropertyChanged(nameof(FullName));
                    OnPropertyChanged(nameof(Initials));
                }
            }
        }

        /// <summary>
        /// Фамилия автора. Автоматически очищается от начальных и конечных пробелов.
        /// </summary>
        public string LastName
        {
            get => _lastName;
            set
            {
                string normalized = value?.Trim() ?? string.Empty;
                if (_lastName != normalized)
                {
                    _lastName = normalized;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(FullName));
                    OnPropertyChanged(nameof(Initials));
                }
            }
        }

        /// <summary>
        /// Полное имя автора (имя и фамилия через пробел).
        /// Помечено <see cref="JsonIgnoreAttribute"/>, чтобы не дублировать вычисляемые
        /// данные в файле books.json и сохранять единый источник истины.
        /// </summary>
        [JsonIgnore]
        public string FullName => $"{FirstName} {LastName}".Trim();

        /// <summary>
        /// Инициалы автора в верхнем регистре (используются в миниатюре таблицы,
        /// когда у книги ещё не загружена пользовательская обложка).
        /// </summary>
        [JsonIgnore]
        public string Initials
        {
            get
            {
                char first = !string.IsNullOrEmpty(FirstName) ? char.ToUpperInvariant(FirstName[0]) : '\0';
                char last = !string.IsNullOrEmpty(LastName) ? char.ToUpperInvariant(LastName[0]) : '\0';

                if (first != '\0' && last != '\0')
                    return $"{first}{last}";
                if (first != '\0')
                    return first.ToString();
                if (last != '\0')
                    return last.ToString();

                // Безопасный символ-заглушка при полностью пустых полях.
                return "?";
            }
        }

        /// <summary>
        /// Конструктор по умолчанию, явно указанный для корректной десериализации
        /// средствами <c>System.Text.Json</c>.
        /// </summary>
        [JsonConstructor]
        public Author()
        {
        }

        /// <summary>
        /// Создаёт экземпляр автора с заданным идентификатором, именем и фамилией.
        /// </summary>
        /// <param name="id">Идентификатор автора (0 для нового несохранённого автора).</param>
        /// <param name="firstName">Имя автора.</param>
        /// <param name="lastName">Фамилия автора.</param>
        public Author(int id, string firstName, string lastName)
        {
            _id = id;
            _firstName = firstName?.Trim() ?? string.Empty;
            _lastName = lastName?.Trim() ?? string.Empty;
        }

        /// <summary>
        /// Создаёт независимую копию объекта автора (защищает исходную запись
        /// от нежелательных мутаций до подтверждения редактирования).
        /// </summary>
        /// <returns>Новый экземпляр <see cref="Author"/> с теми же данными.</returns>
        public Author Clone() => new Author(Id, FirstName, LastName);

        /// <summary>
        /// Возвращает строковое представление автора (его полное имя).
        /// </summary>
        public override string ToString() => FullName;

        /// <summary>
        /// Генерирует событие <see cref="PropertyChanged"/> для указанного свойства.
        /// </summary>
        /// <param name="propertyName">Имя изменённого свойства (подставляется компилятором).</param>
        protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
