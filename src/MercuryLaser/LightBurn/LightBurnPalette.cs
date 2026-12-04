using MercuryLaser.Geometry;

namespace MercuryLaser.LightBurn;

/// <summary>
/// The colors LightBurn gives its layers. They are fixed: layer 00 is always black,
/// 02 always red, and so on, so a layer's number is enough to know its color.
///
/// Layers 00, 02 and 03 were checked against LightBurn's own output. The rest are the
/// palette as LightBurn publishes it for other drawing programs, not checked here.
/// </summary>
public static class LightBurnPalette
{
    private static readonly Rgb[] Colors =
    [
        new(0x00, 0x00, 0x00), new(0x00, 0x00, 0xFF), new(0xFF, 0x00, 0x00), new(0x00, 0xE0, 0x00),   // 00 to 03
        new(0xD0, 0xD0, 0x00), new(0xFF, 0x80, 0x00), new(0x00, 0xE0, 0xE0), new(0xFF, 0x00, 0xFF),   // 04 to 07
        new(0xB4, 0xB4, 0xB4), new(0x00, 0x00, 0xA0), new(0xA0, 0x00, 0x00), new(0x00, 0xA0, 0x00),   // 08 to 11
        new(0xA0, 0xA0, 0x00), new(0xC0, 0x80, 0x00), new(0x00, 0xA0, 0xFF), new(0xA0, 0x00, 0xA0),   // 12 to 15
        new(0x80, 0x80, 0x80), new(0x7D, 0x87, 0xB9), new(0xBB, 0x77, 0x84), new(0x4A, 0x6F, 0xE3),   // 16 to 19
        new(0xD3, 0x3F, 0x6A), new(0x8C, 0xD7, 0x8C), new(0xF0, 0xB9, 0x8D), new(0xF6, 0xC4, 0xE1),   // 20 to 23
        new(0xFA, 0x9E, 0xD4), new(0x50, 0x0A, 0x78), new(0xB4, 0x5A, 0x00), new(0x00, 0x47, 0x54),   // 24 to 27
        new(0x86, 0xFA, 0x88), new(0xFF, 0xDB, 0x66),                                                 // 28 and 29
        new(0xF3, 0x69, 0x26), new(0x0C, 0x96, 0xD9),                                                 // tool layers T1 and T2
    ];

    /// <summary>How many layers LightBurn has: 30 numbered ones and 2 tool layers.</summary>
    public static int Count => Colors.Length;

    /// <summary>The color of a layer by its number, or null for a number LightBurn does not have.</summary>
    public static Rgb? ColorFor(int layerIndex) =>
        layerIndex >= 0 && layerIndex < Colors.Length ? Colors[layerIndex] : null;
}
