// MercuryTest - test pattern generator and sender for a GCC LaserPro Mercury (Mercury-1).
//
// Builds a job in the Mercury's own format (see mercury-job-format.md) and
// sends it to the laser's network print server. No printer driver involved.
//
//   MercuryTest make                 write test-pattern.prn and print the legend
//   MercuryTest make --send          the same, then send it to the laser
//   MercuryTest convert <file>       turn a LightBurn project (.lbrn2) or an XPS printout
//                                    (.oxps) into a job
//   MercuryTest convert <file> --send
//   MercuryTest send <file.prn>      send any existing job file as-is
//
// Options:  --config <pattern.json>   -o <output.prn>
//
// The laser does not start on its own. After sending, press Start on its panel.

using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace MercuryTest;

// ---------------------------------------------------------------- settings

public sealed class GridSpec
{
    public double[] Powers { get; set; } = [];
    public double[] Speeds { get; set; } = [];
}

public sealed class CutoutSpec
{
    public bool Enabled { get; set; } = true;
    public double Power { get; set; } = 100;
    public double Speed { get; set; } = 2.0;
}

/// <summary>One laser pen: a drawing color and what the laser does for it.</summary>
public sealed class PenSpec
{
    public string Name { get; set; } = "";
    public string Color { get; set; } = "#000000";
    public double Power { get; set; }
    public double Speed { get; set; }
    public bool Cut { get; set; }        // outlines in this color are cut
    public bool Engrave { get; set; }    // filled shapes in this color are engraved

    public static List<PenSpec> Defaults() =>
    [
        new() { Name = "engrave", Color = "#000000", Power = 40,  Speed = 100, Engrave = true },
        new() { Name = "cut",     Color = "#FF0000", Power = 100, Speed = 2,   Cut = true },
        new() { Name = "score",   Color = "#0000FF", Power = 20,  Speed = 15,  Cut = true },
        new() { Name = "text",    Color = "#00E000", Power = 30,  Speed = 100, Engrave = true },
    ];
}

public sealed class Settings
{
    public string Host { get; set; } = "192.168.1.43";
    public string SendMethod { get; set; } = "lpr";
    public string LprQueue { get; set; } = "PS-XXXXXX-P1";
    public int RawPort { get; set; } = 9100;

    public int Dpi { get; set; } = 500;
    public double OriginXmm { get; set; } = 30;
    public double OriginYmm { get; set; } = 20;
    public double CellMm { get; set; } = 20;
    public double GapMm { get; set; } = 5;
    public double MarginMm { get; set; } = 5;

    public GridSpec Fill { get; set; } = new() { Powers = [20, 40, 60], Speeds = [50, 100] };
    public GridSpec Outline { get; set; } = new() { Powers = [10, 20, 40], Speeds = [5, 15] };
    public CutoutSpec Cutout { get; set; } = new();
    public bool ParkTopRight { get; set; } = true;

    // Used by "convert". The order here is the order things are done: engraving first
    // (in pen order), then cuts (in pen order), so list the outer cut last.
    public List<PenSpec> Pens { get; set; } = PenSpec.Defaults();

    // "convert" placement. By default the printed page's top-left corner is the table's
    // home corner. Set both of these to instead put the drawing's own top-left corner
    // at a fixed spot on the table.
    public double? MoveTopLeftToXmm { get; set; }
    public double? MoveTopLeftToYmm { get; set; }

    // LightBurn files (.lbrn2). These must match the device profile in LightBurn:
    // its workspace size, and which corner LightBurn calls the origin.
    public double WorkspaceWidthMm { get; set; } = Mercury.TableXmm;
    public double WorkspaceHeightMm { get; set; } = Mercury.TableYmm;
    public string LightBurnOrigin { get; set; } = "bottomLeft";

    public static Settings Load(string? path)
    {
        if (path is null)
        {
            string beside = Path.Combine(AppContext.BaseDirectory, "pattern.json");
            if (File.Exists("pattern.json")) path = "pattern.json";
            else if (File.Exists(beside)) path = beside;
            else return new Settings();
        }
        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
        };
        return JsonSerializer.Deserialize<Settings>(File.ReadAllText(path), options)
               ?? throw new InvalidOperationException($"{path} is empty.");
    }
}

