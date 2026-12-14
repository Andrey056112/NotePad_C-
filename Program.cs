using System.Text;
using System.Text.Json;

namespace ConsoleNotesApp;

class Program
{
    private const string NotePrefix = "Заметка №";
    private const string NoteExtension = ".txt";
    private const string MetaFileName = "pinned_notes.json";
    private static readonly Encoding Utf8WithBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);

    static void Main()
    {
        Console.OutputEncoding = Encoding.UTF8;
        Console.InputEncoding = Encoding.UTF8;

        string notesDir = Path.Combine(AppContext.BaseDirectory, "Notes");
        Directory.CreateDirectory(notesDir);

        string metaPath = Path.Combine(notesDir, MetaFileName);
        HashSet<string> pinnedFiles = LoadPinnedFiles(metaPath);

        while (true)
        {
            Console.Clear();
            Console.WriteLine("=== ЗАМЕТКИ ===");
            Console.WriteLine($"Папка: {notesDir}\n");

            List<NoteItem> notes = GetSortedNotes(notesDir, pinnedFiles);
            PrintNotesList(notes);

            Console.WriteLine("\nКоманды:");
            Console.WriteLine("  [N]     — открыть и просмотреть заметку №N");
            Console.WriteLine("  [c]     — создать новую заметку (сохранение по Enter)");
            Console.WriteLine("  [e N]   — редактировать заметку №N");
            Console.WriteLine("  [p N]   — закрепить / открепить заметку №N");
            Console.WriteLine("  [d N]   — удалить заметку №N");
            Console.WriteLine("  [q]     — выход");
            Console.Write("\nВыбор: ");

            string? input = Console.ReadLine()?.Trim();
            if (string.IsNullOrEmpty(input))
                continue;

            if (input.Equals("q", StringComparison.OrdinalIgnoreCase))
                break;

            if (input.Equals("c", StringComparison.OrdinalIgnoreCase))
            {
                CreateNote(notesDir);
                continue;
            }

            string[] parts = input.Split(' ', StringSplitOptions.RemoveEmptyEntries);

            if (parts.Length == 2 && parts[0].Equals("e", StringComparison.OrdinalIgnoreCase) && int.TryParse(parts[1], out int editNum))
            {
                EditNote(notes, editNum);
                continue;
            }

            if (parts.Length == 2 && parts[0].Equals("p", StringComparison.OrdinalIgnoreCase) && int.TryParse(parts[1], out int pinNum))
            {
                TogglePin(notes, pinNum, pinnedFiles, metaPath);
                continue;
            }

            if (parts.Length == 2 && parts[0].Equals("d", StringComparison.OrdinalIgnoreCase) && int.TryParse(parts[1], out int deleteNum))
            {
                DeleteNote(notes, deleteNum, pinnedFiles, metaPath);
                continue;
            }

            if (parts.Length == 1 && int.TryParse(parts[0], out int viewNum))
            {
                ViewNote(notes, viewNum);
            }
        }
    }

    private static List<NoteItem> GetSortedNotes(string notesDir, HashSet<string> pinnedFiles)
    {
        return Directory.GetFiles(notesDir, $"{NotePrefix}*{NoteExtension}")
            .Select(path => new
            {
                Path = path,
                FileName = Path.GetFileName(path),
                Number = TryExtractNumber(Path.GetFileNameWithoutExtension(path))
            })
            .Where(x => x.Number.HasValue)
            .Select(x => new NoteItem
            {
                Number = x.Number!.Value,
                FileName = x.FileName,
                FullPath = x.Path,
                IsPinned = pinnedFiles.Contains(x.FileName)
            })
            .OrderByDescending(n => n.IsPinned)
            .ThenBy(n => n.Number)
            .ToList();
    }

    private static int? TryExtractNumber(string nameWithoutExt)
    {
        if (!nameWithoutExt.StartsWith(NotePrefix, StringComparison.Ordinal))
            return null;

        string numberPart = nameWithoutExt[NotePrefix.Length..];
        return int.TryParse(numberPart, out int num) ? num : null;
    }

    private static void PrintNotesList(List<NoteItem> notes)
    {
        if (notes.Count == 0)
        {
            Console.WriteLine("Заметок пока нет. Нажмите [c], чтобы создать первую.");
            return;
        }

        foreach (var note in notes)
        {
            string pinBadge = note.IsPinned ? "[ЗАКРЕПЛЕНО] " : "";
            string firstLine = GetFirstLinePreview(note.FullPath);
            Console.WriteLine($"  {pinBadge}№{note.Number} ({note.FileName}) — {firstLine}");
        }
    }

    private static string GetFirstLinePreview(string fullPath)
    {
        try
        {
            string content = File.ReadAllText(fullPath, Utf8WithBom).Trim();
            if (string.IsNullOrEmpty(content))
                return "(пусто)";

            string firstLine = content.Split('\n')[0].Trim();
            return firstLine.Length > 45 ? firstLine[..45] + "..." : firstLine;
        }
        catch
        {
            return "(ошибка чтения)";
        }
    }

    private static void CreateNote(string notesDir)
    {
        Console.Clear();
        int nextNumber = GetNextNoteNumber(notesDir);
        string fileName = $"{NotePrefix}{nextNumber}{NoteExtension}";
        string fullPath = Path.Combine(notesDir, fileName);

        Console.WriteLine($"=== НОВАЯ ЗАМЕТКА: {fileName} ===");
        Console.Write("Введите текст и нажмите Enter: ");

        var sb = new StringBuilder();
        while (true)
        {
            ConsoleKeyInfo keyInfo = Console.ReadKey(intercept: true);

            if (keyInfo.Key == ConsoleKey.Enter)
            {
                Console.WriteLine();
                break;
            }

            if (keyInfo.Key == ConsoleKey.Backspace)
            {
                if (sb.Length > 0)
                {
                    sb.Length--;
                    Console.Write("\b \b");
                }
                continue;
            }

            if (!char.IsControl(keyInfo.KeyChar))
            {
                sb.Append(keyInfo.KeyChar);
                Console.Write(keyInfo.KeyChar);
            }
        }

        string text = sb.ToString();
        if (string.IsNullOrEmpty(text) || text.Equals(":cancel", StringComparison.OrdinalIgnoreCase))
        {
            Console.WriteLine("\nСоздание отменено (текст пуст или введена отмена).");
            Pause();
            return;
        }

        File.WriteAllText(fullPath, text, Utf8WithBom);
        Console.WriteLine($"\nСохранено в файл: {fileName}");
        Pause();
    }

    private static int GetNextNoteNumber(string notesDir)
    {
        var existingNumbers = Directory.GetFiles(notesDir, $"{NotePrefix}*{NoteExtension}")
            .Select(p => TryExtractNumber(Path.GetFileNameWithoutExtension(p)))
            .Where(n => n.HasValue)
            .Select(n => n!.Value)
            .ToList();

        return existingNumbers.Count == 0 ? 1 : existingNumbers.Max() + 1;
    }

    private static void ViewNote(List<NoteItem> notes, int noteNumber)
    {
        var note = notes.FirstOrDefault(n => n.Number == noteNumber);
        if (note is null)
        {
            Console.WriteLine($"\nЗаметка №{noteNumber} не найдена.");
            Pause();
            return;
        }

        Console.Clear();
        string status = note.IsPinned ? " [ЗАКРЕПЛЕНО]" : "";
        Console.WriteLine($"=== {note.FileName}{status} ===\n");
        Console.WriteLine(File.ReadAllText(note.FullPath, Utf8WithBom));
        Console.WriteLine("\n======================================");
        Pause();
    }

    private static void EditNote(List<NoteItem> notes, int noteNumber)
    {
        var note = notes.FirstOrDefault(n => n.Number == noteNumber);
        if (note is null)
        {
            Console.WriteLine($"\nЗаметка №{noteNumber} не найдена.");
            Pause();
            return;
        }

        Console.Clear();
        string currentText = File.ReadAllText(note.FullPath, Utf8WithBom);
        Console.WriteLine($"=== РЕДАКТИРОВАНИЕ: {note.FileName} ===");
        Console.WriteLine($"Текущий текст: {currentText}\n");
        Console.WriteLine("Выберите действие:");
        Console.WriteLine("  [1] — заменить текст полностью");
        Console.WriteLine("  [2] — дописать в конец");
        Console.WriteLine("  [0] — отмена");
        Console.Write("\nВыбор: ");

        string? mode = Console.ReadLine()?.Trim();
        switch (mode)
        {
            case "1":
                Console.Write("Новый текст и Enter: ");
                string? replaced = Console.ReadLine();
                if (replaced is null) return;
                File.WriteAllText(note.FullPath, replaced, Utf8WithBom);
                Console.WriteLine("\nТекст заменён.");
                break;

            case "2":
                Console.Write("Текст для добавления и Enter: ");
                string? appended = Console.ReadLine();
                if (appended is null) return;
                string updated = string.IsNullOrEmpty(currentText)
                    ? appended
                    : $"{currentText} {appended}";
                File.WriteAllText(note.FullPath, updated, Utf8WithBom);
                Console.WriteLine("\nТекст обновлён.");
                break;

            default:
                Console.WriteLine("\nРедактирование отменено.");
                break;
        }

        Pause();
    }

    private static void TogglePin(List<NoteItem> notes, int noteNumber, HashSet<string> pinnedFiles, string metaPath)
    {
        var note = notes.FirstOrDefault(n => n.Number == noteNumber);
        if (note is null)
        {
            Console.WriteLine($"\nЗаметка №{noteNumber} не найдена.");
            Pause();
            return;
        }

        if (pinnedFiles.Remove(note.FileName))
        {
            Console.WriteLine($"\nЗаметка №{noteNumber} откреплена.");
        }
        else
        {
            pinnedFiles.Add(note.FileName);
            Console.WriteLine($"\nЗаметка №{noteNumber} закреплена и перемещена наверх списка.");
        }

        SavePinnedFiles(metaPath, pinnedFiles);
        Pause();
    }

    private static void DeleteNote(List<NoteItem> notes, int noteNumber, HashSet<string> pinnedFiles, string metaPath)
    {
        var note = notes.FirstOrDefault(n => n.Number == noteNumber);
        if (note is null)
        {
            Console.WriteLine($"\nЗаметка №{noteNumber} не найдена.");
            Pause();
            return;
        }

        Console.Write($"\nУдалить файл \"{note.FileName}\"? Введите 'y' для подтверждения: ");
        string? confirm = Console.ReadLine()?.Trim();

        if (!string.Equals(confirm, "y", StringComparison.OrdinalIgnoreCase))
        {
            Console.WriteLine("Удаление отменено.");
            Pause();
            return;
        }

        File.Delete(note.FullPath);

        if (pinnedFiles.Remove(note.FileName))
        {
            SavePinnedFiles(metaPath, pinnedFiles);
        }

        Console.WriteLine($"Файл \"{note.FileName}\" удалён.");
        Pause();
    }

    private static HashSet<string> LoadPinnedFiles(string metaPath)
    {
        if (!File.Exists(metaPath))
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        try
        {
            string json = File.ReadAllText(metaPath, Utf8WithBom);
            var list = JsonSerializer.Deserialize<List<string>>(json);
            return list is null
                ? new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                : new HashSet<string>(list, StringComparer.OrdinalIgnoreCase);
        }
        catch
        {
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }
    }

    private static void SavePinnedFiles(string metaPath, HashSet<string> pinnedFiles)
    {
        string json = JsonSerializer.Serialize(pinnedFiles.OrderBy(x => x).ToList(), new JsonSerializerOptions
        {
            WriteIndented = true
        });
        File.WriteAllText(metaPath, json, Utf8WithBom);
    }

    private static void Pause()
    {
        Console.Write("\nНажмите любую клавишу для продолжения...");
        Console.ReadKey(true);
    }

    private sealed class NoteItem
    {
        public int Number { get; init; }
        public string FileName { get; init; } = string.Empty;
        public string FullPath { get; init; } = string.Empty;
        public bool IsPinned { get; set; }
    }
}
