using System.Text.Json;
using MercuryLaser.Configuration;

namespace MercuryLaser.MaterialTests;

/// <summary>
/// The material tests saved on this computer, and the one last used. A file of its own, so that
/// damage to it cannot take the laser's address and LightBurn's permission along.
/// </summary>
public sealed class MaterialTestStore
{
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    private string _path = AppPaths.Default.MaterialTestsFile;

    /// <summary>The test as it was when the window was last closed. Null the first time.</summary>
    public MaterialTestSpec? Last { get; set; }

    /// <summary>The presets saved by the person.</summary>
    public List<MaterialTestPreset> Saved { get; init; } = [];

    /// <summary>Reads the file. A missing or damaged one just means starting fresh.</summary>
    public static MaterialTestStore Load(string? path = null)
    {
        path ??= AppPaths.Default.MaterialTestsFile;
        MaterialTestStore store = ReadOrNull(path) ?? new MaterialTestStore();
        store._path = path;
        return store;
    }

    /// <summary>The built-in presets, then the saved ones.</summary>
    public IReadOnlyList<MaterialTestPreset> All() => [.. MaterialTestPreset.BuiltIn, .. Saved];

    public static bool IsBuiltIn(string name) => MaterialTestPreset.BuiltIn.Any(p => SameName(p.Name, name));

    /// <summary>Saves a preset, in place of a saved one with the same name.</summary>
    public bool SavePreset(string name, MaterialTestSpec spec)
    {
        name = name.Trim();
        if (name.Length == 0) throw new InvalidOperationException("Give the preset a name.");
        if (IsBuiltIn(name)) throw new InvalidOperationException("That name belongs to a preset that comes with Laser Send. Pick another name.");
        MaterialTestPreset preset = new(name, spec);
        int existing = Saved.FindIndex(p => SameName(p.Name, name));
        if (existing >= 0) Saved[existing] = preset;
        else Saved.Add(preset);
        return Save();
    }

    public bool DeletePreset(string name)
    {
        Saved.RemoveAll(p => SameName(p.Name, name));
        return Save();
    }

    /// <summary>Writes the file. Returns false when it cannot be written.</summary>
    public bool Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            File.WriteAllText(_path, JsonSerializer.Serialize(this, Indented));
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static MaterialTestStore? ReadOrNull(string path)
    {
        try
        {
            MaterialTestStore? store = File.Exists(path) ? JsonSerializer.Deserialize<MaterialTestStore>(File.ReadAllText(path)) : null;
            bool whole = store?.Saved is not null && store.Saved.All(p => p is { Name: not null } && Whole(p.Spec)) && (store.Last is null || Whole(store.Last));
            return whole ? store : null;
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Nothing in it was set to null by hand.</summary>
    private static bool Whole(MaterialTestSpec? spec) =>
        spec is { Title: not null, Rows: not null, Columns: not null, Text: not null, Border: not null };

    private static bool SameName(string a, string b) => string.Equals(a, b.Trim(), StringComparison.CurrentCultureIgnoreCase);
}
