using System.Text;
using MercuryLaser.Geometry;
using static System.FormattableString;

namespace MercuryLaser.Machine;

/// <summary>
/// Writes one Mercury job: header, engraved areas, then cuts. Format: docs/job-format.md.
/// Callers work in page pixels (top-left origin, Y down). This class adds the machine's
/// X offset and keeps track of the head so every move after the first is relative,
/// as the format requires.
/// </summary>
public sealed class JobWriter
{
    private const string Esc = "\x1b";

    /// <summary>The most bytes one row can hold: its length is sent in two bytes.</summary>
    private const int MaxRowBytes = 65535;

    /// <summary>How far each of the <see cref="Idle"/> moves goes.</summary>
    private const int IdlePixels = 20;

    private readonly MemoryStream _out = new();
    private readonly IReadOnlyList<PenSetting> _pens;
    private readonly int _dpi;
    private readonly int _xOffset;
    private readonly JobOptions _options;

    private int _headX, _headY;        // head position, machine pixels
    private int _currentPen;
    private bool _rasterStarted, _vectorStarted, _finished;
    private bool? _grayRows;                                            // null until the first fill call; then fixed, even if that call sent nothing

    /// <param name="pens">Settings for pen 1, 2, ... Pens not listed are sent with zero power.</param>
    /// <param name="options">
    /// How to write the job. Null means <see cref="JobOptions.Default"/>. Front-to-back engraving
    /// (<see cref="EngraveOrder.FrontToBack"/>) is <see cref="JobOptions.BottomUp"/>; see <see cref="JobOptions.For"/>.
    /// </param>
    public JobWriter(int dpi, string name, IReadOnlyList<PenSetting> pens, JobOptions? options = null)
    {
        if (!MercuryMachine.DpiChoices.Contains(dpi))
            throw new ArgumentException($"DPI must be one of {string.Join(", ", MercuryMachine.DpiChoices)}.");
        if (pens.Count > MercuryMachine.Pens)
            throw new ArgumentException($"The Mercury has {MercuryMachine.Pens} pens; {pens.Count} requested.");
        JobOptions chosen = options ?? JobOptions.Default;
        if (chosen.RowStep is not (1 or 2 or 4))
            throw new ArgumentException($"Row step must be 1, 2 or 4; {chosen.RowStep} requested.");
        if (!(chosen.RunUpScale >= 0.25 && chosen.RunUpScale <= 1.0))
            throw new ArgumentException($"Run-up scale must be from 0.25 to 1.0; {chosen.RunUpScale} requested.");

        _dpi = dpi;
        _pens = pens;
        _options = chosen;
        _xOffset = chosen.RelativeStart ? 0 : MercuryMachine.XOffset(dpi);     // measured from the head
        WriteHeader(name);
    }

    /// <summary>Engrave a solid rectangle. Coordinates are page pixels.</summary>
    public void FillRect(int pen, int left, int top, int width, int height) =>
        EngraveBitmap(pen, left, top, MonoBitmap.Solid(width, height));

    /// <summary>
    /// Engrave a 1-bit picture with its top-left corner at (left, top) in page pixels.
    /// Blank rows are skipped. Each row is sent only from its first to its last
    /// non-blank byte, plus run-up padding, in whichever direction is nearer for the head.
    /// Rows go top to bottom (back to front) by default. <see cref="JobOptions"/> can change that:
    /// rows in one direction only, every second or fourth row, bottom to top (front to back), or shorter run-up.
    /// </summary>
    public void EngraveBitmap(int pen, int left, int top, MonoBitmap bitmap) =>
        EngraveRows(pen, left, top, bitmap.Height, y => bitmap.Row(y).ToArray(), gray: false);

    /// <summary>
    /// Engrave a picture in 3D (stamp) mode: one level per pixel, 0 for no burn. The same
    /// as <see cref="EngraveBitmap"/> with <see cref="JobOptions"/> applied the same way, except
    /// that the raster start ends <c>ESC %D;</c> in place of <c>ESC %A;</c>, each row holds one
    /// byte per pixel (so its length and the move after it are pixel counts), the padding is
    /// counted in pixels, and a right-to-left row is just the bytes in reverse order. This is
    /// what the old driver sends (CapturedDepthJobTests); never run on the laser. The levels
    /// are sent as they are: scale them by the pen's power first
    /// (<see cref="MercuryMachine.DepthByte"/>). A job holds either gray
    /// rows or black-and-white rows, not both. The first fill call fixes which, even when its
    /// picture is blank and sends no rows.
    /// </summary>
    public void EngraveGray(int pen, int left, int top, GrayBitmap bitmap) =>
        EngraveRows(pen, left, top, bitmap.Height, y => bitmap.Row(y).ToArray(), gray: true);