// ---------------------------------------------------------------- machine facts

/// <summary>Constants from the driver's GL358_MER.ini and the decoded job format.</summary>
public static class Mercury
{
    public const int Pens = 16;
    public const double TableXmm = 635.0;
    public const double TableYmm = 458.0;
    public static readonly int[] DpiChoices = [1000, 600, 500, 300, 250, 200];

    const int SpeedMax = 1067;   // [MACHINE] SPEED_MAX
    const int Acc = 3;           // [MACHINE] ACC
    const int LenMin = 3;        // [MACHINE] LEN_MIN, mm
    const int LenMax = 24;       // [MACHINE] LEN_MAX, mm
    const int OffsetUm = 1000;   // [MACHINE] OFFSET, 0.001 mm

    /// <summary>Machine X = page X + this. 490 at 500 DPI (matches a real captured job).</summary>
    public static int XOffset(int dpi) => LenMax * dpi * 10 / 254 + dpi * OffsetUm / 25400 - 1;

    /// <summary>
    /// Blank run-up bytes the driver puts on each side of an engraved row. Depends on
    /// the pen's speed. 18 bytes at speed 50.0 and 500 DPI (matches a real captured job).
    /// </summary>
    public static int RasterPadBytes(int vs, int dpi)
    {
        int v = SpeedMax * vs / 1000;
        int d = v * v * 10 / (Acc * 19600);
        int mm = Math.Clamp((d + 5) / 10 + 2, LenMin, LenMax);
        int px = (mm * dpi * 1000 / 2540 + 5) / 10;
        return (px + 7) >> 3;
    }
}

// ---------------------------------------------------------------- job writer

/// <summary>Writes one Mercury job: header, engraved areas, then cuts.</summary>
public sealed class JobWriter
{
    const string Esc = "\x1b";

    readonly MemoryStream _out = new();
    readonly int _dpi;
    readonly int _xOffset;

    int _curX, _curY;          // head position, machine pixels
    int _curPen;
    bool _rasterStarted, _vectorStarted, _finished;

    public JobWriter(int dpi, string name, IReadOnlyList<(int Vs, int Fs)> pens)
    {
        if (!Mercury.DpiChoices.Contains(dpi))
            throw new ArgumentException($"DPI must be one of {string.Join(", ", Mercury.DpiChoices)}.");
        if (pens.Count > Mercury.Pens)
            throw new ArgumentException($"The Mercury has {Mercury.Pens} pens; {pens.Count} requested.");

        _dpi = dpi;
        _xOffset = Mercury.XOffset(dpi);

        string safeName = new(name.Where(c => c >= 32 && c < 127).ToArray());
        Ascii($"{Esc}%N{(safeName.Length > 0 ? safeName : "job")}{Esc}IN;");
        for (int i = 0; i < Mercury.Pens; i++)
        {
            var (vs, fs) = i < pens.Count ? pens[i] : (500, 0);   // unused pens: zero power
            Ascii($"VS{vs};FS{fs};");
        }
        Ascii($"RS65535;PIAuto;IP0,0,2032,2032;SC0,{dpi},0,{dpi};");
    }

    /// <summary>Engrave a solid rectangle. Coordinates are page pixels, top-left origin.</summary>
    public void FillRect(int pen, int vs, int left, int top, int width, int height)
    {
        int stride = (width + 7) / 8;
        var bits = new byte[stride * height];
        for (int r = 0; r < height; r++)
            for (int i = 0; i < width; i++)
                bits[r * stride + i / 8] |= (byte)(0x80 >> (i % 8));
        EngraveBitmap(pen, vs, left, top, width, height, bits);
    }

