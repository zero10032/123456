using System;
using System.IO;
using System.Windows;

namespace BookCatalog.Helpers
{
    public static class DragDropHelper
    {
        public static bool TryGetSingleFile(DragEventArgs e, out string? filePath)
        {
            filePath = null;

            if (e?.Data == null || !e.Data.GetDataPresent(DataFormats.FileDrop))
                return false;

            if (e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
            {
                string candidate = files[0];
                if (!string.IsNullOrWhiteSpace(candidate) && File.Exists(candidate))
                {
                    filePath = candidate;
                    return true;
                }
            }

            return false;
        }
    }
}

