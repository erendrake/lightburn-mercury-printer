namespace MercuryLaser.MaterialTests;

/// <summary>A material test with a name to pick it by.</summary>
public sealed record MaterialTestPreset(string Name, MaterialTestSpec Spec)
{
    /// <summary>
    /// The presets that come with the program. The quick ones need 15 settings for the squares and
    /// one for the text, which is all the laser holds, so they are one job. The big ones take several.
    /// </summary>
    public static IReadOnlyList<MaterialTestPreset> BuiltIn { get; } =
    [
        new("Quick cut test (15 squares)", new MaterialTestSpec
        {
            Rows = new(3, MaterialTestParam.Speed, 5, 25, 10),
            Columns = new(5, MaterialTestParam.Power, 20, 100, 10),
        }),
        new("Quick engrave test (15 squares)", new MaterialTestSpec
        {
            Rows = new(3, MaterialTestParam.Speed, 200, 800, 10),
            Columns = new(5, MaterialTestParam.Power, 10, 50, 10),
            Mode = MaterialTestMode.Fill,
        }),
        new("Cut test (100 squares, LightBurn's numbers)", new MaterialTestSpec()),
        new("Engrave test (81 squares)", new MaterialTestSpec
        {
            Rows = new(9, MaterialTestParam.Speed, 100, 900, 5),
            Columns = new(9, MaterialTestParam.Power, 10, 90, 5),
            Mode = MaterialTestMode.Fill,
        }),
    ];
}
