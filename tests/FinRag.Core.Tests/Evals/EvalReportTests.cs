using FinRag.Evals;

namespace FinRag.Core.Tests.Evals;

public class EvalReportTests
{
    private const string Table = "# Эксперименты\n\n| Дата | Эксперимент |\n|---|---|\n| 1 | E1 |\n";

    [Fact]
    public void Row_goes_to_the_end_of_the_runs_table_not_of_the_file()
    {
        const string notes = "\n## Подбор\n\n| Ранжирование | MRR |\n|---|---|\n| BM25 | 0.5 |\n\n## Выводы\n\n- заметка\n";

        Assert.Equal(Table + "| 2 | E2 |\n" + notes, EvalReport.AddRow(Table + notes, "| 2 | E2 |"));
    }

    [Fact]
    public void Rows_keep_their_order_when_added_one_by_one()
    {
        var journal = EvalReport.AddRow(EvalReport.AddRow(Table, "| 2 | E2 |"), "| 3 | E3 |");
        Assert.Equal(Table + "| 2 | E2 |\n| 3 | E3 |\n", journal);
    }

    [Fact]
    public void Windows_line_endings_are_kept()
    {
        var journal = (Table + "\n## Выводы\n").ReplaceLineEndings("\r\n");
        var expected = (Table + "| 2 | E2 |\n\n## Выводы\n").ReplaceLineEndings("\r\n");

        Assert.Equal(expected, EvalReport.AddRow(journal, "| 2 | E2 |"));
    }

    [Theory]
    [InlineData("| Дата |\n| 1 |", "| Дата |\n| 1 |\n| 2 |\n")] // нет перевода строки в конце файла
    [InlineData("# Заметки\n", "# Заметки\n| 2 |\n")] // таблицы нет
    public void Edge_cases(string journal, string expected) => Assert.Equal(expected, EvalReport.AddRow(journal, "| 2 |"));
}
