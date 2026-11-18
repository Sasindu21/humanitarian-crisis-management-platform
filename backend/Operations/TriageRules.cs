using System.Text.RegularExpressions;

namespace HumanitarianCrisis.Api.Operations;

internal static class TriageRules
{
    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    private static readonly Regex ClauseBoundary = new(@"[.!?;,:\r\n]+|\b(?:but|however|although|yet)\b", Options);
    private static readonly Regex Negated = new(
        @"\b(?:no(?:body| one| people| residents| children)?|none|not|never|without|isn't|aren't|wasn't|weren't)\b(?:\s+(?:is|are|was|were|been|currently|actually|still|now|ever)){0,3}\s*$",
        Options);
    private static readonly Regex Uncertain = new(
        @"\b(?:maybe|possibly|possible|might|may|unconfirmed|unclear|not sure|not confirmed|reports? of)\b(?:\s+[\w'-]+){0,7}\s*$",
        Options);
    private static readonly Rule[] Rules =
    [
        new("Immediate threat to life", 80, true,
            new(@"\b(?:trapped|drowning|unconscious|cannot breathe|can't breathe|not breathing|severe bleeding|life[- ]threatening)\b", Options)),
        new("Active hazard", 30, false,
            new(@"\b(?:rising water|building collapse|landslide|washed away|rapid flooding)\b", Options)),
        new("Lack of essentials", 25, false,
            new(@"\b(?:no drinking water|no clean water|no food|out of medication|without shelter)\b", Options))
    ];

    public static Assessment Assess(string category, string description, int people)
    {
        var score = category switch { "Rescue" => 45, "Medicine" => 30, _ => 15 };
        var reasons = new List<string> { $"Request type: {category} (+{score})." };
        var clauses = ClauseBoundary.Split(description.Replace('’', '\''));
        var confirmedCount = 0;
        var needsVerification = false;
        var unverifiedLifeThreat = false;

        foreach (var rule in Rules)
        {
            var confirmed = false;
            var uncertain = false;
            var negated = false;
            foreach (var clause in clauses)
            foreach (Match match in rule.Pattern.Matches(clause))
            {
                var prefix = clause[..match.Index];
                if (Uncertain.IsMatch(prefix)) uncertain = true;
                else if (Negated.IsMatch(prefix)) negated = true;
                else confirmed = true;
            }

            if (confirmed)
            {
                score += rule.Points;
                confirmedCount++;
                reasons.Add($"{rule.Label} reported (+{rule.Points}).");
            }
            if (negated)
                reasons.Add($"{rule.Label} denied in the text (no points for the denial).");
            if (uncertain || (confirmed && negated))
            {
                needsVerification = true;
                unverifiedLifeThreat |= rule.LifeThreat && !confirmed;
                reasons.Add($"{rule.Label} needs verification because the wording is uncertain or conflicting.");
            }
        }

        var scalePoints = people >= 100 ? 20 : people >= 20 ? 10 : 0;
        if (scalePoints > 0)
        {
            score += scalePoints;
            reasons.Add($"{people} affected people (+{scalePoints}).");
        }
        if (unverifiedLifeThreat && score < 45)
        {
            score = 45;
            reasons.Add("A possible threat to life sets a minimum priority of High for manual verification.");
        }

        var priority = score >= 80 ? "Critical" : score >= 45 ? "High" : score >= 25 ? "Medium" : "Low";
        var confidence = needsVerification ? "Needs verification"
            : confirmedCount >= 2 ? "Strong signals" : confirmedCount == 1 ? "Some signals" : "Limited signals";
        return new Assessment(priority, Math.Min(score, 100), confidence,
            reasons.ToArray(), "rules-v2", needsVerification);
    }

    internal sealed record Assessment(string Priority, int Score, string Confidence, string[] Reasons, string Method, bool NeedsVerification);

    private sealed record Rule(string Label, int Points, bool LifeThreat, Regex Pattern);
}
