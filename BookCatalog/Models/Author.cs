using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace BookCatalog.Models
{
    public class Author : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        private int _id;
        private string _firstName = string.Empty;
        private string _lastName = string.Empty;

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

        public string FirstName
        {
            get => _firstName;
            set
            {
                string normalized = value?.Trim() ?? string.Empty;
                if (_firstName != normalized)
                {
                    _firstName = normalized;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(FullName));
                    OnPropertyChanged(nameof(Initials));
                }
            }
        }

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

        [JsonIgnore]
        public string FullName => $"{FirstName} {LastName}".Trim();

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
                return "?";
            }
        }

        [JsonConstructor]
        public Author()
        {
        }

        public Author(int id, string firstName, string lastName)
        {
            _id = id;
            _firstName = firstName?.Trim() ?? string.Empty;
            _lastName = lastName?.Trim() ?? string.Empty;
        }

        public Author Clone() => new Author(Id, FirstName, LastName);

        public override string ToString() => FullName;

        protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
