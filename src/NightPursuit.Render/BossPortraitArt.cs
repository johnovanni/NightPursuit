using NightPursuit.Core.Missions;
using NightPursuit.Render.Drawing;

namespace NightPursuit.Render;

/// <summary>
/// A boss seen from behind in a 300x180 picture, for the briefing: the same outline tables (<see cref="BossShapes"/>) and the
/// same line-art pens as the boss in play, in the boss colour. Open outlines with gaps and no line along the base. What shows
/// the look is the shape (two fins, four fins, a raised cabin), not the colour. The Windows briefing and the phone briefing
/// both draw it through <see cref="IDrawingContext"/>.
/// </summary>
public static class BossPortraitArt
{
    public const double Width = 300, Height = 180;

    const double Scale = 95;        // pixels per metre
    const double HalfWidthM = 1.2;  // half of the boss's 2.4 m width
    const double Ground = 165;      // the road's y in the picture

    public static void Draw(IDrawingContext dc, BossLook look)
    {
        double cx = Width / 2, halfW = HalfWidthM * Scale;
        Point P(double x, double y) => new(cx + x * halfW, Ground - y * Scale);

        var colour = LineArt.ColorOf(Neon.BossCar);
        var outline = LineArt.Outline(colour, 1);
        var detail = LineArt.Detail(colour, 1);

        // The tyres: only the outer side, as on the boss in play.
        double wheel = 0.28 * Scale, ww = 0.3 * Scale;
        var tyres = new LineBatch();
        foreach (int side in Projector.Sides)
        {
            double outer = cx + side * (halfW - ww / 2) + side * ww / 2;
            tyres.Line(new Point(outer, Ground - 0.224 * Scale), new Point(outer, Ground - 0.224 * Scale + wheel));
        }

        dc.DrawGeometry(Neon.Black, null, BossShapes.PiecesFill(look, P));
        foreach (var line in BossShapes.PieceLines(look, P)) LineArt.Draw(dc, line, outline);
        dc.DrawGeometry(Neon.Black, null, BossShapes.BodyFill(look, P));

        var edge = BossShapes.Edge(look, P);
        double total = 0, toShoulder = 0;
        int half = edge.Count / 2;
        for (int i = 1; i < edge.Count; i++)
        {
            total += (edge[i] - edge[i - 1]).Length;
            if (i == half) toShoulder = total;
        }
        double sh = total > 0 ? toShoulder / total : 0.6;
        LineArt.Draw(dc, LineArt.Polyline(edge, (0.1, 0.14), (sh + 0.02, sh + 0.07)), outline);
        tyres.Draw(dc, detail);

        // The gold-trimmed tail strip (as wide as the body is) and the exhaust ring.
        double stripHalf = 0.94 * BossShapes.Widening(look);
        var strip = new Rect(P(-stripHalf, 0.66), P(stripHalf, 0.5));
        dc.DrawRectangle(Neon.TailLight, null, strip);
        LineArt.Draw(dc, new RectangleGeometry(strip), LineArt.Detail(LineArt.ColorOf(Neon.BossTrim), 1));
        LineArt.Draw(dc, new EllipseGeometry(P(0, 0.33), 0.15 * Scale, 0.1 * Scale), detail);
    }
}