    /// <summary>
    /// Engrave a 1-bit picture. bits holds height rows of (width + 7) / 8 bytes;
    /// 1 = burn, leftmost pixel = top bit. left and top are page pixels.
    /// </summary>
    public void EngraveBitmap(int pen, int vs, int left, int top, int width, int height, byte[] bits)
    {
        if (_vectorStarted) throw new InvalidOperationException("Engraving must come before cuts.");

        int stride = (width + 7) / 8;
        int pad = Mercury.RasterPadBytes(vs, _dpi);

        for (int r = 0; r < height; r++)
        {
            // Like the old driver: send only from the first to the last byte with anything in it.
            int first = -1, last = -1;
            for (int i = 0; i < stride; i++)
                if (bits[r * stride + i] != 0) { if (first < 0) first = i; last = i; }
            if (first < 0) continue;                                    // blank row: skip it

            int content = last - first + 1;
            int length = (pad + content + pad + 7) / 8 * 8;             // rows are a multiple of 8 bytes
            var row = new byte[length];
            Array.Copy(bits, r * stride + first, row, pad, content);

            int x0 = left + first * 8 + _xOffset - pad * 8;
            if (x0 - 1 < 0)
                throw new InvalidOperationException(
                    "An engraved area is too close to the left edge for its run-up. Move the drawing right.");
            int x1 = x0 + length * 8;
            int y = top + r;

            if (!_rasterStarted)
            {
                Ascii($"PA{x0 - 1},{y};SP{pen};PR1,0;");
                DeviceSetup();
                Ascii($"{Esc}%A;");
                _curX = x0; _curY = y; _curPen = pen;
                _rasterStarted = true;
            }
            SelectPen(pen);

            // Start from whichever end of the row the head is closer to.
            bool fromLeft = Math.Abs(_curX - x0) <= Math.Abs(_curX - x1);
            int startX = fromLeft ? x0 : x1;
            if (startX != _curX || y != _curY)
            {
                Ascii($"PR{startX - _curX},{y - _curY};");
                _curX = startX; _curY = y;
            }

            _out.Write(EncodeRow(fromLeft ? row : Mirror(row)));
            int travel = fromLeft ? length * 8 : -length * 8;
            Ascii($"PR{travel},0;");
            _curX += travel;
        }
    }

    /// <summary>Cut a closed or open path. Coordinates are page pixels, top-left origin.</summary>
    public void CutPath(int pen, IReadOnlyList<(int X, int Y)> points)
    {
        for (int i = 0; i + 1 < points.Count; i++)
        {
            int x1 = points[i].X + _xOffset, y1 = points[i].Y;
            int x2 = points[i + 1].X + _xOffset, y2 = points[i + 1].Y;
            if (x1 == x2 && y1 == y2) continue;

            if (!_vectorStarted)
            {
                _vectorStarted = true;
                if (_rasterStarted)
                {
                    Ascii($"{Esc}%E;");                 // leave raster mode
                }
                else
                {
                    // Cuts with no engraving first. From the driver code; not yet seen in a real job.
                    DeviceSetup();
                    Ascii($"PU;PA{x1},{y1};SP{pen};{Esc}%E;SP{pen};PR;");
                    _curX = x1; _curY = y1; _curPen = pen;
                }
            }
            SelectPen(pen);
            if (x1 != _curX || y1 != _curY)
                Ascii($"PR;PU{x1 - _curX},{y1 - _curY};");
            Ascii($"PD{x2 - x1},{y2 - y1};");
            _curX = x2; _curY = y2;
        }
    }

    /// <summary>End the job. If parkAtPageX is set, the head moves to that page X at the top.</summary>
    public byte[] Finish(int? parkAtPageX)
    {
        if (_finished) throw new InvalidOperationException("Job already finished.");
        if (_rasterStarted && !_vectorStarted) Ascii($"{Esc}%E;");
        Ascii("PU;");
        if (parkAtPageX is int px)
            Ascii($"PR{px + _xOffset - _curX},{1 - _curY};");
        Ascii("PG;");
        _finished = true;
        return _out.ToArray();
    }

    void DeviceSetup() =>
        Ascii($"{Esc}*t{_dpi}R;{Esc}*U200R;{Esc}*U200V;{Esc}*M4300F;{Esc}*b1M;");

    void SelectPen(int pen)
    {
        if (pen == _curPen) return;
        Ascii($"SP{pen};");
        _curPen = pen;
    }

