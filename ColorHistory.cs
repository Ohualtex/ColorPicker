using System.Text.Json;

namespace ColorPicker;

internal sealed class ColorHistory
{
    private const int Capacity = 20;
    private readonly string path;
    private readonly List<string> entries = [];

    internal ColorHistory(string path)
    {
        this.path = path;
        try
        {
            string?[] saved = JsonSerializer.Deserialize<string?[]>(File.ReadAllText(path)) ?? [];
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string? entry in saved)
            {
                if (entry is not { Length: 7 } || entry[0] != '#' || !entry.Skip(1).All(Uri.IsHexDigit))
                {
                    continue;
                }

                string hex = entry.ToUpperInvariant();
                if (seen.Add(hex))
                {
                    entries.Add(hex);
                    if (entries.Count == Capacity)
                    {
                        break;
                    }
                }
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            // History remains available for this session if the file cannot be loaded.
        }
    }

    internal IReadOnlyList<string> Entries => entries;

    internal void Remember(string hex)
    {
        entries.Remove(hex);
        entries.Insert(0, hex);
        if (entries.Count > Capacity)
        {
            entries.RemoveAt(Capacity);
        }

        Save();
    }

    internal bool Clear()
    {
        entries.Clear();
        return Save();
    }

    private bool Save()
    {
        string directory = Path.GetDirectoryName(path)!;
        string temporaryPath = Path.Combine(directory, Path.GetRandomFileName());
        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(entries));
            File.Move(temporaryPath, path, overwrite: true);
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            try
            {
                File.Delete(temporaryPath);
            }
            catch (Exception cleanupError) when (cleanupError is IOException or UnauthorizedAccessException)
            {
                // A failed cleanup must not interrupt color picking.
            }

            return false;
        }
    }
}
