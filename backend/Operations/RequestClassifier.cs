namespace HumanitarianCrisis.Api.Operations;

/// <summary>
/// Automatic assistance-request classification: suggests the most likely category from the free-text
/// description using English, Sinhala and Tamil keywords. Advisory only: the suggestion is shown to the
/// human reviewer in the AI recommendation's reasons and never changes the request's category.
/// </summary>
public static class RequestClassifier
{
    private static readonly (string Category, string[] Keywords)[] Categories =
    [
        ("Rescue", ["trapped", "stranded", "rescue", "drowning", "collapsed", "stuck", "roof", "boat", "සිරවී", "බේරා", "ගිලෙ", "சிக்கி", "மீட்", "மூழ்"]),
        ("Medicine", ["medicine", "medication", "insulin", "injured", "injury", "sick", "fever", "diabetes", "pregnant", "doctor", "ඖෂධ", "බෙහෙත්", "තුවාල", "අසනීප", "மருந்து", "காயம்", "நோய்", "காய்ச்சல்"]),
        ("Water", ["water", "drinking", "thirst", "well", "ජලය", "වතුර", "පානීය", "நீர்", "தண்ணீர்", "குடிநீர்"]),
        ("Food", ["food", "rice", "meal", "ration", "hungry", "milk powder", "baby food", "ආහාර", "සහල්", "කෑම", "உணவு", "அரிசி", "பசி"]),
        ("Shelter", ["shelter", "house flooded", "homeless", "roof gone", "tent", "place to stay", "නවාතැන්", "නිවස", "தங்குமிட", "வீடு"]),
        ("Transport", ["transport", "vehicle", "evacuate", "lift", "ride", "bus", "hospital transfer", "ප්‍රවාහන", "වාහන", "போக்குவரத்து", "வாகன"]),
        ("Accessibility", ["wheelchair", "disabled", "disability", "blind", "deaf", "mobility", "bedridden", "රෝද පුටු", "ආබාධ", "சக்கர நாற்காலி", "மாற்றுத்திறன்"]),
    ];

    /// <returns>The single best-matching category, or null when the text gives no clear signal.</returns>
    public static string? Suggest(string? description)
    {
        var text = (description ?? "").ToLowerInvariant();
        var scores = Categories
            .Select(category => (category.Category, Hits: category.Keywords.Count(keyword => text.Contains(keyword, StringComparison.Ordinal))))
            .Where(row => row.Hits > 0)
            .OrderByDescending(row => row.Hits)
            .ToList();
        if (scores.Count == 0 || (scores.Count > 1 && scores[0].Hits == scores[1].Hits)) return null;
        return scores[0].Category;
    }

    /// <summary>A reason line for the reviewer comparing the requester's category with the suggestion.</summary>
    public static string Explain(string selectedCategory, string? description)
    {
        var suggestion = Suggest(description);
        return suggestion is null ? $"Automatic classification: no clear category in the description; keep {selectedCategory} after review."
            : suggestion == selectedCategory ? $"Automatic classification agrees with the selected category ({selectedCategory})."
            : $"Automatic classification suggests {suggestion}, but the requester selected {selectedCategory}. Check the category before acting.";
    }
}