    void Ascii(string s) => _out.Write(Encoding.Latin1.GetBytes(s));

    /// <summary>
    /// One engraved row: ESC*b{n}W, a 2-byte big-endian uncompressed length,
    /// (count, value) pairs, then 00 00.
    /// </summary>
    public static byte[] EncodeRow(byte[] row)
    {
        var body = new List<byte> { (byte)(row.Length >> 8), (byte)row.Length };
        for (int i = 0; i < row.Length;)
        {
            int run = 1;
            while (i + run < row.Length && row[i + run] == row[i] && run < 255) run++;
            body.Add((byte)run);
            body.Add(row[i]);
            i += run;
        }
        body.Add(0);
        body.Add(0);

        byte[] head = Encoding.Latin1.GetBytes($"{Esc}*b{body.Count}W");
        return [.. head, .. body];
    }

    /// <summary>The same row as seen travelling right to left: byte order and bit order reversed.</summary>
    public static byte[] Mirror(byte[] row)
    {
        var mirrored = new byte[row.Length];
        for (int i = 0; i < row.Length; i++)
        {
            byte b = row[row.Length - 1 - i], flipped = 0;
            for (int bit = 0; bit < 8; bit++)
                if ((b & (1 << bit)) != 0) flipped |= (byte)(0x80 >> bit);
            mirrored[i] = flipped;
        }
        return mirrored;
    }
}

// ---------------------------------------------------------------- the test pattern

public static class TestPattern
{
    /// <summary>
    /// Left block: 6 engraved squares. Right block: 6 outlined squares.
    /// Columns are power (low to high), rows are speed. One cut around everything, last.
    /// </summary>
    public static (byte[] Job, string Legend) Build(Settings s)
    {
        Validate(s);

        int Px(double mm) => (int)Math.Round(mm * s.Dpi / 25.4);
        int Vs(double speed) => Math.Clamp((int)Math.Round(speed * 10), 1, 1000);
        int Fs(double power) => (int)Math.Round(power);

        var pens = new List<(int Vs, int Fs)>();
        var legend = new StringBuilder();
        var fills = new List<(int Pen, int Vs, double X, double Y)>();
        var outlines = new List<(int Pen, double X, double Y)>();
        double step = s.CellMm + s.GapMm;

        legend.AppendLine("Pen  Kind     Power  Speed  Position (column, row from top-left)");
        for (int row = 0; row < 2; row++)
            for (int col = 0; col < 3; col++)
            {
                pens.Add((Vs(s.Fill.Speeds[row]), Fs(s.Fill.Powers[col])));
                fills.Add((pens.Count, pens[^1].Vs, s.MarginMm + col * step, s.MarginMm + row * step));
                legend.AppendLine($"{pens.Count,3}  fill     {s.Fill.Powers[col],5}  {s.Fill.Speeds[row],5}  column {col + 1}, row {row + 1}");
            }
        for (int row = 0; row < 2; row++)
            for (int col = 0; col < 3; col++)
            {
                pens.Add((Vs(s.Outline.Speeds[row]), Fs(s.Outline.Powers[col])));
                outlines.Add((pens.Count, s.MarginMm + (col + 3) * step, s.MarginMm + row * step));
                legend.AppendLine($"{pens.Count,3}  outline  {s.Outline.Powers[col],5}  {s.Outline.Speeds[row],5}  column {col + 4}, row {row + 1}");
            }
        int cutPen = 0;
        if (s.Cutout.Enabled)
        {
            pens.Add((Vs(s.Cutout.Speed), Fs(s.Cutout.Power)));
            cutPen = pens.Count;
            legend.AppendLine($"{cutPen,3}  cutout   {s.Cutout.Power,5}  {s.Cutout.Speed,5}  outer rectangle, cut last");
        }

        var (widthMm, heightMm) = Size(s);
        var job = new JobWriter(s.Dpi, "MercuryTest", pens);

        int cell = Px(s.CellMm);
        foreach (var f in fills)
            job.FillRect(f.Pen, f.Vs, Px(s.OriginXmm + f.X), Px(s.OriginYmm + f.Y), cell, cell);
        foreach (var o in outlines)
            job.CutPath(o.Pen, Box(Px(s.OriginXmm + o.X), Px(s.OriginYmm + o.Y), cell, cell));
        if (cutPen != 0)
            job.CutPath(cutPen, Box(Px(s.OriginXmm), Px(s.OriginYmm), Px(widthMm), Px(heightMm)));

        int? park = s.ParkTopRight ? Px(s.OriginXmm + widthMm + 10) : null;
        legend.AppendLine();
        legend.AppendLine($"Pattern: {widthMm:0.#} x {heightMm:0.#} mm, top-left corner at {s.OriginXmm:0.#}, {s.OriginYmm:0.#} mm from home. {s.Dpi} DPI.");
        return (job.Finish(park), legend.ToString());
    }

