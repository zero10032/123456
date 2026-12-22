using System.Collections.Generic;
using BookCatalog.Models;

namespace BookCatalog.Interfaces
{
    public interface IBookStorage
    {
        void Save(IEnumerable<Book> books);

        List<Book> Load();
    }
}
