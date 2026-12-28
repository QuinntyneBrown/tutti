namespace Tutti.Node.Agents;

/// <summary>The four ordered model tiers a job or workflow can request (L2-311).</summary>
public enum ModelTier
{
    Frontier,
    DeepWork,
    Balanced,
    Fast,
}

/// <summary>Wire slugs, display labels, and parsing for <see cref="ModelTier"/> (L2-311).</summary>
public static class ModelTiers
{
    public static readonly IReadOnlyList<ModelTier> All =
        [ModelTier.Frontier, ModelTier.DeepWork, ModelTier.Balanced, ModelTier.Fast];

    public static readonly IReadOnlyList<string> Slugs =
        ["frontier", "deep-work", "balanced", "fast"];

    public static readonly IReadOnlyDictionary<ModelTier, string> Empty =
        new Dictionary<ModelTier, string>();

    public static string Slug(ModelTier tier) => tier switch
    {
        ModelTier.Frontier => "frontier",
        ModelTier.DeepWork => "deep-work",
        ModelTier.Balanced => "balanced",
        ModelTier.Fast => "fast",
        _ => throw new ArgumentOutOfRangeException(nameof(tier), tier, null),
    };

    public static string Label(ModelTier tier) => tier switch
    {
        ModelTier.Frontier => "Frontier",
        ModelTier.DeepWork => "Deep Work",
        ModelTier.Balanced => "Balanced",
        ModelTier.Fast => "Fast",
        _ => throw new ArgumentOutOfRangeException(nameof(tier), tier, null),
    };

    /// <summary>Parses an exact lowercase wire slug (<c>frontier</c>, <c>deep-work</c>, <c>balanced</c>, <c>fast</c>).</summary>
    public static bool TryParse(string? slug, out ModelTier tier)
    {
        switch (slug)
        {
            case "frontier": tier = ModelTier.Frontier; return true;
            case "deep-work": tier = ModelTier.DeepWork; return true;
            case "balanced": tier = ModelTier.Balanced; return true;
            case "fast": tier = ModelTier.Fast; return true;
            default: tier = default; return false;
        }
    }

    public static IReadOnlyDictionary<ModelTier, string> Map(string? frontier, string? deepWork, string? balanced, string? fast)
    {
        var map = new Dictionary<ModelTier, string>();
        if (!string.IsNullOrWhiteSpace(frontier)) map[ModelTier.Frontier] = frontier.Trim();
        if (!string.IsNullOrWhiteSpace(deepWork)) map[ModelTier.DeepWork] = deepWork.Trim();
        if (!string.IsNullOrWhiteSpace(balanced)) map[ModelTier.Balanced] = balanced.Trim();
        if (!string.IsNullOrWhiteSpace(fast)) map[ModelTier.Fast] = fast.Trim();
        return map;
    }

    public static IReadOnlyDictionary<ModelTier, string> Merge(
        IReadOnlyDictionary<ModelTier, string> baseline,
        IReadOnlyDictionary<string, string?>? overrides)
    {
        if (overrides is null || overrides.Count == 0) return baseline;
        var map = new Dictionary<ModelTier, string>(baseline);
        foreach (var (key, raw) in overrides)
        {
            if (!TryParse(key, out var tier)) continue;
            var trimmed = raw?.Trim();
            if (string.IsNullOrEmpty(trimmed)) map.Remove(tier);
            else map[tier] = trimmed;
        }
        return map;
    }

    public static IReadOnlyDictionary<string, string?> ToSlugMap(IReadOnlyDictionary<ModelTier, string> tiers)
    {
        var map = new Dictionary<string, string?>(All.Count);
        foreach (var tier in All) map[Slug(tier)] = tiers.GetValueOrDefault(tier);
        return map;
    }
}
