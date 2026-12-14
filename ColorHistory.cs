using System.IO;
using System.Text.Json;

namespace ColorPicker;

internal sealed class ColorHistory
{
    private const int Capacity = 20;
    private readonly string path;
    private readonly List<string> entries = [];
    private readonly List<string> pinned = [];

    internal ColorHistory(string legacyPath)
    {
        path = Path.Combine(Path.GetDirectoryName(legacyPath)!, "history-v2.json");
        try
        {
            SavedHistory? saved;
            try
            {
                saved = JsonSerializer.Deserialize<SavedHistory>(File.ReadAllText(path));
            }
            catch (IOException error) when (error is FileNotFoundException or DirectoryNotFoundException)
            {
                saved = new SavedHistory(JsonSerializer.Deserialize<string?[]>(File.ReadAllText(legacyPath)), null);
            }

            pinned.AddRange(ReadColors(saved?.Pinned).Distinct(StringComparer.Ordinal));
            entries.AddRange(ReadColors(saved?.Recent).Except(pinned, StringComparer.Ordinal).Take(Capacity));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            // History remains available for this session if the file cannot be loaded.
        }
    }

    internal IReadOnlyList<string> Entries => entries;
    internal IReadOnlyList<string> Pinned => pinned;

    internal void Remember(string hex)
    {
        if (pinned.Contains(hex))
        {
            return;
        }

        AddRecent(hex);
        Save();
    }

    internal bool Pin(string hex)
    {
        if (!entries.Remove(hex))
        {
            return true;
        }

        pinned.Insert(0, hex);
        return Save();
    }

    internal bool Unpin(string hex)
    {
        if (!pinned.Remove(hex))
        {
            return true;
        }

        AddRecent(hex);
        return Save();
    }

    private void AddRecent(string hex)
    {
        entries.Remove(hex);
        entries.Insert(0, hex);
        if (entries.Count > Capacity)
        {
            entries.RemoveAt(Capacity);
        }
    }

    internal bool Clear()
    {
        entries.Clear();
        return Save();
    }

    private static IEnumerable<string> ReadColors(string?[]? saved)
    {
        foreach (string? entry in saved ?? [])
        {
            if (entry is { Length: 7 } && entry[0] == '#' && entry.Skip(1).All(Uri.IsHexDigit))
            {
                yield return entry.ToUpperInvariant();
            }
        }
    }

    private bool Save()
    {
        string directory = Path.GetDirectoryName(path)!;
        string temporaryPath = Path.Combine(directory, Path.GetRandomFileName());
        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(new SavedHistory([.. entries], [.. pinned])));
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

    private sealed record SavedHistory(string?[]? Recent, string?[]? Pinned);
}
