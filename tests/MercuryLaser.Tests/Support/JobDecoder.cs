using System.Text;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;

namespace MercuryLaser.Tests.Support;

/// <summary>
/// An independent reader for the laser's job format, written from docs/job-format.md.
/// It shares no code with <see cref="JobWriter"/>, so a test that writes a job and decodes
/// it here checks the writer against the format, not against itself. It was first
/// proven on the real captured job (see CapturedJobTests).
///
/// It follows the head through the job the way the laser would, and throws
/// <see cref="InvalidDataException"/> on anything malformed: an unknown byte, a row whose
/// run-length data does not add up, or a row not followed by a matching head move.
///
/// Only the PR straight after a row belongs to the row. Any other relative move is travel
/// with the laser off, so the experimental forms read the same way as the old driver's:
/// PR0,n between rows, PR0,-n going up, and PR-w,n going back and down in one move.
///
/// The probe forms are read too: HP-GL shape commands (CI, AA, AR, EA, ER, EW, BZ, BR)
/// are recorded as probes, and since where the laser leaves the head after one is not
/// known, the next move must be an absolute PA. VS/FS pairs after the header are recorded
/// as redefinitions, more than 16 header pairs are allowed, and a job whose first move is
/// a PR (no PA before it) is marked as starting where the head is.
///
/// Rows after ESC %D; (3D mode) are gray: one byte per pixel, so the length in the row and
/// the move after it count pixels, there is no multiple-of-8 rule, and a right-to-left row
/// is the bytes in reverse order with no bits flipped. That form is a guess from the
/// driver's code (docs/job-format.md, "Experimental forms"). ESC %A; goes back to
/// black-and-white rows.
/// </summary>
internal static class JobDecoder
{
    /// <summary>Machine X = page X + this, in a 500 DPI job. From the captured job, not from the writer.</summary>
    public const int XOffsetAt500Dpi = 490;

    private const byte Esc = 0x1B;

    public static DecodedJob Decode(byte[] job)
    {
        DecodedJob decoded = new();
        int x = 0, y = 0, pen = 0, i = 0;
        int? pendingSpeed = null;
        bool headerDone = false, inRedefinition = false, headKnown = true, moved = false, gray = false;

        while (i < job.Length)
        {
            if (IsRow(job, i))
            {
                if (!headKnown) throw new InvalidDataException($"Row at byte {i} comes after a probe with no PA to say where the head is.");
                int rowStart = i;
                byte[] payload = ReadRowPayload(job, ref i);
                byte[] sent = job[rowStart..i];
                byte[] pixels = Unpack(payload, gray);
                int pixelsPerByte = gray ? 1 : 8;

                // A row must be followed by the move that carries the head across it.
                string move = ReadCommand(job, ref i);
                if (!move.StartsWith("PR") || !move.EndsWith(",0"))
                    throw new InvalidDataException($"Row at byte {rowStart} is followed by \"{move}\", not a horizontal PR.");
                int travel = int.Parse(move[2..^2]);
                if (Math.Abs(travel) != pixels.Length * pixelsPerByte)
                    throw new InvalidDataException($"Row at byte {rowStart} is {pixels.Length * pixelsPerByte} px but the head moves {travel}.");

                bool leftToRight = travel > 0;
                if (!leftToRight) pixels = gray ? [.. pixels.Reverse()] : Unmirror(pixels);
                decoded.Rows.Add(new DecodedRow(leftToRight ? x : x + travel, y, pixels, pen, leftToRight, sent, gray));
                x += travel;
                continue;
            }

            if (job[i] == Esc && Matches(job, i + 1, "%N"))
            {
                int end = Array.IndexOf(job, Esc, i + 1);
                decoded.Name = Encoding.Latin1.GetString(job, i + 3, end - i - 3);
                i = end;
                continue;
            }

            string command = ReadCommand(job, ref i);
            decoded.Commands.Add(command);
            if (command == "ESC%D") gray = true;                        // 3D mode: gray rows follow
            if (command == "ESC%A") gray = false;
            if (command.StartsWith("ESC")) continue;

            string op = command[..2], args = command[2..];
            if (op is not ("VS" or "FS")) inRedefinition = false;
            switch (op)
            {
                case "VS":
                    pendingSpeed = int.Parse(args);
                    break;
                case "FS":
                    PenSetting pair = new(pendingSpeed ?? throw new InvalidDataException("FS without VS."), int.Parse(args));
                    pendingSpeed = null;
                    if (!headerDone)
                    {
                        decoded.Pens.Add(pair);
                        break;
                    }
                    if (!inRedefinition) decoded.Redefinitions.Add([]);
                    decoded.Redefinitions[^1].Add(pair);
                    inRedefinition = true;
                    break;
                case "SP":
                    pen = int.Parse(args);
                    decoded.PenSelections.Add(pen);
                    break;
                case "PA":
                    (x, y) = Pair(args);
                    headKnown = true;
                    moved = true;
                    break;
                case "PR" or "PU" or "PD" when args.Length > 0:
                    if (!headKnown) throw new InvalidDataException($"\"{command}\" comes after a probe with no PA to say where the head is.");
                    if (!moved) decoded.StartsRelative = true;
                    moved = true;
                    (int dx, int dy) = Pair(args);
                    if (op == "PD") decoded.Cuts.Add(new CutSegment(new PixelPoint(x, y), new PixelPoint(x + dx, y + dy), pen));
                    x += dx;
                    y += dy;
                    break;
                case "RS":
                    decoded.AirMask = int.Parse(args);
                    headerDone = true;
                    break;
                case "CI" or "AA" or "AR" or "EA" or "ER" or "EW" or "BZ" or "BR":
                    decoded.Probes.Add(command);
                    headKnown = false;
                    break;
                case "PR" or "PU" or "PD" or "IN" or "PI" or "IP" or "SC" or "PG":
                    break;
                default:
                    throw new InvalidDataException($"Unknown command \"{command}\".");
            }
        }

        decoded.End = new PixelPoint(x, y);
        return decoded;
    }

