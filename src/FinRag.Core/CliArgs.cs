using System.Globalization;

namespace FinRag.Core;

/// <summary>Ошибка в аргументах командной строки: показывается пользователю без стека.</summary>
public sealed class CliException(string message) : Exception(message);

/// <summary>
/// Аргументы консольных приложений: флаги («--force») и опции со значением («--max 1200»).
/// Неизвестный аргумент — ошибка: опечатка в имени не должна молча запускать эксперимент с настройками по умолчанию.
/// Аргументы вида «--Rag:ChatModel=…» складываются в <see cref="ConfigArgs"/> и передаются в конфигурацию хоста.
/// </summary>
public sealed class CliArgs
{
    private readonly HashSet<string> _flags = [];
    private readonly Dictionary<string, string> _options = [];
    private readonly List<string> _configArgs = [];

    private CliArgs() { }

    public string[] ConfigArgs => [.. _configArgs];

    public static CliArgs Parse(string[] args, IReadOnlyCollection<string> flags, IReadOnlyCollection<string> options)
    {
        var result = new CliArgs();
        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            if (flags.Contains(arg))
            {
                result._flags.Add(arg);
            }
            else if (options.Contains(arg))
            {
                result._options[arg] = NextValue(args, ref i);
            }
            else if (arg.StartsWith("--", StringComparison.Ordinal) && arg.Contains(':'))
            {
                result._configArgs.Add(arg.Contains('=') ? arg : $"{arg}={NextValue(args, ref i)}");
            }
            else
            {
                throw new CliException($"неизвестный аргумент «{arg}» (список — в --help)");
            }
        }
        return result;
    }

    public bool Has(string flag) => _flags.Contains(flag);

    public string? Get(string option) => _options.GetValueOrDefault(option);

    public int? GetInt(string option) =>
        Get(option) is not { } s ? null
        : int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v
        : throw new CliException($"{option}: «{s}» — не целое число");

    public double? GetDouble(string option) =>
        Get(option) is not { } s ? null
        : double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v
        : throw new CliException($"{option}: «{s}» — не число");

    public T? GetEnum<T>(string option) where T : struct, Enum =>
        Get(option) is not { } s ? null
        : Enum.TryParse<T>(s, ignoreCase: true, out var v) && Enum.IsDefined(v) ? v
        : throw new CliException($"{option}: «{s}» — допустимо {string.Join("|", Enum.GetNames<T>()).ToLowerInvariant()}");

    private static string NextValue(string[] args, ref int i) =>
        i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal)
            ? args[++i]
            : throw new CliException($"{args[i]}: не указано значение");
}