    /// <param name="rowAt">The picture's row y, as bytes: 8 pixels to a byte, or one byte per pixel when <paramref name="gray"/>.</param>
    private void EngraveRows(int pen, int left, int top, int height, Func<int, byte[]> rowAt, bool gray)
    {
        if (_options.RelativeStart)
            throw new InvalidOperationException(
                "A job that starts where the head is can only have line work, no fill: fill needs run-up room to the left.");
        if (_vectorStarted) throw new InvalidOperationException("Engraving must come before cuts.");
        if (_grayRows is bool earlier && earlier != gray)
            throw new InvalidOperationException("One job cannot hold both gray-level fill and plain fill.");
        _grayRows = gray;

        int pixelsPerByte = gray ? 1 : 8;
        int speed = SettingFor(pen).SpeedTenths;
        int pad = gray                                                  // padding in row bytes: 8 pixels per byte, or one
            ? MercuryMachine.RasterPadPixels(speed, _dpi, _options.RunUpScale)
            : MercuryMachine.RasterPadBytes(speed, _dpi, _options.RunUpScale);
        int step = _options.RowStep;
        int rowsSent = (height + step - 1) / step;                      // rows 0, step, 2 * step, ...

        for (int i = 0; i < rowsSent; i++)
        {
            int r = (_options.BottomUp ? rowsSent - 1 - i : i) * step;
            byte[] source = rowAt(r);
            int first = source.AsSpan().IndexOfAnyExcept((byte)0);
            if (first < 0) continue;                                    // blank row: skip it
            int last = source.AsSpan().LastIndexOfAnyExcept((byte)0);

            int content = last - first + 1;
            int length = (pad + content + pad + 7) / 8 * 8;             // rows are a multiple of 8 bytes
            if (length > MaxRowBytes)
                throw new InvalidOperationException(
                    "An engraved area is too wide for one row of the laser's job format. Make it narrower.");
            byte[] row = new byte[length];
            source.AsSpan(first, content).CopyTo(row.AsSpan(pad));

            int rowLeft = left + first * pixelsPerByte + _xOffset - pad * pixelsPerByte;
            if (rowLeft - 1 < 0)
                throw new InvalidOperationException(
                    "An engraved area is too close to the left edge for its run-up. Move the drawing right.");
            int rowRight = rowLeft + length * pixelsPerByte;
            int y = top + r;

            if (!_rasterStarted) StartRaster(pen, rowLeft, y, gray);
            SelectPen(pen);

            // Start from whichever end of the row the head is closer to, unless every row
            // runs left to right. Then the move below is the combined return and step down.
            bool leftToRight = _options.OneDirection ||
                               Math.Abs(_headX - rowLeft) <= Math.Abs(_headX - rowRight);
            MoveHeadTo(leftToRight ? rowLeft : rowRight, y);

            byte[] sent = leftToRight ? row : gray ? Reversed(row) : RasterRowEncoder.Mirror(row);
            _out.Write(RasterRowEncoder.Encode(sent));
            int travel = leftToRight ? length * pixelsPerByte : -length * pixelsPerByte;
            Ascii(Invariant($"PR{travel},0;"));
            _headX += travel;
        }
    }

    private static byte[] Reversed(byte[] row)
    {
        byte[] reversed = [.. row];
        Array.Reverse(reversed);
        return reversed;
    }

    /// <summary>Cut along a path. Coordinates are page pixels. Repeated points are ignored.</summary>
    public void CutPath(int pen, IReadOnlyList<PixelPoint> points)
    {
        CheckPenNumber(pen);
        for (int i = 0; i + 1 < points.Count; i++)
        {
            int x1 = points[i].X + _xOffset, y1 = points[i].Y;
            int x2 = points[i + 1].X + _xOffset, y2 = points[i + 1].Y;
            if (x1 == x2 && y1 == y2) continue;

            if (!_vectorStarted) StartVector(pen, x1, y1);
            SelectPen(pen);
            if (x1 != _headX || y1 != _headY)
                Ascii(Invariant($"PR;PU{x1 - _headX},{y1 - _headY};"));            // travel with the laser off
            Ascii(Invariant($"PD{x2 - x1},{y2 - y1};"));
            _headX = x2;
            _headY = y2;
        }
    }

