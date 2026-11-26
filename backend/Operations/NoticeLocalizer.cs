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
        ["A coordinator reserved supplies for your assistance request."] =
            ("ඔබගේ සහාය ඉල්ලීම සඳහා සම්බන්ධීකාරකයෙකු සැපයුම් වෙන් කළේය.",
             "உங்கள் உதவிக் கோரிக்கைக்காக ஒருங்கிணைப்பாளர் ஒருவர் பொருட்களை ஒதுக்கியுள்ளார்."),
        ["A coordinator released the shelter placement on your request."] =
            ("ඔබගේ ඉල්ලීමේ නවාතැන් ස්ථානගත කිරීම සම්බන්ධීකාරකයෙකු නිදහස් කළේය.",
             "உங்கள் கோரிக்கையிலுள்ள தங்குமிட ஒதுக்கீட்டை ஒருங்கிணைப்பாளர் ஒருவர் விடுவித்துள்ளார்."),
        ["A case manager escalated your assistance request for urgent attention."] =
            ("ඔබගේ සහාය ඉල්ලීම හදිසි අවධානය සඳහා සිද්ධි කළමනාකරුවෙකු උත්සන්න කළේය.",
             "உங்கள் உதவிக் கோரிக்கையை அவசர கவனத்துக்காக வழக்கு முகாமையாளர் ஒருவர் மேலதிகமாக்கியுள்ளார்."),
        ["Your assistance request was combined with a matching request. Updates continue on the combined request."] =
            ("ඔබගේ සහාය ඉල්ලීම ගැළපෙන ඉල්ලීමක් සමඟ ඒකාබද්ධ කරන ලදී. යාවත්කාලීන කිරීම් ඒකාබද්ධ ඉල්ලීමෙහි දිගටම සිදු වේ.",
             "உங்கள் உதவிக் கோரிக்கை பொருந்தும் கோரிக்கையுடன் இணைக்கப்பட்டது. புதுப்பிப்புகள் இணைக்கப்பட்ட கோரிக்கையில் தொடரும்."),
        ["You have a new volunteer assignment. Open Volunteers to accept or decline it."] =
            ("ඔබට නව ස්වේච්ඡා පැවරුමක් ඇත. එය පිළිගැනීමට හෝ ප්‍රතික්ෂේප කිරීමට ස්වේච්ඡා සේවකයින් විවෘත කරන්න.",
             "உங்களுக்குப் புதிய தன்னார்வப் பணி ஒதுக்கப்பட்டுள்ளது. ஏற்க அல்லது மறுக்க தன்னார்வலர்களைத் திறக்கவும்."),
        ["A case manager reopened your assistance request. You will receive further updates."] =
            ("ඔබගේ සහාය ඉල්ලීම සිද්ධි කළමනාකරුවෙකු නැවත විවෘත කළේය. ඔබට තවදුරටත් යාවත්කාලීන කිරීම් ලැබෙනු ඇත.",
             "உங்கள் உதவிக் கோரிக்கையை வழக்கு முகாமையாளர் ஒருவர் மீண்டும் திறந்துள்ளார். மேலும் புதுப்பிப்புகளைப் பெறுவீர்கள்."),
        ["A case manager closed your assistance request without further action. Submit a new request if you still need help."] =
            ("ඔබගේ සහාය ඉල්ලීම තවදුරටත් ක්‍රියාමාර්ගයකින් තොරව සිද්ධි කළමනාකරුවෙකු වසා දැමීය. ඔබට තවමත් උදව් අවශ්‍ය නම් නව ඉල්ලීමක් ඉදිරිපත් කරන්න.",
             "உங்கள் உதவிக் கோரிக்கையை வழக்கு முகாமையாளர் ஒருவர் மேலதிக நடவடிக்கையின்றி மூடியுள்ளார். இன்னும் உதவி தேவைப்பட்டால் புதிய கோரிக்கையைச் சமர்ப்பிக்கவும்."),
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
