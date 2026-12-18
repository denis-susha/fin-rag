using System.Text.RegularExpressions;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;

namespace FinRag.Core.Pdf;

/// <summary>
/// Восстанавливает строки таблиц по сетке линий страницы.
/// Горизонтальные линии режут страницу на полосы-строки, вертикальные линии,
/// пересекающие полосу, режут её на ячейки. Текст вне таблиц разбивается на визуальные строки.
/// Если над значениями есть шапка с валютами (BYN | USD | EUR | RUB), значения получают префикс «BYN: …».
/// </summary>
public static partial class TableRowReconstructor
{
    public static IReadOnlyList<string> Reconstruct(Page page, TextWriter? debug = null)
    {
        var raw = page.GetWords().Where(w => !string.IsNullOrWhiteSpace(w.Text)).ToList();
        if (raw.Count == 0) return [];

        var bodySize = Median(raw.SelectMany(w => w.Letters).Select(l => l.PointSize));
        var words = VisibleBodyWords(page, raw, bodySize);
        if (words.Count == 0) return [];

        var layout = TextLayout.For(words, bodySize);
        var grid = GridLines.FromPage(page);
        var bounds = grid.RowBounds();
        debug?.WriteLine($"# page {page.Number}: words={words.Count} h={grid.HorizontalCount} v={grid.VerticalCount} bounds={bounds.Count}");

        var blocks = bounds.Count < 2 ? Paragraphs(words, layout) : GridBlocks(words, grid, bounds, layout);
        return Render(blocks.OrderByDescending(b => b.Top));
    }

    /// <summary>
    /// Слова основного текста, видимые на странице. Отбрасываются:
    /// — слова за краем страницы: так PDF рисует продолжение ячейки, перенесённой на следующую страницу
    ///   (иначе текст страницы 2 повторяется на странице 3);
    /// — надстрочные номера сносок («минус 30%²»): в тексте они читаются как цифры значения.
    /// </summary>
    private static List<PlacedWord> VisibleBodyWords(Page page, List<Word> words, double bodySize)
    {
        return words
            .Where(w => OnPage(w.BoundingBox) && !IsFootnoteMarker(w))
            .Select(w => new PlacedWord(w.Text, w.BoundingBox, w.Letters[0].StartBaseLine.Y + bodySize * 0.3))
            .ToList();

        bool OnPage(PdfRectangle box)
        {
            var (cx, cy) = ((box.Left + box.Right) / 2, (box.Bottom + box.Top) / 2);
            return cx >= 0 && cx <= page.Width && cy >= 0 && cy <= page.Height;
        }

        bool IsFootnoteMarker(Word w) =>
            FootnoteMarker().IsMatch(w.Text) && w.Letters.Average(l => l.PointSize) < bodySize * 0.8;
    }

    /// <summary>Блоки страницы с сеткой: строки таблиц внутри неё, абзацы — снаружи и в полосах без колонок.</summary>
    private static IEnumerable<Block> GridBlocks(List<PlacedWord> words, GridLines grid, List<double> bounds, TextLayout layout)
    {
        var outside = words.Where(w => w.CenterY > bounds[0] || w.CenterY < bounds[^1]).ToList();
        foreach (var block in Paragraphs(outside, layout)) yield return block;

        foreach (var (top, bottom) in bounds.Zip(bounds.Skip(1)))
        {
            var inBand = words.Where(w => w.CenterY <= top && w.CenterY > bottom).ToList();
            if (inBand.Count == 0) continue;

            var columns = grid.ColumnBounds(top, bottom);
            if (columns.Count < 2)
            {
                // Полоса без колонок (абзац между таблицами, заголовок).
                foreach (var block in Paragraphs(inBand, layout)) yield return block;
            }
            else
            {
                yield return new Block(inBand.Max(w => w.Box.Top), SplitCells(inBand, columns, layout));
            }
        }
    }

    /// <summary>Раскладывает слова полосы по ячейкам; крайние ячейки — текст левее первой и правее последней вертикали.</summary>
    private static List<Cell> SplitCells(List<PlacedWord> words, List<double> columns, TextLayout layout)
    {
        double[] edges = [double.NegativeInfinity, .. columns, double.PositiveInfinity];
        var cells = new List<Cell>();
        foreach (var (left, right) in edges.Zip(edges.Skip(1)))
        {
            var inCell = words.Where(w => w.CenterX >= left && w.CenterX < right).ToList();
            if (inCell.Count == 0) continue;
            var cell = Cell.Of(VisualLines(inCell, layout.LineTolerance).SelectMany(l => l.Words).ToList());
            cells.Add(cell with
            {
                Left = double.IsInfinity(left) ? cell.Left : left,
                Right = double.IsInfinity(right) ? cell.Right : right,
            });
        }
        return cells;
    }

    /// <summary>Склеивает ячейки строк в текст и проставляет валюты из шапки.</summary>
    private static List<string> Render(IEnumerable<Block> blocks)
    {
        var result = new List<string>();
        List<Cell>? header = null;

        foreach (var block in blocks)
        {
            var cells = block.Cells.Where(c => c.Text.Length > 0).ToList();
            if (cells.Count == 0) continue;

            var currencyCells = cells.Where(c => CurrencyHeader().IsMatch(c.Text)).ToList();
            if (currencyCells.Count >= 2)
            {
                header = currencyCells;
                var labels = cells.Except(currencyCells).Select(c => c.Text);
                result.Add(string.Join(" | ", [.. labels, "колонки: " + string.Join(" | ", currencyCells.Select(c => c.Text))]));
                continue;
            }

            var first = cells[0].Text;
            if (first.StartsWith("Примечани", StringComparison.OrdinalIgnoreCase) || SectionHeading().IsMatch(first))
                header = null;

            result.Add(string.Join(" | ", cells.Select(c => WithCurrency(c, header))));
        }
        return result;
    }

