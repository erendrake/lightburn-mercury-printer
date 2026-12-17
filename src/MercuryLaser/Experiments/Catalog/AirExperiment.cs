using MercuryLaser.Conversion;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;

namespace MercuryLaser.Experiments.Catalog;

/// <summary>Experiment 7: the same squares with the air off and on, to see whether the job switches the air.</summary>
public static class AirExperiment
{
    private const double SquareMm = 20;
    private const double GapMm = 10;
    private static readonly Lazy<Experiment> Self = new(Create);

    private static readonly string[] AirWatchFor =
    [
        "Watch the compressor's pressure gauge while the squares are being filled. Does the needle dip? If you cannot see a gauge, keep a hand on the compressor and feel whether it shakes as it starts up to refill.",
        "Watch the smoke. Does it rise straight up, or get pushed sideways?",
        "Afterwards, look at the wood next to the squares for a brown stain. Is there less of it than on the other job?",
    ];

    /// <summary>Builds the experiment.</summary>
    public static Experiment Create() => new(
        7, ExperimentGroup.MeasuringTheMachine, "Does the air turn on?",
        "The air comes from an outside compressor; the old driver switched it per job (RS value) with the supply unchanged, so the laser opens a valve of its own. " +
        "Step 2: three fill squares with RS0. Step 3: the same with RS65535. Step 4: two squares on pens 1 and 2, pen 2 with air off (RS65533, since unused pens keep their bits; " +
        "this tells whether air is per pen, which LightBurn's per-layer Air Assist would need). Steps 5 and 6, cardboard, low power: an outline with RS0 then, as a separate job, RS65535; " +
        "expected the same, since there is no command for air during line work. Skip them if steps 2 and 3 looked the same.",
        false,
        [
            new ExperimentParameter("power", "Power of the squares", ParameterUnit.Power, [30], 1, 100),
            new ExperimentParameter("speed", "Speed of the squares", ParameterUnit.Speed, [50], 1, 90),
            new ExperimentParameter("linePower", "Power of the outline on cardboard", ParameterUnit.Power, [15], 1, 40),
            new ExperimentParameter("lineSpeed", "Speed of the outline on cardboard", ParameterUnit.Speed, [10], 1, 90),
        ],
        [
            new ExperimentStep(
                "Get the air ready",
                "The air compressor",
                [
                    "Switch the compressor on and wait until it has filled up and stopped running.",
                    "Find the pressure gauge on the compressor and look at where the needle sits. If you cannot find a gauge, put a hand on the compressor so you can feel it start up again.",
                ],
                ["The needle should be steady at its top. Nothing is sent in this step."],
                null,
                null,
                "No job. The gauge needle or the compressor kicking on is how steps 2 to 4 are read without relying on hearing."),
            AirStep("Squares with the air off", "AirOff", 0, "2", "A piece of plain wood, flat and held down",
                "Three squares, all pens air off (RS0)."),
            AirStep("Squares with the air on", "AirOn", 65535, "3", "A piece of plain wood, flat and held down. Use a new piece, or one with a clean part you can slide to the front left.",
                "The same three squares, RS65535 as the old driver writes it."),
            new ExperimentStep(
                "Two squares, the air on for only the first",
                "A piece of plain wood, flat and held down. Use a new piece, or one with a clean part you can slide to the front left.",
                [
                    "Put the wood on the table at the front left, on a clean part, so the squares do not land on earlier burns.",
                    "Write the number 4 on the wood in pencil.",
                    "Send the job and press Start on the laser.",
                ],
                [
                    "Two squares are filled in. Watch the gauge needle, the compressor, the smoke and the stain on each square separately.",
                    "Tell Chris which square, if either, had the air on.",
                ],
                context => BuildSquares(context, 4, "AirOne", 2, mask: null, secondAirOff: true),
                ["If it smokes a lot or catches fire, press Stop on the laser and tell Chris."],
                "Pen 1 air on, pen 2 air off (RS65533). Tells whether air is per pen."),
            LineStep("Outline with the air off", "LineOff", 5, 0, "If the squares with the air off and the squares with the air on looked the same, skip this step and the next one.", "A piece of cardboard, flat and held down",
                "Outline only, RS0."),
            LineStep("Outline with the air on", "LineOn", 6, 65535, "If you skipped the last step, skip this one too.", "A new piece of cardboard, or one with a clean part you can slide to the front left.",
                "The same outline as a separate job, RS65535. Expected identical to the last step: there is no command for air during line work."),
        ]);

    private static ExperimentStep AirStep(string title, string word, int mask, string number, string material, string forChris) => new(
        title,
        material,
        [
            "Put the wood on the table at the front left, on a clean part, with the compressor still on.",
            $"Write the number {number} on the wood in pencil.",
            "Send the job and press Start on the laser.",
        ],
        AirWatchFor,
        context => BuildSquares(context, mask == 0 ? 2 : 3, word, 3, mask, secondAirOff: false),
        ["If it smokes a lot or catches fire, press Stop on the laser and tell Chris."],
        forChris);

    private static ExperimentStep LineStep(string title, string word, int step, int mask, string skip, string material, string forChris) => new(
        title,
        material,
        [
            skip,
            "Put the cardboard on the table at the front left, on a clean part, with the compressor still on.",
            $"Write the number {step} on the cardboard in pencil.",
            "Send the job and press Start on the laser.",
        ],
        [
            "An outline is drawn. Watch the gauge needle and the smoke as before.",
            "Both outline jobs should look the same. Tell Chris if they do not.",
        ],
        context => BuildOutline(context, step, word, mask),
        ["If it smokes a lot or catches fire, press Stop on the laser and tell Chris."],
        forChris);

    private static LaserJob BuildSquares(ExperimentContext context, int step, string word, int count, int? mask, bool secondAirOff)
    {
        double power = context.Values.One("power");
        double speed = context.Values.One("speed");
        double widthMm = count * SquareMm + (count - 1) * GapMm;
        Point2 corner = ExperimentLayout.FrontLeftMm(context.Settings, widthMm, SquareMm);

        List<PenWork> pens = [];
        for (int i = 0; i < count; i++)
        {
            double left = corner.X + i * (SquareMm + GapMm);
            PenWork pen = new()
            {
                Name = $"Square {i + 1}", Detail = "Fill", Power = power, Speed = speed,
                AirWhileEngraving = !(secondAirOff && i == 1),
            };
            pen.Fills.Add(new FillRegion([ExperimentShapes.Rectangle(context.Settings, left, corner.Y, SquareMm, SquareMm)], EvenOdd: false));
            pens.Add(pen);
        }
        JobOptions? options = mask is int m ? new JobOptions { AirMask = m } : null;
        return JobBuilder.Build(context.Settings, Self.Value.JobName(step, word), pens, [], allowMove: false, options: options);
    }

    private static LaserJob BuildOutline(ExperimentContext context, int step, string word, int mask)
    {
        Point2 corner = ExperimentLayout.FrontLeftMm(context.Settings, SquareMm, SquareMm);
        PenWork pen = ExperimentShapes.OutlineBox(context.Settings, "Outline", context.Values.One("linePower"), context.Values.One("lineSpeed"),
            corner.X, corner.Y, SquareMm, SquareMm);
        return JobBuilder.Build(context.Settings, Self.Value.JobName(step, word), [pen], [], allowMove: false,
            options: new JobOptions { AirMask = mask });
    }
}
