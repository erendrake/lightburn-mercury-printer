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

    private int _headX, _headY;        // head position, machine pixels
    private int _currentPen;
    private bool _rasterStarted, _vectorStarted, _finished;
    private bool _depthMode;           // the raster section is in 3D mode (one byte per pixel)

    /// <param name="pens">Settings for pen 1, 2, ... Pens not listed are sent with zero power.</param>
    public JobWriter(int dpi, string name, IReadOnlyList<PenSetting> pens)
    {
        if (!MercuryMachine.DpiChoices.Contains(dpi))
            throw new ArgumentException($"DPI must be one of {string.Join(", ", MercuryMachine.DpiChoices)}.");
        if (pens.Count > MercuryMachine.Pens)
            throw new ArgumentException($"The Mercury has {MercuryMachine.Pens} pens; {pens.Count} requested.");

        _dpi = dpi;
        _pens = pens;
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
    /// </summary>
    public void EngraveBitmap(int pen, int left, int top, MonoBitmap bitmap)
    {
        if (_vectorStarted) throw new InvalidOperationException("Engraving must come before cuts.");
        int pad = MercuryMachine.RasterPadBytes(SettingFor(pen).SpeedTenths, _dpi);

        for (int r = 0; r < bitmap.Height; r++)
        {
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
            SendRow(pen, rowLeft, top + r, row, depth: false);
        }
    }

    /// <summary>
    /// Engrave a picture with a burn level per pixel (the laser's 3D mode), with its top-left
    /// corner at (left, top) in page pixels. The laser takes one raster mode per job, so a job
    /// with one of these cannot also use <see cref="EngraveBitmap"/>.
    /// </summary>
    public void EngraveDepth(int pen, int left, int top, DepthBitmap bitmap)
    {
        if (_vectorStarted) throw new InvalidOperationException("Engraving must come before cuts.");
        PenSetting setting = SettingFor(pen);
        int pad = MercuryMachine.RasterPadPixels(setting.SpeedTenths, _dpi);

        byte[] source = new byte[bitmap.Width];
        for (int r = 0; r < bitmap.Height; r++)
        {
            // The driver scales each level by the pen's power as well as sending the power in the header.
            ReadOnlySpan<byte> levels = bitmap.Row(r);
            for (int x = 0; x < source.Length; x++) source[x] = (byte)(levels[x] * setting.PowerPercent / 100);

            int first = source.AsSpan().IndexOfAnyExcept((byte)0);
            if (first < 0) continue;
            int content = source.AsSpan().LastIndexOfAnyExcept((byte)0) - first + 1;

            byte[] row = new byte[(pad + content + pad + 7) / 8 * 8];
            source.AsSpan(first, content).CopyTo(row.AsSpan(pad));
            int rowLeft = left + first + _xOffset - pad;
            if (rowLeft - 1 < 0)
                throw new InvalidOperationException(
                    "An engraved area is too close to the left edge for its run-up. Move the drawing right.");
            SendRow(pen, rowLeft, top + r, row, depth: true);
        }
    }

    /// <summary>Sends one padded row, starting from whichever of its ends the head is closer to.</summary>
    /// <param name="row">The row left to right: 8 pixels to a byte, or one when <paramref name="depth"/>.</param>
    private void SendRow(int pen, int rowLeft, int y, byte[] row, bool depth)
    {
        if (!_rasterStarted) StartRaster(pen, rowLeft, y, depth);
        if (_depthMode != depth) throw new InvalidOperationException("A job cannot mix ordinary engraving and 3D mode.");
        SelectPen(pen);

        int width = depth ? row.Length : row.Length * 8;
        int rowRight = rowLeft + width;
        bool leftToRight = Math.Abs(_headX - rowLeft) <= Math.Abs(_headX - rowRight);
        MoveHeadTo(leftToRight ? rowLeft : rowRight, y);

        byte[] travelled = leftToRight ? row : depth ? [.. row.Reverse()] : RasterRowEncoder.Mirror(row);
        _out.Write(RasterRowEncoder.Encode(travelled));
        int travel = leftToRight ? width : -width;
        Ascii($"PR{travel},0;");
        _headX += travel;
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
        Ascii($"RS65535;PIAuto;IP0,0,2032,2032;SC0,{_dpi},0,{_dpi};");
    }

    private void StartRaster(int pen, int rowLeft, int y, bool depth)
    {
        Ascii($"PA{rowLeft - 1},{y};SP{pen};PR1,0;");
        DeviceSetup();
        Ascii(depth ? $"{Esc}%D;" : $"{Esc}%A;");
        _depthMode = depth;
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
