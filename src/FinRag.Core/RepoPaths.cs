namespace FinRag.Core;

/// <summary>Пути относительно корня репозитория (папка с FinRag.slnx), откуда бы ни запускали приложение.</summary>
public static class RepoPaths
{
    private static readonly Lazy<string> RootLazy = new(FindRoot);

    public static string Root => RootLazy.Value;

    public static string Resolve(string path) => Path.IsPathRooted(path) ? path : Path.GetFullPath(Path.Combine(Root, path));

    private static string FindRoot()
    {
        foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
                if (File.Exists(Path.Combine(dir.FullName, "FinRag.slnx"))) return dir.FullName;
        }
        return Directory.GetCurrentDirectory();
    }
}