    /// <summary>True at "ESC*b{digits}W". The similar "ESC*b1M;" is an ordinary command.</summary>
    private static bool IsRow(byte[] job, int i)
    {
        if (job[i] != Esc || !Matches(job, i + 1, "*b")) return false;
        int k = i + 3;
        while (k < job.Length && char.IsAsciiDigit((char)job[k])) k++;
        return k > i + 3 && k < job.Length && job[k] == (byte)'W';
    }

    /// <summary>Reads "ESC*b{n}W" and returns the n bytes after it.</summary>
    private static byte[] ReadRowPayload(byte[] job, ref int i)
    {
        int digits = i + 3, w = digits;
        while (w < job.Length && job[w] != (byte)'W') w++;
        int length = int.Parse(Encoding.Latin1.GetString(job, digits, w - digits));
        byte[] payload = job[(w + 1)..(w + 1 + length)];
        i = w + 1 + length;
        return payload;
    }

    /// <summary>
    /// Expands a row: 2-byte big-endian length, (count, value) pairs, then 00 00. Black-and-white
    /// rows must be a multiple of 8 bytes; gray rows (one byte per pixel) need not be.
    /// </summary>
    private static byte[] Unpack(byte[] payload, bool gray)
    {
        int declared = (payload[0] << 8) | payload[1];
        List<byte> pixels = [];
        int i = 2;
        while (true)
        {
            if (i + 1 >= payload.Length) throw new InvalidDataException("An engraved row has no terminator.");
            byte count = payload[i], value = payload[i + 1];
            i += 2;
            if (count == 0)
            {
                if (value != 0) throw new InvalidDataException("An engraved row's terminator is not 00 00.");
                break;
            }
            for (int n = 0; n < count; n++) pixels.Add(value);
        }
        if (i != payload.Length) throw new InvalidDataException("An engraved row has bytes after its terminator.");
        if (pixels.Count != declared) throw new InvalidDataException($"An engraved row says {declared} bytes but holds {pixels.Count}.");
        if (!gray && declared % 8 != 0) throw new InvalidDataException($"An engraved row is {declared} bytes, not a multiple of 8.");
        return [.. pixels];
    }

    /// <summary>Right-to-left rows are sent with byte order and bit order reversed. Put them back.</summary>
    private static byte[] Unmirror(byte[] sent)
    {
        byte[] pixels = new byte[sent.Length];
        for (int i = 0; i < sent.Length; i++)
        {
            byte b = sent[sent.Length - 1 - i], flipped = 0;
            for (int bit = 0; bit < 8; bit++)
            {
                if ((b & (1 << bit)) != 0) flipped |= (byte)(0x80 >> bit);
            }
            pixels[i] = flipped;
        }
        return pixels;
    }

    /// <summary>Reads one command up to its semicolon. Escape sequences come back as "ESC...".</summary>
    private static string ReadCommand(byte[] job, ref int i)
    {
        int end = Array.IndexOf(job, (byte)';', i);
        if (end < 0) throw new InvalidDataException($"Unterminated command at byte {i}.");
        string text = Encoding.Latin1.GetString(job, i, end - i);
        i = end + 1;
        if (text.Length > 0 && text[0] == (char)Esc) return "ESC" + text[1..];
        if (text.Length < 2 || !char.IsAsciiLetterUpper(text[0]) || !char.IsAsciiLetterUpper(text[1]))
            throw new InvalidDataException($"Unexpected data \"{text}\" at byte {end - text.Length}.");
        return text;
    }

    private static (int X, int Y) Pair(string args)
    {
        string[] parts = args.Split(',');
        return (int.Parse(parts[0]), int.Parse(parts[1]));
    }

    private static bool Matches(byte[] job, int at, string text)
    {
        for (int k = 0; k < text.Length; k++)
        {
            if (at + k >= job.Length || job[at + k] != text[k]) return false;
        }
        return true;
    }
}
