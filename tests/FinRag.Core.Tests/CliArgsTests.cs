namespace FinRag.Core.Tests;

public class CliArgsTests
{
    private static CliArgs Parse(params string[] args) => CliArgs.Parse(args, flags: ["--force"], options: ["--max", "--mode"]);

    [Fact]
    public void Flags_and_options_are_parsed()
    {
        var args = Parse("--force", "--max", "600", "--mode", "naive");

        Assert.True(args.Has("--force"));
        Assert.Equal(600, args.GetInt("--max"));
        Assert.Equal(ExtractionMode.Naive, args.GetEnum<ExtractionMode>("--mode"));
    }

    [Fact]
    public void Missing_option_is_null()
    {
        var args = Parse();
        Assert.Null(args.GetInt("--max"));
        Assert.Null(args.GetEnum<ExtractionMode>("--mode"));
    }

    [Fact]
    public void Config_overrides_are_passed_through_and_not_swallowed_by_flags() =>
        Assert.Equal(["--Rag:ChatModel=x", "--Rag:TopK=5"], Parse("--force", "--Rag:ChatModel=x", "--Rag:TopK", "5").ConfigArgs);

    [Theory]
    [InlineData("--fource")]
    [InlineData("--max")]
    [InlineData("--max", "--force")]
    public void Unknown_argument_or_missing_value_is_an_error(params string[] args) =>
        Assert.Throws<CliException>(() => Parse(args));

    [Fact]
    public void Invalid_values_are_errors()
    {
        Assert.Throws<CliException>(() => Parse("--max", "abc").GetInt("--max"));
        Assert.Throws<CliException>(() => Parse("--mode", "naiv").GetEnum<ExtractionMode>("--mode"));
        Assert.Throws<CliException>(() => Parse("--mode", "7").GetEnum<ExtractionMode>("--mode"));
    }
}
