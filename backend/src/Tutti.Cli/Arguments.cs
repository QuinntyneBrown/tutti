namespace Tutti.Cli;

/// <summary>
/// One command's arguments: options that take a value (<c>--name value</c> or <c>--name=value</c>), flags, and the
/// words left over. Anything else is wrong usage. <c>--token</c> is refused by name, so no token lands in a shell's
/// history or a process list (L2-079 AC7).
/// </summary>
public sealed class Arguments
{
    private readonly Dictionary<string, string> _values = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<string>> _all = new(StringComparer.Ordinal);
    private readonly HashSet<string> _flags = new(StringComparer.Ordinal);

    public IReadOnlyList<string> Words { get; }

    private Arguments(List<string> words) => Words = words;

    public string? this[string option] => _values.GetValueOrDefault(option);

    /// <summary>Every value of an option that may be given more than once.</summary>
    public IReadOnlyList<string> All(string option) => _all.GetValueOrDefault(option) ?? [];

    public bool Has(string flag) => _flags.Contains(flag);

    public static Arguments Parse(IEnumerable<string> args, string command, IReadOnlySet<string> options, IReadOnlySet<string>? flags = null)
    {
        var words = new List<string>();
        var parsed = new Arguments(words);
        using var e = args.GetEnumerator();
        var onlyWords = false;
        while (e.MoveNext())
        {
            var arg = e.Current;
            if (onlyWords || arg == "-" || !arg.StartsWith('-'))
            {
                words.Add(arg);
                continue;
            }
            if (arg == "--")
            {
                onlyWords = true;
                continue;
            }
            var name = arg.Split('=', 2)[0];
            if (name is "--token" or "-t")
                throw CliFailure.Usage("tutti reads the token only from TUTTI_TOKEN, never from an argument, so it stays out of your shell's history. Run export TUTTI_TOKEN=<token> first.");
            if (flags?.Contains(name) == true && !arg.Contains('='))
            {
                parsed._flags.Add(name);
                continue;
            }
            if (!options.Contains(name))
                throw CliFailure.Usage($"tutti {command} has no option {name}. Run tutti --help to see them.");
            string value;
            if (arg.Contains('=')) value = arg[(name.Length + 1)..];
            else if (e.MoveNext()) value = e.Current;
            else throw CliFailure.Usage($"{name} needs a value.");
            parsed._values[name] = value;
            if (!parsed._all.TryGetValue(name, out var all)) parsed._all[name] = all = [];
            all.Add(value);
        }
        return parsed;
    }
}
