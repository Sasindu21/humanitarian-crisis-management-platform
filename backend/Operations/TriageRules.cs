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
    private static readonly string[] SinhalaUncertainty =
        ["සමහරවිට", "විය හැක", "ඇති බවට සැක", "තහවුරු කර නැත", "අනුමාන"];
    private static readonly string[] TamilUncertainty =
        ["இருக்கலாம்", "சந்தேகம்", "உறுதி செய்யப்படவில்லை", "உறுதிப்படுத்தப்படவில்லை", "ஒருவேளை"];
    private static readonly string[] SinhalaNegation =
        ["නැත", "නොමැත", "නොවේ", "නොමැති", "නැති", "නොසිටි"];
    private static readonly string[] TamilNegation =
        ["இல்லை", "இல்லாத", "இல்லாமல்", "இல்லை என்று", "இருக்கவில்லை", "சிக்கவில்லை"];
    private static readonly Rule[] Rules =
    [
        new("Immediate threat to life", 80, true,
            new(@"\b(?:trapped|drowning|unconscious|cannot breathe|can't breathe|not breathing|severe bleeding|life[- ]threatening)\b", Options),
            ["ගොඩනැගිල්ලක සිරවී", "ගංවතුරේ සිරවී", "දියේ ගිලෙමින්", "හුස්ම ගැනීමට නොහැකි", "සිහිසුන්", "අධික රුධිර වහනය"],
            ["கட்டிடத்தில் சிக்கி", "வெள்ளத்தில் சிக்கி", "நீரில் மூழ்கி", "மூச்சு விட முடியவில்லை", "நினைவிழந்த", "கடுமையான இரத்தப்போக்கு"]),
        new("Active hazard", 30, false,
            new(@"\b(?:rising water|building collapse|landslide|washed away|rapid flooding)\b", Options),
            ["ජල මට්ටම ඉහළ යයි", "ගංවතුර ඉහළ යයි", "නායයෑම", "ගොඩනැගිල්ල කඩා වැටීම"],
            ["நீர்மட்டம் உயர்கிறது", "வெள்ளம் அதிகரித்து", "நிலச்சரிவு", "கட்டிடம் இடிந்து"]),
        new("Lack of essentials", 25, false,
            new(@"\b(?:no drinking water|no clean water|no food|out of medication|without shelter)\b", Options),
            ["පානීය ජලය නැත", "පිරිසිදු ජලය නැත", "ආහාර නැත", "ඖෂධ අවසන්", "නවාතැන් නැත"],
            ["குடிநீர் இல்லை", "சுத்தமான தண்ணீர் இல்லை", "உணவு இல்லை", "மருந்து தீர்ந்தது", "தங்குமிடம் இல்லை"])
    ];

    public static Assessment Assess(string category, string description, int people)
    {
        var score = category switch { "Rescue" => 45, "Medicine" => 30, _ => 15 };
        var reasons = new List<string> { $"Request type: {category} (+{score})." };
        var clauses = ClauseBoundary.Split(description.Replace('’', '\''));
        var confirmedCount = 0;
        var needsVerification = false;
        var unverifiedLifeThreat = false;
        var hasSinhala = description.Any(character => character is >= '\u0D80' and <= '\u0DFF');
        var hasTamil = description.Any(character => character is >= '\u0B80' and <= '\u0BFF');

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

            var localizedConfirmed = false;
            var localizedUncertain = false;
            var localizedNegated = false;
            var absenceSignal = rule.Label == "Lack of essentials";
            foreach (var (terms, uncertainty, negation, isAbsenceSignal) in new[]
            {
                (rule.SinhalaTerms, SinhalaUncertainty, SinhalaNegation, absenceSignal),
                (rule.TamilTerms, TamilUncertainty, TamilNegation, absenceSignal)
            })
            {
                foreach (var term in terms)
                foreach (var clause in clauses)
                {
                    var index = clause.IndexOf(term, StringComparison.OrdinalIgnoreCase);
                    if (index < 0) continue;

                    var prefix = clause[..index];
                    var suffix = clause[(index + term.Length)..];
                    if (ContainsAny(prefix, uncertainty) || ContainsAny(suffix, uncertainty))
                        localizedUncertain = true;
                    else if (!isAbsenceSignal
                        && (ContainsAny(prefix, negation) || ContainsAny(suffix, negation)))
                        localizedNegated = true;
                    else localizedConfirmed = true;
                }
            }
            confirmed |= localizedConfirmed;
            uncertain |= localizedUncertain;
            negated |= localizedNegated;
            needsVerification |= localizedConfirmed || localizedUncertain || localizedNegated;

            if (confirmed)
            {
                score += rule.Points;
                confirmedCount++;
                reasons.Add(localizedConfirmed
                    ? $"Localized Sinhala/Tamil keyword signal for {rule.Label} matched (+{rule.Points}); verify meaning and context."
                    : $"{rule.Label} reported (+{rule.Points}).");
            }
            if (negated)
                reasons.Add($"{rule.Label} denied in the text (no points for the denial).");
            if (localizedUncertain)
                reasons.Add($"A localized signal for {rule.Label} is uncertain and contributes no points until verified.");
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

        if (hasSinhala || hasTamil)
        {
            needsVerification = true;
            var languages = string.Join(" and ", new[]
            {
                hasSinhala ? "Sinhala" : null,
                hasTamil ? "Tamil" : null
            }.Where(language => language is not null));
            reasons.Add($"{languages} text detected; localized keyword coverage is limited and requires human verification.");
        }

        var priority = score >= 80 ? "Critical" : score >= 45 ? "High" : score >= 25 ? "Medium" : "Low";
        var confidence = needsVerification ? "Needs verification"
            : confirmedCount >= 2 ? "Strong signals" : confirmedCount == 1 ? "Some signals" : "Limited signals";
        return new Assessment(priority, Math.Min(score, 100), confidence,
            reasons.ToArray(), "rules-v3-i18n", needsVerification);
    }

    internal sealed record Assessment(string Priority, int Score, string Confidence, string[] Reasons, string Method, bool NeedsVerification);

    private sealed record Rule(string Label, int Points, bool LifeThreat, Regex Pattern,
        string[] SinhalaTerms, string[] TamilTerms);

    private static bool ContainsAny(string text, IEnumerable<string> terms) =>
        terms.Any(term => text.Contains(term, StringComparison.OrdinalIgnoreCase));
}
