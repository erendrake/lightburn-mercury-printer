using System.Text;
using MercuryLaser.Geometry;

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

    private readonly MemoryStream _out = new();
    private readonly IReadOnlyList<PenSetting> _pens;
    private readonly int _dpi;
    private readonly int _xOffset;
    private readonly JobOptions _options;

    private int _headX, _headY;        // head position, machine pixels
    private int _currentPen;
    private bool _rasterStarted, _vectorStarted, _finished;

    /// <param name="pens">Settings for pen 1, 2, ... Pens not listed are sent with zero power.</param>
    /// <param name="options">How to write the job. Null means <see cref="JobOptions.Default"/>.</param>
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
        _xOffset = MercuryMachine.XOffset(dpi);
        WriteHeader(name);
    }

    /// <summary>Engrave a solid rectangle. Coordinates are page pixels.</summary>
    public void FillRect(int pen, int left, int top, int width, int height) =>
        EngraveBitmap(pen, left, top, MonoBitmap.Solid(width, height));

    /// <summary>
    /// Engrave a 1-bit picture with its top-left corner at (left, top) in page pixels.
    /// Blank rows are skipped. Each row is sent only from its first to its last
    /// non-blank byte, plus run-up padding, in whichever direction is nearer for the head.
    /// <see cref="JobOptions"/> can change that: rows in one direction only, every second
    /// or fourth row, bottom to top, or shorter run-up.
    /// </summary>
    public void EngraveBitmap(int pen, int left, int top, MonoBitmap bitmap)
    {
        if (_vectorStarted) throw new InvalidOperationException("Engraving must come before cuts.");
        int pad = MercuryMachine.RasterPadBytes(SettingFor(pen).SpeedTenths, _dpi, _options.RunUpScale);
        int step = _options.RowStep;
        int rowsSent = (bitmap.Height + step - 1) / step;               // rows 0, step, 2 * step, ...

        for (int i = 0; i < rowsSent; i++)
        {
            int r = (_options.BottomUp ? rowsSent - 1 - i : i) * step;
            ReadOnlySpan<byte> source = bitmap.Row(r);
            int first = source.IndexOfAnyExcept((byte)0);
            if (first < 0) continue;                                    // blank row: skip it
            int last = source.LastIndexOfAnyExcept((byte)0);

            int content = last - first + 1;
            int length = (pad + content + pad + 7) / 8 * 8;             // rows are a multiple of 8 bytes
            byte[] row = new byte[length];
            source.Slice(first, content).CopyTo(row.AsSpan(pad));

            int rowLeft = left + first * 8 + _xOffset - pad * 8;
            if (rowLeft - 1 < 0)
                throw new InvalidOperationException(
                    "An engraved area is too close to the left edge for its run-up. Move the drawing right.");
            int rowRight = rowLeft + length * 8;
            int y = top + r;

            if (!_rasterStarted) StartRaster(pen, rowLeft, y);
            SelectPen(pen);

            // Start from whichever end of the row the head is closer to, unless every row
            // runs left to right. Then the move below is the combined return and step down.
            bool leftToRight = _options.OneDirection ||
                               Math.Abs(_headX - rowLeft) <= Math.Abs(_headX - rowRight);
            MoveHeadTo(leftToRight ? rowLeft : rowRight, y);

            _out.Write(RasterRowEncoder.Encode(leftToRight ? row : RasterRowEncoder.Mirror(row)));
            int travel = leftToRight ? length * 8 : -length * 8;
            Ascii($"PR{travel},0;");
            _headX += travel;
        }
    }

    /// <summary>Cut along a path. Coordinates are page pixels. Repeated points are ignored.</summary>
    public void CutPath(int pen, IReadOnlyList<PixelPoint> points)
    {
        for (int i = 0; i + 1 < points.Count; i++)
        {
            int x1 = points[i].X + _xOffset, y1 = points[i].Y;
            int x2 = points[i + 1].X + _xOffset, y2 = points[i + 1].Y;
            if (x1 == x2 && y1 == y2) continue;

            if (!_vectorStarted) StartVector(pen, x1, y1);
            SelectPen(pen);
            if (x1 != _headX || y1 != _headY)
                Ascii($"PR;PU{x1 - _headX},{y1 - _headY};");            // travel with the laser off
            Ascii($"PD{x2 - x1},{y2 - y1};");
            _headX = x2;
            _headY = y2;
        }
    }

    /// <summary>
    /// End the job and return its bytes. If <paramref name="parkAtPageX"/> is set, the
    /// head finishes at that page X, at the top of the table.
    /// </summary>
    public byte[] Finish(int? parkAtPageX)
    {
        if (_finished) throw new InvalidOperationException("Job already finished.");
        if (_rasterStarted && !_vectorStarted) Ascii($"{Esc}%E;");
        Ascii("PU;");
        if (parkAtPageX is int px)
            Ascii($"PR{px + _xOffset - _headX},{1 - _headY};");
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
            Ascii($"VS{pen.SpeedTenths};FS{pen.PowerPercent};");
        }
        Ascii($"RS{_options.AirMask};PIAuto;IP0,0,2032,2032;SC0,{_dpi},0,{_dpi};");
    }

    private void StartRaster(int pen, int rowLeft, int y)
    {
        Ascii($"PA{rowLeft - 1},{y};SP{pen};PR1,0;");
        DeviceSetup();
        Ascii($"{Esc}%A;");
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
        DeviceSetup();
        Ascii($"PU;PA{x},{y};SP{pen};{Esc}%E;SP{pen};PR;");
        _headX = x;
        _headY = y;
        _currentPen = pen;
    }

    private void DeviceSetup() =>
        Ascii($"{Esc}*t{_dpi}R;{Esc}*U200R;{Esc}*U200V;{Esc}*M4300F;{Esc}*b1M;");

    private void SelectPen(int pen)
    {
        if (pen == _currentPen) return;
        Ascii($"SP{pen};");
        _currentPen = pen;
    }

    private void MoveHeadTo(int x, int y)
    {
        if (x == _headX && y == _headY) return;
        Ascii($"PR{x - _headX},{y - _headY};");
        _headX = x;
        _headY = y;
    }

    private PenSetting SettingFor(int pen) =>
        pen >= 1 && pen <= _pens.Count
            ? _pens[pen - 1]
            : throw new ArgumentOutOfRangeException(nameof(pen), $"Pen {pen} has no settings in this job.");

    private void Ascii(string text) => _out.Write(Encoding.Latin1.GetBytes(text));
}