    /// <summary>
    /// Send pen settings again partway through the line part of the job: <c>PU;</c> then
    /// all 16 <c>VS;FS;</c> pairs. The driver only ever writes them in the header, but the
    /// laser took a pair sent this way on 2026-12-19 and used it from the next cut. Always 16,
    /// never fewer: a lone pair seems to leave every later job's settings one place off
    /// (<see cref="SettingsBlockCheck"/>). The next cut or probe selects its pen again, even
    /// the same one, so the new settings apply.
    /// Not for everyday jobs: with 16 outlines before each new set, the outlines from the 7th
    /// on seem to have burned with the new set's settings (2026-12-21, docs/testing.md).
    /// </summary>
    public void RedefinePens(IReadOnlyList<PenSetting> pairs)
    {
        if (pairs.Count != MercuryMachine.Pens)
            throw new ArgumentException($"Send all {MercuryMachine.Pens} pairs; {pairs.Count} requested.", nameof(pairs));
        if (!_vectorStarted)
            throw new InvalidOperationException("Pen settings can only be sent again after the line work has started.");

        Ascii("PU;");
        foreach (PenSetting pen in pairs) Ascii(Invariant($"VS{pen.SpeedTenths};FS{pen.PowerPercent};"));
        _currentPen = 0;                                                // select the pen again
    }

    /// <summary>
    /// Short moves back and forth on the spot with the laser off, in the line part of the job. They
    /// fill the laser's queue, so that lines sent before them are done before settings sent after
    /// them (<see cref="RedefinePens"/>). How many it takes is what experiment 29 asks.
    /// </summary>
    public void Idle(int moves)
    {
        if (!_vectorStarted) throw new InvalidOperationException("Idle moves can only be sent after the line work has started.");
        for (int i = 0; i < moves; i++)
        {
            int dx = i % 2 == 0 ? IdlePixels : -IdlePixels;
            Ascii(Invariant($"PU{dx},0;"));
            _headX += dx;
        }
    }

    /// <summary>
    /// Try one HP-GL shape command at <paramref name="at"/> (page pixels), in the line part
    /// of the job. The head travels there with the laser off, selects the pen, and sends the
    /// shape, sized <paramref name="sizePx"/>: the radius of a circle, arc or wedge, the side
    /// of a square, the radius of the quarter circle a curve stands for. Each shape stays
    /// within <paramref name="sizePx"/> of <paramref name="at"/> on each axis if drawn as
    /// HP-GL defines (square corners and arc ends are about 1.41 times it away in a straight
    /// line); an arc drawn wrong can reach twice that to the right. Then <c>PU;</c>.
    /// The laser may draw the shape, skip it or refuse it, and where it leaves the head is
    /// not known, so the writer moves back to <paramref name="at"/> with an absolute
    /// <c>PA</c> and returns to relative moves with <c>PR;</c>. That return is unseen too: if
    /// the laser ignores it, everything after the probe is offset. Every form is a guess.
    /// </summary>
    public void Probe(ShapeProbe probe, int pen, PixelPoint at, int sizePx)
    {
        CheckPenNumber(pen);
        if (sizePx <= 0) throw new ArgumentOutOfRangeException(nameof(sizePx), "A probe needs a size above zero.");
        if (_options.RelativeStart)
            throw new InvalidOperationException(
                "A job that starts where the head is cannot have shape probes: the move back after one is absolute.");

        int x = at.X + _xOffset, y = at.Y, r = sizePx;
        if (!_vectorStarted) StartVector(pen, x, y);
        if (x != _headX || y != _headY)
            Ascii(Invariant($"PR;PU{x - _headX},{y - _headY};"));                  // travel with the laser off
        SelectPen(pen);

        // A quarter circle from the head, round a centre r to the right, ending r up and r
        // right. As one cubic curve its inner control points sit 0.5523 r along the tangents.
        int k = (int)Math.Round(0.5523 * r);
        Ascii(Invariant(probe switch
        {
            ShapeProbe.Circle => $"PD;CI{r};",
            ShapeProbe.ArcAbsolute => $"PD;AA{x + r},{y},90;",
            ShapeProbe.ArcRelative => $"PD;AR{r},0,90;",
            ShapeProbe.RectangleAbsolute => $"EA{x + r},{y + r};",
            ShapeProbe.RectangleRelative => $"ER{r},{r};",
            ShapeProbe.Wedge => $"PD;EW{r},0,90;",
            ShapeProbe.BezierAbsolute => $"PD;BZ{x},{y - k},{x + r - k},{y - r},{x + r},{y - r};",
            ShapeProbe.BezierRelative => $"PD;BR0,{-k},{r - k},{-r},{r},{-r};",
            _ => throw new ArgumentOutOfRangeException(nameof(probe)),
        }));
        Ascii(Invariant($"PU;PA{x},{y};PR;"));
        _headX = x;
        _headY = y;
    }

