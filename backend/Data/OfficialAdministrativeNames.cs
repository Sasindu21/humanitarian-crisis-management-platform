namespace HumanitarianCrisis.Api.Data;

/// <summary>
/// Official Sinhala and Tamil names of Sri Lanka's 9 provinces and 25 districts, keyed by the application's
/// location codes. Source: Department of Census and Statistics, Statistical Abstract 2023, Table 1.2
/// (trilingual; data from the Survey Department). See Data/Reference/lka-province-district-names-dcs-2023.json
/// for the citation and transcription notes. English names and codes are unchanged.
/// </summary>
public static class OfficialAdministrativeNames
{
    public const string SourceUrl = "https://www.statistics.gov.lk/abstract2023/CHAP1/1.2.pdf";

    public static readonly IReadOnlyDictionary<string, (string Sinhala, string Tamil)> ByCode =
        new (string Code, string Sinhala, string Tamil)[]
    {
        ("LK-1", "බස්නාහිර", "மேல்"),
        ("LK-2", "මධ්‍යම", "மத்திய"),
        ("LK-3", "දකුණු", "தென்"),
        ("LK-4", "උතුරු", "வட"),
        ("LK-5", "නැගෙනහිර", "கிழக்கு"),
        ("LK-6", "වයඹ", "வடமேல்"),
        ("LK-7", "උතුරු මැද", "வடமத்திய"),
        ("LK-8", "ඌව", "ஊவா"),
        ("LK-9", "සබරගමුව", "சப்ரகமுவ"),
        ("LK-11", "කොළඹ", "கொழும்பு"),
        ("LK-12", "ගම්පහ", "கம்பஹா"),
        ("LK-13", "කළුතර", "களுத்துறை"),
        ("LK-21", "මහනුවර", "கண்டி"),
        ("LK-22", "මාතලේ", "மாத்தளை"),
        ("LK-23", "නුවරඑළිය", "நுவரேலியா"),
        ("LK-31", "ගාල්ල", "காலி"),
        ("LK-32", "මාතර", "மாத்தறை"),
        ("LK-33", "හම්බන්තොට", "அம்பாந்தோட்டை"),
        ("LK-41", "යාපනය", "யாழ்ப்பாணம்"),
        ("LK-42", "කිලිනොච්චි", "கிளிநொச்சி"),
        ("LK-43", "මන්නාරම්", "மன்னார்"),
        ("LK-44", "වවුනියා", "வவுனியா"),
        ("LK-45", "මුලතිව්", "முல்லைத்தீவு"),
        ("LK-51", "මඩකලපුව", "மட்டக்களப்பு"),
        ("LK-52", "අම්පාර", "அம்பாறை"),
        ("LK-53", "ත්‍රිකුණාමලය", "திருகோணமலை"),
        ("LK-61", "කුරුණෑගල", "குருனாகல்"),
        ("LK-62", "පුත්තලම", "புத்தளம்"),
        ("LK-71", "අනුරාධපුර", "அநுராதபுரம்"),
        ("LK-72", "පොළොන්නරුව", "பொலன்னறுவை"),
        ("LK-81", "බදුල්ල", "பதுளை"),
        ("LK-82", "මොණරාගල", "மொனறாகலை"),
        ("LK-91", "රත්නපුර", "இரத்தினபுரி"),
        ("LK-92", "කෑගල්ල", "கேகாலை"),
    }.ToDictionary(row => row.Code, row => (row.Sinhala, row.Tamil), StringComparer.OrdinalIgnoreCase);
}