    static (double Width, double Height) Size(Settings s) =>
        (2 * s.MarginMm + 6 * s.CellMm + 5 * s.GapMm, 2 * s.MarginMm + 2 * s.CellMm + s.GapMm);

    static (int X, int Y)[] Box(int left, int top, int width, int height) =>
        [(left, top), (left + width, top), (left + width, top + height), (left, top + height), (left, top)];

    static void Validate(Settings s)
    {
        void Require(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }

        Require(s.Fill.Powers.Length == 3 && s.Fill.Speeds.Length == 2, "fill needs exactly 3 powers and 2 speeds.");
        Require(s.Outline.Powers.Length == 3 && s.Outline.Speeds.Length == 2, "outline needs exactly 3 powers and 2 speeds.");
        var powers = s.Fill.Powers.Concat(s.Outline.Powers).Append(s.Cutout.Power);
        var speeds = s.Fill.Speeds.Concat(s.Outline.Speeds).Append(s.Cutout.Speed);
        Require(powers.All(p => p is >= 0 and <= 100), "Powers must be 0 to 100.");
        Require(speeds.All(v => v is >= 0.1 and <= 100), "Speeds must be 0.1 to 100.");
        Require(s.CellMm > 0 && s.GapMm >= 0 && s.MarginMm >= 0, "Sizes must be positive.");

        var (w, h) = Size(s);
        Require(s.OriginXmm >= 0 && s.OriginYmm >= 0, "The origin must not be negative.");
        Require(s.OriginXmm + w + (s.ParkTopRight ? 10 : 0) <= Mercury.TableXmm && s.OriginYmm + h <= Mercury.TableYmm,
            $"The pattern ({w:0.#} x {h:0.#} mm) does not fit on the {Mercury.TableXmm} x {Mercury.TableYmm} mm table from that origin.");
    }
}

// ---------------------------------------------------------------- sending

public static class Sender
{
    public static void Send(Settings s, byte[] job)
    {
        switch (s.SendMethod.ToLowerInvariant())
        {
            case "lpr": SendLpr(s.Host, s.LprQueue, job); break;
            case "raw": SendRaw(s.Host, s.RawPort, job); break;
            default: throw new InvalidOperationException("sendMethod must be \"lpr\" or \"raw\".");
        }
    }

    /// <summary>Plain TCP: connect and write the bytes (often called port 9100 or JetDirect).</summary>
    public static void SendRaw(string host, int port, byte[] job)
    {
        using var client = Connect(host, port);
        var stream = client.GetStream();
        stream.Write(job);
        stream.Flush();
        client.Client.Shutdown(SocketShutdown.Send);
    }