    /// <summary>
    /// End the job and return its bytes. If <paramref name="parkAtPageX"/> is set, the
    /// head finishes at that page X, at the top of the table.
    /// </summary>
    public byte[] Finish(int? parkAtPageX)
    {
        if (_finished) throw new InvalidOperationException("Job already finished.");
        if (_options.RelativeStart && parkAtPageX is not null)
            throw new InvalidOperationException(
                "A job that starts where the head is cannot park at the end: it does not know where the top of the table is.");
        if (_rasterStarted && !_vectorStarted) Ascii($"{Esc}%E;");
        Ascii("PU;");
        if (parkAtPageX is int px)
            Ascii(Invariant($"PR{px + _xOffset - _headX},{1 - _headY};"));
        Ascii("PG;");
        _finished = true;
        return _out.ToArray();
    }

    private void WriteHeader(string name)
    {
        string safeName = new(name.Where(c => c >= 32 && c < 127).ToArray());
        Ascii($"{Esc}%N{(safeName.Length > 0 ? safeName : "job")}{Esc}IN;");
        for (int i = 0; i < MercuryMachine.Pens; i++)
        {
            PenSetting pen = i < _pens.Count ? _pens[i] : PenSetting.Unused;
            Ascii(Invariant($"VS{pen.SpeedTenths};FS{pen.PowerPercent};"));
        }
        Ascii(Invariant($"RS{_options.AirMask};PIAuto;IP0,0,2032,2032;SC0,{_dpi},0,{_dpi};"));
    }

    private void StartRaster(int pen, int rowLeft, int y, bool gray)
    {
        Ascii(Invariant($"PA{rowLeft - 1},{y};SP{pen};PR1,0;"));
        DeviceSetup();
        Ascii(gray ? $"{Esc}%D;" : $"{Esc}%A;");
        _headX = rowLeft;
        _headY = y;
        _currentPen = pen;
        _rasterStarted = true;
    }

    private void StartVector(int pen, int x, int y)
    {
        _vectorStarted = true;
        if (_rasterStarted)
        {
            Ascii($"{Esc}%E;");                                         // leave raster mode
            return;
        }

        // Cuts with no engraving first. From the driver code; not yet seen in a real job.
        // With a relative start the head counts as (0, 0) and the move is measured from it:
        // the driver's other start form, also from its code and also not seen in a real job.
        DeviceSetup();
        string move = _options.RelativeStart ? Invariant($"PR{x - _headX},{y - _headY}") : Invariant($"PA{x},{y}");
        Ascii(Invariant($"PU;{move};SP{pen};{Esc}%E;SP{pen};PR;"));
        _headX = x;
        _headY = y;
        _currentPen = pen;
    }

    private void DeviceSetup() =>
        Ascii(Invariant($"{Esc}*t{_dpi}R;{Esc}*U200R;{Esc}*U200V;{Esc}*M4300F;{Esc}*b1M;"));

    private void SelectPen(int pen)
    {
        if (pen == _currentPen) return;
        Ascii(Invariant($"SP{pen};"));
        _currentPen = pen;
    }

    private void MoveHeadTo(int x, int y)
    {
        if (x == _headX && y == _headY) return;
        Ascii(Invariant($"PR{x - _headX},{y - _headY};"));
        _headX = x;
        _headY = y;
    }

    private PenSetting SettingFor(int pen) =>
        pen >= 1 && pen <= _pens.Count
            ? _pens[pen - 1]
            : throw new ArgumentOutOfRangeException(nameof(pen), $"Pen {pen} has no settings in this job.");

    /// <summary>The laser has 16 pens. A 17th was tried on it and does not exist (experiment 20).</summary>
    private void CheckPenNumber(int pen)
    {
        if (pen > MercuryMachine.Pens)
            throw new ArgumentOutOfRangeException(nameof(pen), $"Pen {pen} has no settings in this job.");
    }

    /// <summary>
    /// Adds text to the job. Anything with a number in it goes through <c>Invariant</c> first:
    /// the minus sign follows the PC's language settings, and in some (Swedish, for one) it is
    /// not a character the laser knows.
    /// </summary>
    private void Ascii(string text) => _out.Write(Encoding.Latin1.GetBytes(text));
}
