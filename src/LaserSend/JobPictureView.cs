using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using MercuryLaser.Conversion;
using MercuryLaser.Geometry;
using MercuryLaser.Machine;

namespace LaserSend;

/// <summary>
/// Draws the job on the laser's table, seen from above with the front of the laser at
/// the bottom: the table's outline, the home corner marked, engraved areas filled in and
/// cut lines drawn, each in its LightBurn layer's color. The corner LightBurn measures
/// from is marked too, with arrows for x and y.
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
    public int HeightFor(int width)
    {
        int room = LogicalToDeviceUnits(LabelRoom);
        return (int)Math.Round((width - 2 * room) * (MercuryMachine.TableYmm / MercuryMachine.TableXmm)) + 2 * room;
    }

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

        double tableWidth = _picture?.TableWidthMm ?? MercuryMachine.TableXmm;
        double tableHeight = _picture?.TableHeightMm ?? MercuryMachine.TableYmm;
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

        OriginMark? origin = _picture?.Origin;
        bool originAtHome = origin is not null && origin.PositionMm.X < 1 && origin.PositionMm.Y < 1;
        bool originAtFront = origin is not null && origin.PositionMm.Y > tableHeight / 2;
        bool originOnRight = origin is not null && origin.PositionMm.X > tableWidth / 2;

        // The home corner: a dot on the corner itself and a word beside it.
        using SolidBrush labelBrush = new(Theme.PaperCaption);
        float dot = LogicalToDeviceUnits(8);
        graphics.FillEllipse(labelBrush, corner.X - dot / 2, corner.Y - dot / 2, dot, dot);
        string home = originAtHome ? "Home corner, and LightBurn's 0, 0" : "Home corner";
        graphics.DrawString(home, Font, labelBrush, corner.X + dot, corner.Y - room + 2);

        // In the middle, unless the origin's own label needs that end of the front edge.
        const string Front = "Front of the laser";
        SizeF frontSize = graphics.MeasureString(Front, Font);
        float frontX = !originAtFront ? corner.X + (width - frontSize.Width) / 2
            : originOnRight ? corner.X
            : corner.X + width - frontSize.Width;
        graphics.DrawString(Front, Font, labelBrush, frontX, corner.Y + height + 3);

        if (origin is not null)
            DrawOrigin(graphics, fit, origin, new RectangleF(corner.X, corner.Y, width, height), room, labelled: !originAtHome);
    }

    /// <summary>
    /// Marks the corner LightBurn measures from: a colored dot on the corner, an arrow each
    /// for the way x and y grow, and its name just outside the table. This is the one place
    /// that says which corner is 0, 0, so it is drawn in a color nothing else here uses.
    /// </summary>
    private void DrawOrigin(Graphics graphics, TableFit fit, OriginMark origin, RectangleF table, int room, bool labelled)
    {
        PointF at = ToScreen(fit, origin.PositionMm);
        float reach = LogicalToDeviceUnits(36);
        float dot = LogicalToDeviceUnits(10);
        int xStep = origin.XToTheRight ? 1 : -1;
        int yStep = origin.YTowardTheBack ? -1 : 1;     // the back of the laser is the top of the picture

        using SolidBrush brush = new(Theme.OriginMark);
        using Pen arrow = new(Theme.OriginMark, Math.Max(2f, LogicalToDeviceUnits(2)));
        using AdjustableArrowCap head = new(4, 5);
        arrow.CustomEndCap = head;
        PointF xTip = new(at.X + xStep * reach, at.Y);
        PointF yTip = new(at.X, at.Y + yStep * reach);
        graphics.DrawLine(arrow, at, xTip);
        graphics.DrawLine(arrow, at, yTip);
        graphics.FillEllipse(brush, at.X - dot / 2, at.Y - dot / 2, dot, dot);

        // The letters go inside the table, clear of its edge and of the arrows.
        SizeF letter = graphics.MeasureString("X", Font);
        graphics.DrawString("X", Font, brush,
            xStep > 0 ? xTip.X + 3 : xTip.X - letter.Width - 3,
            yStep < 0 ? at.Y - letter.Height - 2 : at.Y + 2);
        graphics.DrawString("Y", Font, brush,
            xStep > 0 ? at.X + 4 : at.X - letter.Width - 4,
            yStep < 0 ? yTip.Y - letter.Height : yTip.Y);

        if (!labelled) return;
        string name = $"LightBurn's 0, 0: {origin.Corner}";
        SizeF nameSize = graphics.MeasureString(name, Font);
        float nameX = xStep > 0 ? table.Left : table.Right - nameSize.Width;
        float nameY = yStep < 0 ? table.Bottom + 3 : table.Top - room + 2;
        graphics.DrawString(name, Font, brush, nameX, nameY);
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