    private static string WithCurrency(Cell cell, List<Cell>? header)
    {
        if (header is null) return cell.Text;
        // Ячейка-значение должна лежать в основном под колонками шапки,
        // иначе это подпись/подзаголовок, растянутый на всю ширину.
        var columns = header.Where(h => Overlap(h, cell) >= 0.5 * (h.Right - h.Left)).ToList();
        var covered = columns.Sum(h => Overlap(h, cell));
        if (columns.Count == 0 || covered < 0.6 * (cell.Right - cell.Left)) return cell.Text;
        return $"{string.Join("/", columns.Select(h => h.Text))}: {cell.Text}";
    }

    private static double Overlap(Cell a, Cell b) => Math.Max(0, Math.Min(a.Right, b.Right) - Math.Max(a.Left, b.Left));

    /// <summary>
    /// Текст вне сетки: визуальные строки склеиваются в абзацы, если расстояние между ними
    /// не больше обычного межстрочного шага и следующая строка не начинается с маркера списка.
    /// </summary>
    private static IEnumerable<Block> Paragraphs(List<PlacedWord> words, TextLayout layout)
    {
        List<PlacedWord>? paragraph = null;
        double prevY = 0, top = 0;
        foreach (var line in VisualLines(words, layout.LineTolerance))
        {
            var startsItem = ListItemStart().IsMatch(line.Words[0].Text);
            if (paragraph is not null && prevY - line.CenterY <= layout.ParagraphGap && !startsItem)
            {
                paragraph.AddRange(line.Words);
            }
            else
            {
                if (paragraph is not null) yield return new Block(top, [Cell.Of(paragraph)]);
                paragraph = [.. line.Words];
                top = line.Top;
            }
            prevY = line.CenterY;
        }
        if (paragraph is not null) yield return new Block(top, [Cell.Of(paragraph)]);
    }

    /// <summary>Группирует слова в визуальные строки по центру Y, внутри строки — слева направо.</summary>
    private static List<VisualLine> VisualLines(List<PlacedWord> words, double tolerance)
    {
        var lines = new List<VisualLine>();
        foreach (var w in words.OrderByDescending(w => w.CenterY))
        {
            if (lines.Count > 0 && Math.Abs(lines[^1].CenterY - w.CenterY) <= tolerance) lines[^1].Add(w);
            else lines.Add(new VisualLine(w));
        }
        foreach (var l in lines) l.Words.Sort((a, b) => a.Box.Left.CompareTo(b.Box.Left));
        return lines;
    }

    private static double Median(IEnumerable<double> xs)
    {
        var a = xs.Order().ToArray();
        return a.Length == 0 ? 0 : a[a.Length / 2];
    }

    // «BYN», «USD/EUR/RUB», «валюта счета» не входит — это подпись, а не колонка.
    [GeneratedRegex(@"^(BYN|USD|EUR|RUB|CNY)(\s*/\s*(BYN|USD|EUR|RUB|CNY))*$")]
    private static partial Regex CurrencyHeader();

    // «1.», «2.3.», «-», «•», «а)», «*», «**»
    [GeneratedRegex(@"^(\d+(\.\d+)*\.?|[-–—•]|[а-я]\)|\*+)$")]
    private static partial Regex ListItemStart();

    // «2», «3:», «2,3,4,5», «6,8»
    [GeneratedRegex(@"^\d{1,2}(,\d{1,2})*[:.]?$")]
    private static partial Regex FootnoteMarker();

    // «3.2. Операции с использованием карточек», «Подраздел 8.20.», «Раздел 3 …»
    [GeneratedRegex(@"^((Под)?[Рр]аздел\s|\d+\.\d+\.\s+[А-ЯЁ])")]
    private static partial Regex SectionHeading();

    /// <param name="LineTolerance">Разброс центров слов внутри одной визуальной строки.</param>
    /// <param name="ParagraphGap">Наибольший межстрочный шаг внутри абзаца.</param>
    private sealed record TextLayout(double LineTolerance, double ParagraphGap)
    {
        public static TextLayout For(List<PlacedWord> words, double bodySize)
        {
            var medianHeight = Median(words.Select(w => w.Box.Height));
            return new TextLayout(Math.Max(2.0, medianHeight * 0.5), Math.Max(bodySize, medianHeight * 1.3) * 1.7);
        }
    }

    /// <param name="CenterY">Середина строчных букв: базовая линия + 0.3 кегля. В отличие от центра рамки,
    /// не «проседает» у коротких слов без выносных элементов («в», «для»).</param>
    private sealed record PlacedWord(string Text, PdfRectangle Box, double CenterY)
    {
        public double CenterX => (Box.Left + Box.Right) / 2;
    }

    private sealed record Cell(string Text, double Left, double Right)
    {
        public static Cell Of(List<PlacedWord> words) =>
            new(TextNormalizer.JoinFragments(words.Select(w => w.Text)), words.Min(w => w.Box.Left), words.Max(w => w.Box.Right));
    }

    private sealed record Block(double Top, List<Cell> Cells);

    private sealed class VisualLine
    {
        private double _sumY;

        public VisualLine(PlacedWord first) => Add(first);

        public List<PlacedWord> Words { get; } = [];
        public double CenterY => _sumY / Words.Count;
        public double Top => Words.Max(w => w.Box.Top);

        public void Add(PlacedWord w)
        {
            Words.Add(w);
            _sumY += w.CenterY;
        }
    }
}
