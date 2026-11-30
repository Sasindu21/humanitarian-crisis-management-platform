using System.Text.RegularExpressions;

namespace HumanitarianCrisis.Api.Operations;

/// <summary>
/// Renders the fixed case-notice texts in English, Sinhala or Tamil for external channels.
/// Unknown texts are returned unchanged in English rather than machine-translated.
/// Sinhala and Tamil wording should be reviewed by native speakers before production use.
/// </summary>
public static partial class NoticeLocalizer
{
    private static readonly Dictionary<string, (string Si, string Ta)> Fixed = new(StringComparer.Ordinal)
    {
        ["Work has started on your assistance request."] =
            ("ඔබගේ සහාය ඉල්ලීමේ වැඩ ආරම්භ කර ඇත.", "உங்கள் உதவிக் கோரிக்கைக்கான பணி தொடங்கியுள்ளது."),
        ["Your assistance request has been completed. You can now provide feedback."] =
            ("ඔබගේ සහාය ඉල්ලීම අවසන් කර ඇත. දැන් ඔබට ප්‍රතිචාර දැක්විය හැක.", "உங்கள் உதவிக் கோரிக்கை நிறைவு செய்யப்பட்டது. இப்போது கருத்து தெரிவிக்கலாம்."),
        ["Your assistance request has been cancelled following staff review."] =
            ("නිලධාරී සමාලෝචනයෙන් පසු ඔබගේ සහාය ඉල්ලීම අවලංගු කර ඇත.", "அலுவலர் மதிப்பாய்வின் பின் உங்கள் உதவிக் கோரிக்கை ரத்து செய்யப்பட்டது."),
        ["Your request has been assigned to a case staff member."] =
            ("ඔබගේ ඉල්ලීම නිලධාරියෙකුට පවරා ඇත.", "உங்கள் கோரிக்கை வழக்கு அலுவலரிடம் ஒப்படைக்கப்பட்டுள்ளது."),
        ["Your request has been escalated for coordinator attention."] =
            ("ඔබගේ ඉල්ලීම සම්බන්ධීකරණ නිලධාරියාගේ අවධානය සඳහා යොමු කර ඇත.", "உங்கள் கோரிக்கை ஒருங்கிணைப்பாளரின் கவனத்திற்கு அனுப்பப்பட்டுள்ளது."),
        ["The escalation review for your request has been completed."] =
            ("ඔබගේ ඉල්ලීමේ ඉහළ මට්ටමේ සමාලෝචනය අවසන් කර ඇත.", "உங்கள் கோரிக்கையின் மேல்நிலை மதிப்பாய்வு நிறைவடைந்தது."),
        ["A coordinator reserved supplies for your assistance request."] =
            ("ඔබගේ සහාය ඉල්ලීම සඳහා සම්බන්ධීකාරකයෙකු සැපයුම් වෙන් කළේය.",
             "உங்கள் உதவிக் கோரிக்கைக்காக ஒருங்கிணைப்பாளர் ஒருவர் பொருட்களை ஒதுக்கியுள்ளார்."),
        ["A coordinator released the shelter placement on your request."] =
            ("ඔබගේ ඉල්ලීමේ නවාතැන් ස්ථානගත කිරීම සම්බන්ධීකාරකයෙකු නිදහස් කළේය.",
             "உங்கள் கோரிக்கையிலுள்ள தங்குமிட ஒதுக்கீட்டை ஒருங்கிணைப்பாளர் ஒருவர் விடுவித்துள்ளார்."),
        ["A coordinator approved your assistance request."] =
            ("ඔබගේ සහාය ඉල්ලීම සම්බන්ධීකාරකයෙකු අනුමත කළේය.",
             "உங்கள் உதவிக் கோரிக்கையை ஒருங்கிணைப்பாளர் ஒருவர் அங்கீகரித்துள்ளார்."),
        ["A coordinator declined the automated recommendation for your assistance request."] =
            ("ඔබගේ සහාය ඉල්ලීම සඳහා වූ ස්වයංක්‍රීය නිර්දේශය සම්බන්ධීකාරකයෙකු ප්‍රතික්ෂේප කළේය.",
             "உங்கள் உதவிக் கோரிக்கைக்கான தானியங்கு பரிந்துரையை ஒருங்கிணைப்பாளர் ஒருவர் நிராகரித்துள்ளார்."),
    };

    private static readonly Dictionary<string, (string Si, string Ta)> AllocationStatus = new(StringComparer.Ordinal)
    {
        ["pending"] = ("පොරොත්තුවෙන්", "நிலுவையில்"),
        ["approved"] = ("අනුමත", "அங்கீகரிக்கப்பட்டது"),
        ["rejected"] = ("ප්‍රතික්ෂේපිත", "நிராகரிக்கப்பட்டது"),
        ["dispatched"] = ("යවන ලදී", "அனுப்பப்பட்டது"),
        ["delivered"] = ("භාර දෙන ලදී", "வழங்கப்பட்டது"),
        ["cancelled"] = ("අවලංගු කරන ලදී", "ரத்து செய்யப்பட்டது"),
    };

    [GeneratedRegex("^A coordinator marked a resource allocation as (?<status>[a-z]+)\\.$")]
    private static partial Regex AllocationPattern();

    [GeneratedRegex("^A coordinator recorded a shelter placement for (?<people>\\d+) people on your request\\.$")]
    private static partial Regex PlacementPattern();

    public static string Localize(string message, string? language)
    {
        if (language is not ("si" or "ta")) return message;
        var sinhala = language == "si";
        if (Fixed.TryGetValue(message, out var fixedText)) return sinhala ? fixedText.Si : fixedText.Ta;

        var allocation = AllocationPattern().Match(message);
        if (allocation.Success && AllocationStatus.TryGetValue(allocation.Groups["status"].Value, out var status))
            return sinhala
                ? $"සම්පත් වෙන් කිරීමක තත්ත්වය සම්බන්ධීකාරකයෙකු \"{status.Si}\" ලෙස සටහන් කළේය."
                : $"வள ஒதுக்கீட்டின் நிலையை ஒருங்கிணைப்பாளர் ஒருவர் \"{status.Ta}\" எனக் குறித்துள்ளார்.";

        var placement = PlacementPattern().Match(message);
        if (placement.Success)
        {
            var people = placement.Groups["people"].Value;
            return sinhala
                ? $"ඔබගේ ඉල්ලීම සඳහා පුද්ගලයින් {people} දෙනෙකුට නවාතැන් ස්ථානගත කිරීමක් සම්බන්ධීකාරකයෙකු සටහන් කළේය."
                : $"உங்கள் கோரிக்கைக்காக {people} பேருக்கான தங்குமிட ஒதுக்கீட்டை ஒருங்கிணைப்பாளர் ஒருவர் பதிவு செய்துள்ளார்.";
        }
        return message;
    }
}
