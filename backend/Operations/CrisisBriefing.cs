using System.Globalization;

namespace HumanitarianCrisis.Api.Operations;

/// <summary>Figures a briefing is generated from. Every sentence is derived from these values only.</summary>
public sealed record CrisisBriefingFacts(
    string Title, string CrisisType, string Severity, int AffectedPeople,
    int OpenRequests, int CriticalOpen, int Escalated, int Overdue, int Fulfilled,
    IReadOnlyList<(string Type, int Count)> OpenByType,
    int ShelterCapacity, int ShelterOccupied, int OpenSupplyRequests,
    int AiDecisions, int AiOverrides, IReadOnlyList<string> ShortItems);

/// <summary>
/// Automatic, template-based crisis briefing for authorised coordinators in English, Sinhala or Tamil.
/// It summarises platform data with fixed sentences (no free-text generation, so nothing is invented)
/// and is advisory: coordinators verify it before sharing. Sinhala and Tamil wording should be
/// reviewed by native speakers.
/// </summary>
public static class CrisisBriefing
{
    private static readonly Dictionary<string, (string Si, string Ta)> Types = new()
    {
        ["Food"] = ("ආහාර", "உணவு"), ["Water"] = ("ජලය", "நீர்"), ["Medicine"] = ("ඖෂධ", "மருந்து"),
        ["Shelter"] = ("නවාතැන්", "தங்குமிடம்"), ["Rescue"] = ("බේරා ගැනීම", "மீட்பு"),
        ["Transport"] = ("ප්‍රවාහන", "போக்குவரத்து"), ["Accessibility"] = ("ප්‍රවේශ්‍යතා සහාය", "அணுகல் உதவி"),
    };

    private static readonly Dictionary<string, (string Si, string Ta)> Severities = new()
    {
        ["Low"] = ("අඩු", "குறைவு"), ["Medium"] = ("මධ්‍යම", "நடுத்தரம்"), ["High"] = ("ඉහළ", "உயர்"), ["Critical"] = ("අතිශය බරපතළ", "மிக அவசரம்"),
    };

    public static IReadOnlyList<string> Generate(CrisisBriefingFacts f, string language)
    {
        var lang = language is "si" or "ta" ? language : "en";
        string T(string value, Dictionary<string, (string Si, string Ta)> map) =>
            lang == "en" || !map.TryGetValue(value, out var tr) ? value : lang == "si" ? tr.Si : tr.Ta;
        string N(int value) => value.ToString("N0", CultureInfo.InvariantCulture);
        var occupancy = f.ShelterCapacity == 0 ? 0 : (int)Math.Round(f.ShelterOccupied * 100.0 / f.ShelterCapacity);
        var types = string.Join(", ", f.OpenByType.Select(row => $"{T(row.Type, Types)} {N(row.Count)}"));
        var overrideRate = f.AiDecisions == 0 ? 0 : (int)Math.Round(f.AiOverrides * 100.0 / f.AiDecisions);
        var lines = new List<string>();

        switch (lang)
        {
            case "si":
                lines.Add($"{f.Title}: {T(f.Severity, Severities)} බරපතළකමේ {f.CrisisType} තත්ත්වයක්; බලපෑමට ලක් වූ පුද්ගලයින් {N(f.AffectedPeople)}ක් වාර්තා වී ඇත.");
                lines.Add($"විවෘත ඉල්ලීම් {N(f.OpenRequests)}ක් ඇත (අතිශය බරපතළ {N(f.CriticalOpen)}, උත්සන්න කළ {N(f.Escalated)}, කල් ඉකුත් {N(f.Overdue)}); ඉටු කළ ඉල්ලීම් {N(f.Fulfilled)}.");
                if (types.Length > 0) lines.Add($"විවෘත අවශ්‍යතා: {types}.");
                lines.Add($"නවාතැන් ධාරිතාව {N(f.ShelterCapacity)} න් {N(f.ShelterOccupied)}ක් භාවිතයේ ඇත ({occupancy}%); විවෘත සැපයුම් ඉල්ලීම් {N(f.OpenSupplyRequests)}.");
                if (f.ShortItems.Count > 0) lines.Add($"හිඟ සම්පත්: {string.Join(", ", f.ShortItems)}.");
                lines.Add($"AI නිර්දේශ තීරණ {N(f.AiDecisions)}කින් {N(f.AiOverrides)}ක් ({overrideRate}%) මානව සමාලෝචකයින් විසින් වෙනස් කරන ලදී.");
                lines.Add("මෙය වේදිකා දත්ත වලින් ස්වයංක්‍රීයව සකස් කළ සාරාංශයකි; බෙදා හැරීමට පෙර තහවුරු කරන්න.");
                break;
            case "ta":
                lines.Add($"{f.Title}: {T(f.Severity, Severities)} தீவிரத்துடனான {f.CrisisType} நிலைமை; பாதிக்கப்பட்டவர்கள் {N(f.AffectedPeople)} பேர் என அறிவிக்கப்பட்டுள்ளது.");
                lines.Add($"திறந்த கோரிக்கைகள் {N(f.OpenRequests)} (மிக அவசரம் {N(f.CriticalOpen)}, மேலதிகமாக்கப்பட்டவை {N(f.Escalated)}, காலம் கடந்தவை {N(f.Overdue)}); நிறைவேற்றப்பட்டவை {N(f.Fulfilled)}.");
                if (types.Length > 0) lines.Add($"திறந்த தேவைகள்: {types}.");
                lines.Add($"தங்குமிடக் கொள்ளளவு {N(f.ShelterCapacity)} இல் {N(f.ShelterOccupied)} பயன்பாட்டில் உள்ளது ({occupancy}%); திறந்த விநியோகக் கோரிக்கைகள் {N(f.OpenSupplyRequests)}.");
                if (f.ShortItems.Count > 0) lines.Add($"பற்றாக்குறையான வளங்கள்: {string.Join(", ", f.ShortItems)}.");
                lines.Add($"AI பரிந்துரை முடிவுகள் {N(f.AiDecisions)} இல் {N(f.AiOverrides)} ({overrideRate}%) மனித மீளாய்வாளர்களால் மாற்றப்பட்டன.");
                lines.Add("இது தள தரவிலிருந்து தானாகத் தயாரிக்கப்பட்ட சுருக்கம்; பகிர்வதற்கு முன் உறுதிப்படுத்தவும்.");
                break;
            default:
                lines.Add($"{f.Title}: {f.Severity.ToLowerInvariant()}-severity {f.CrisisType.ToLowerInvariant()} with {N(f.AffectedPeople)} people reported affected.");
                lines.Add($"{N(f.OpenRequests)} open requests ({N(f.CriticalOpen)} critical, {N(f.Escalated)} escalated, {N(f.Overdue)} overdue); {N(f.Fulfilled)} fulfilled.");
                if (types.Length > 0) lines.Add($"Open needs: {types}.");
                lines.Add($"Shelters: {N(f.ShelterOccupied)} of {N(f.ShelterCapacity)} places occupied ({occupancy}%); {N(f.OpenSupplyRequests)} open supply requests.");
                if (f.ShortItems.Count > 0) lines.Add($"Resources in shortage: {string.Join(", ", f.ShortItems)}.");
                lines.Add($"Human reviewers changed {N(f.AiOverrides)} of {N(f.AiDecisions)} AI recommendation decisions ({overrideRate}%).");
                lines.Add("Generated automatically from platform data; verify before sharing.");
                break;
        }
        return lines;
    }
}
