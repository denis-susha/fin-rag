using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;

namespace FinRag.Core.Pdf;

/// <summary>Отрезок сетки: координата по оси (Y для горизонтали, X для вертикали) и протяжённость вдоль неё.</summary>
internal sealed record GridSegment(double Pos, double Min, double Max);

/// <summary>Линии таблиц на странице (контуры, заливки, тонкие прямоугольники), разделённые на горизонтали и вертикали.</summary>
internal sealed class GridLines
{
    private const double AxisTolerance = 1.0;   // насколько линия может быть «кривой»
    private const double MinHorizontalLength = 15;
    private const double MinVerticalLength = 4;
    private const double MergeTolerance = 1.5;  // склейка близких координат линий

    private readonly List<GridSegment> _horizontal = [];
    private readonly List<GridSegment> _vertical = [];

    private GridLines() { }

    public int HorizontalCount => _horizontal.Count;
    public int VerticalCount => _vertical.Count;

    /// <summary>Y-границы полос-строк сверху вниз.</summary>
    public List<double> RowBounds() => MergeCoords(_horizontal.Select(h => h.Pos)).OrderDescending().ToList();

    /// <summary>X-границы ячеек полосы (слева направо): вертикали, которые пересекают её середину.</summary>
    public List<double> ColumnBounds(double top, double bottom)
    {
        var mid = (top + bottom) / 2;
        return MergeCoords(_vertical.Where(v => v.Min <= mid - 0.5 && v.Max >= mid + 0.5).Select(v => v.Pos));
    }

    public static GridLines FromPage(Page page)
    {
        var grid = new GridLines();
        foreach (var subpath in page.Paths.Where(p => !p.IsClipping).SelectMany(p => p))
        {
            PdfPoint? start = null, current = null;
            foreach (var command in subpath.Commands)
            {
                switch (command)
                {
                    case PdfSubpath.Move move:
                        start = current = move.Location;
                        break;
                    case PdfSubpath.Line line:
                        grid.Add(line.From, line.To);
                        current = line.To;
                        break;
                    case PdfSubpath.CubicBezierCurve curve:
                        current = curve.EndPoint;
                        break;
                    case PdfSubpath.Close when current is { } c && start is { } s:
                        grid.Add(c, s);
                        current = s;
                        break;
                }
            }
        }
        return grid;
    }

    private void Add(PdfPoint a, PdfPoint b)
    {
        var dx = Math.Abs(a.X - b.X);
        var dy = Math.Abs(a.Y - b.Y);
        if (dy <= AxisTolerance && dx >= MinHorizontalLength)
            _horizontal.Add(new GridSegment((a.Y + b.Y) / 2, Math.Min(a.X, b.X), Math.Max(a.X, b.X)));
        else if (dx <= AxisTolerance && dy >= MinVerticalLength)
            _vertical.Add(new GridSegment((a.X + b.X) / 2, Math.Min(a.Y, b.Y), Math.Max(a.Y, b.Y)));
    }

    /// <summary>Сортирует координаты по возрастанию и склеивает близкие.</summary>
    private static List<double> MergeCoords(IEnumerable<double> coords)
    {
        var merged = new List<double>();
        foreach (var c in coords.Order())
        {
            if (merged.Count == 0 || c - merged[^1] > MergeTolerance) merged.Add(c);
        }
        return merged;
    }
}
