using Microsoft.Extensions.Options;

namespace HumanitarianCrisis.Api.Operations.Triage;

public sealed record TriageInput(string Category, string Description, int AffectedPeople);

public sealed record TriageResult(
    string Priority, int Score, string Confidence, string[] Reasons, string Method, bool NeedsVerification);

/// <summary>
/// Strategy contract for producing an advisory triage recommendation. Implementations can be
/// local rules or an external AI service; the controller and human-review workflow stay the same.
/// </summary>
public interface ITriageStrategy
{
    string Name { get; }
    Task<TriageResult> AssessAsync(TriageInput input, CancellationToken cancellationToken);
}

/// <summary>Explainable keyword rules with English, Sinhala and Tamil coverage (default).</summary>
public sealed class RuleBasedTriageStrategy : ITriageStrategy
{
    public const string StrategyName = "RuleBased";
    public string Name => StrategyName;

    public Task<TriageResult> AssessAsync(TriageInput input, CancellationToken cancellationToken)
    {
        var assessment = TriageRules.Assess(input.Category, input.Description, input.AffectedPeople);
        return Task.FromResult(new TriageResult(assessment.Priority, assessment.Score, assessment.Confidence,
            assessment.Reasons, assessment.Method, assessment.NeedsVerification));
    }
}

/// <summary>
/// Conservative fallback used when the configured strategy fails. It looks only at the request
/// category, never lowers a life-safety category below High, and always asks for verification.
/// </summary>
public sealed class CategoryBaselineTriageStrategy : ITriageStrategy
{
    public const string StrategyName = "CategoryBaseline";
    public string Name => StrategyName;

    public Task<TriageResult> AssessAsync(TriageInput input, CancellationToken cancellationToken)
    {
        var (priority, score) = input.Category switch
        {
            "Rescue" => ("High", 60),
            "Medicine" => ("High", 50),
            "Accessibility" => ("High", 45),
            _ => ("Medium", 30)
        };
        return Task.FromResult(new TriageResult(priority, score, "Needs verification",
        [
            $"Fallback assessment from request type only: {input.Category}.",
            "The primary triage strategy was unavailable; a coordinator must verify this priority."
        ], "category-baseline-v1", true));
    }
}

public sealed class TriageOptions
{
    public const string Section = "Triage";
    public string Strategy { get; set; } = RuleBasedTriageStrategy.StrategyName;
}

/// <summary>Factory that selects the configured triage strategy and provides the fallback.</summary>
public interface ITriageStrategyFactory
{
    ITriageStrategy Create();
    ITriageStrategy CreateFallback();
}

public sealed class TriageStrategyFactory(IEnumerable<ITriageStrategy> strategies, IOptions<TriageOptions> options)
    : ITriageStrategyFactory
{
    private readonly Dictionary<string, ITriageStrategy> _strategies =
        strategies.ToDictionary(row => row.Name, StringComparer.OrdinalIgnoreCase);

    public ITriageStrategy Create() =>
        _strategies.TryGetValue(options.Value.Strategy, out var strategy)
            ? strategy
            : throw new InvalidOperationException($"Triage strategy '{options.Value.Strategy}' is not registered.");

    public ITriageStrategy CreateFallback() => _strategies[CategoryBaselineTriageStrategy.StrategyName];
}