    /// <summary>LPR / LPD (RFC 1179) on port 515, sending the job as a raw ("l") file.</summary>
    public static void SendLpr(string host, string queue, byte[] job)
    {
        if (queue.Contains("XXXXXX"))
            throw new InvalidOperationException("Set lprQueue in pattern.json to the print server's real queue name.");

        string me = new(Environment.MachineName.Where(char.IsLetterOrDigit).Take(31).ToArray());
        if (me.Length == 0) me = "pc";
        string id = (Environment.TickCount64 % 1000).ToString("000");
        string dataName = $"dfA{id}{me}", controlName = $"cfA{id}{me}";
        byte[] control = Encoding.ASCII.GetBytes(
            $"H{me}\nPlaser\nJMercuryTest\nl{dataName}\nU{dataName}\nNMercuryTest\n");

        using var client = Connect(host, 515);
        var stream = client.GetStream();

        void Command(string text, string step)
        {
            stream.Write(Encoding.ASCII.GetBytes(text));
            Ack(step);
        }
        void Ack(string step)
        {
            int reply = stream.ReadByte();
            if (reply != 0)
                throw new IOException($"The print server refused the job at \"{step}\" (reply {reply}). Check the queue name.");
        }

        Command($"\x02{queue}\n", "open queue");
        Command($"\x02{control.Length} {controlName}\n", "announce control file");
        stream.Write(control); stream.WriteByte(0); Ack("control file");
        Command($"\x03{job.Length} {dataName}\n", "announce job");
        stream.Write(job); stream.WriteByte(0); Ack("job data");
    }

    static TcpClient Connect(string host, int port)
    {
        var client = new TcpClient { SendTimeout = 20000, ReceiveTimeout = 20000 };
        if (!client.ConnectAsync(host, port).Wait(TimeSpan.FromSeconds(8)))
        {
            client.Dispose();
            throw new IOException($"Could not reach {host} on port {port}.");
        }
        return client;
    }
}

// ---------------------------------------------------------------- command line

public static class Program
{
    public static int Main(string[] args)
    {
        try
        {
            string? configPath = Option(args, "--config");
            string outputPath = Option(args, "-o") ?? "test-pattern.prn";
            bool send = args.Contains("--send");
            string command = args.Length > 0 ? args[0] : "";

            switch (command)
            {
                case "make":
                {
                    var settings = Settings.Load(configPath);
                    var (job, legend) = TestPattern.Build(settings);
                    File.WriteAllBytes(outputPath, job);
                    File.WriteAllText(Path.ChangeExtension(outputPath, ".legend.txt"), legend);
                    Console.WriteLine(legend);
                    Console.WriteLine($"Wrote {outputPath} ({job.Length:N0} bytes).");
                    if (send) SendAndReport(settings, job);
                    return 0;
                }
                case "convert" when args.Length > 1 && !args[1].StartsWith('-'):
                {
                    var settings = Settings.Load(configPath);
                    string jobPath = Option(args, "-o") ?? Path.ChangeExtension(args[1], ".prn");
                    var (job, report) = Converter.ConvertFile(settings, args[1]);
                    File.WriteAllBytes(jobPath, job);
                    Console.WriteLine(report);
                    Console.WriteLine($"Wrote {jobPath} ({job.Length:N0} bytes).");
                    if (send) SendAndReport(settings, job);
                    return 0;
                }
                case "send" when args.Length > 1 && !args[1].StartsWith('-'):
                {
                    var settings = Settings.Load(configPath);
                    SendAndReport(settings, File.ReadAllBytes(args[1]));
                    return 0;
                }
                default:
                    Console.WriteLine("""
                        Usage:
                          MercuryTest make [--send] [--config pattern.json] [-o test-pattern.prn]
                          MercuryTest convert <file.lbrn2 | file.oxps> [--send] [--config pattern.json] [-o job.prn]
                          MercuryTest send <file.prn> [--config pattern.json]
                        """);
                    return 2;
            }
        }
        catch (Exception e) when (e is InvalidOperationException or ArgumentException or IOException
                                      or SocketException or JsonException or AggregateException
                                      or NotSupportedException or InvalidDataException or System.Xml.XmlException)
        {
            Console.Error.WriteLine($"Error: {(e as AggregateException)?.InnerException?.Message ?? e.Message}");
            return 1;
        }
    }

    static void SendAndReport(Settings s, byte[] job)
    {
        string how = s.SendMethod.ToLowerInvariant() == "lpr" ? $"LPR queue {s.LprQueue}" : $"raw port {s.RawPort}";
        Console.WriteLine($"Sending {job.Length:N0} bytes to {s.Host} ({how})...");
        Sender.Send(s, job);
        Console.WriteLine("Sent. Press Start on the laser to run it.");
    }

    static string? Option(string[] args, string name)
    {
        int i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }
}
