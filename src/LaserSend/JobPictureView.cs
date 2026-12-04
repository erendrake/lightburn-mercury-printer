using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using MercuryLaser.Conversion;
using MercuryLaser.Geometry;

namespace LaserSend;

/// <summary>
/// Draws the job on the laser's table, seen from above with the front of the laser at
/// the bottom: the table's outline, the home corner marked, engraved areas filled in and
/// cut lines drawn, each in its LightBurn layer's color.
///
/// This is the picture to trust before sending. LightBurn's own picture shows what was
/// drawn; this one shows where the laser will work.
/// </summary>
internal sealed class JobPictureView : Panel
{
    /// <summary>Room round the table for the two labels.</summary>
    private const int LabelRoom = 26;

    private JobPicture? _picture;

    public JobPictureView()
    {
        DoubleBuffered = true;          // no flicker while the window is resized
        ResizeRedraw = true;
        BackColor = Theme.PaperBack;
        Font = Theme.SmallFont;
    }

    /// <summary>The height that shows a table of this width whole, labels included.</summary>
    public static int HeightFor(int width, int labelRoom) =>
        (int)Math.Round((width - 2 * labelRoom) * (458.0 / 635.0)) + 2 * labelRoom;

    /// <summary>Shows a job's picture, or the empty table when there is none.</summary>
    public void ShowPicture(JobPicture? picture)
    {
        _picture = picture;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Graphics graphics = e.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;

        double tableWidth = _picture?.TableWidthMm ?? 635;
        double tableHeight = _picture?.TableHeightMm ?? 458;
        int room = LogicalToDeviceUnits(LabelRoom);
        TableFit fit = TableFit.Inside(ClientSize.Width, ClientSize.Height, tableWidth, tableHeight, room);
        PointF corner = ToScreen(fit, new Point2(0, 0));
        float width = (float)(tableWidth * fit.Scale), height = (float)(tableHeight * fit.Scale);

        using SolidBrush tableBrush = new(Theme.TableBack);
        using Pen tableEdge = new(Theme.TableEdge, 1f);
        graphics.FillRectangle(tableBrush, corner.X, corner.Y, width, height);
        graphics.DrawRectangle(tableEdge, corner.X, corner.Y, width, height);

        if (_picture is not null)
        {
            float lineWidth = Math.Max(1.5f, LogicalToDeviceUnits(3) / 2f);
            foreach (PictureShape shape in _picture.Shapes) Draw(graphics, fit, shape, lineWidth);
        }

        // The home corner: a dot on the corner itself and a word beside it.
        using SolidBrush labelBrush = new(Theme.PaperCaption);
        float dot = LogicalToDeviceUnits(8);
        graphics.FillEllipse(labelBrush, corner.X - dot / 2, corner.Y - dot / 2, dot, dot);
        graphics.DrawString("Home corner", Font, labelBrush, corner.X + dot, corner.Y - room + 2);

        const string Front = "Front of the laser";
        SizeF frontSize = graphics.MeasureString(Front, Font);
        graphics.DrawString(Front, Font, labelBrush, corner.X + (width - frontSize.Width) / 2, corner.Y + height + 3);
    }

    private static void Draw(Graphics graphics, TableFit fit, PictureShape shape, float lineWidth)
    {
        Color color = shape.Color is Rgb layerColor ? Theme.OnPaper(Theme.From(layerColor)) : Color.Black;
        if (shape.Filled)
        {
            using GraphicsPath area = new() { FillMode = shape.EvenOdd ? FillMode.Alternate : FillMode.Winding };
            foreach (IReadOnlyList<Point2> outline in shape.Outlines)
            {
                if (outline.Count >= 3) area.AddPolygon(outline.Select(p => ToScreen(fit, p)).ToArray());
            }
            using SolidBrush fill = new(color);
            graphics.FillPath(fill, area);
        }
        else
        {
            using Pen line = new(color, lineWidth);
            foreach (IReadOnlyList<Point2> path in shape.Outlines)
            {
                if (path.Count >= 2) graphics.DrawLines(line, path.Select(p => ToScreen(fit, p)).ToArray());
            }
        }
    }

    private static PointF ToScreen(TableFit fit, Point2 mm)
    {
        Point2 point = fit.ToView(mm);
        return new PointF((float)point.X, (float)point.Y);
    }
}
