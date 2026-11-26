namespace HumanitarianCrisis.Api.Operations;

public sealed record AssistantReply(string Intent, string Reply, string? Page, bool Emergency);

/// <summary>
/// Automated citizen support: a deterministic intent matcher over English, Sinhala and Tamil keywords
/// that answers with fixed, reviewed guidance and points to the right page. It never generates free
/// text, never gives medical or legal advice, and always shows Sri Lanka's emergency numbers first
/// when a message suggests danger to life. Messages are not stored.
/// </summary>
public static class SupportAssistant
{
    private const string EmergencyNumbers = "Police 119 · Suwa Seriya ambulance 1990 · Fire and rescue 110 · Disaster Management Centre 117";

    private sealed record Intent(string Name, string? Page, string[] Keywords, string En, string Si, string Ta);

    // Order matters: emergency is checked first so danger is never answered with routine guidance.
    private static readonly Intent[] Intents =
    [
        new("emergency", "requests",
            ["emergency", "danger", "trapped", "injured", "bleeding", "drowning", "fire", "collapsed", "unconscious", "urgent help",
             "හදිසි", "අනතුර", "තුවාල", "ගින්න", "ගිලෙ", "சிக்கி", "அவசர", "காயம்", "தீ", "மூழ்"],
            $"If anyone is in immediate danger, call now: {EmergencyNumbers}. Then submit a Rescue request so coordinators can follow up.",
            $"යමෙකු ක්ෂණික අනතුරක සිටී නම් දැන්ම අමතන්න: පොලිසිය 119 · සුව සැරිය ගිලන් රථ 1990 · ගිනි නිවීම 110 · ආපදා කළමනාකරණ මධ්‍යස්ථානය 117. ඉන්පසු සම්බන්ධීකාරකයින්ට පසු විපරම් කිරීමට බේරා ගැනීමේ ඉල්ලීමක් ඉදිරිපත් කරන්න.",
            $"யாராவது உடனடி ஆபத்தில் இருந்தால் இப்போதே அழைக்கவும்: பொலிஸ் 119 · சுவ செரிய அம்புலன்ஸ் 1990 · தீயணைப்பு 110 · அனர்த்த முகாமைத்துவ நிலையம் 117. பின்னர் ஒருங்கிணைப்பாளர்கள் பின்தொடர மீட்புக் கோரிக்கையைச் சமர்ப்பிக்கவும்."),
        new("status", "requests",
            ["status", "track", "update", "my request", "progress", "තත්ත්වය", "මගේ ඉල්ලීම", "நிலை", "என் கோரிக்கை"],
            "Open Assistance requests to see each request's status and history. You also get a notice in the app (and by email, SMS or push if you turned them on in My profile).",
            "එක් එක් ඉල්ලීමේ තත්ත්වය සහ ඉතිහාසය බැලීමට සහාය ඉල්ලීම් විවෘත කරන්න. ඔබට යෙදුම තුළ දැනුම්දීමක්ද ලැබේ (මගේ පැතිකඩෙහි සක්‍රිය කළේ නම් ඊමේල්, SMS හෝ තල්ලු දැනුම්දීම් මඟින්ද).",
            "ஒவ்வொரு கோரிக்கையின் நிலையையும் வரலாற்றையும் காண உதவிக் கோரிக்கைகளைத் திறக்கவும். செயலியில் அறிவிப்பும் கிடைக்கும் (என் சுயவிவரத்தில் இயக்கியிருந்தால் மின்னஞ்சல், SMS அல்லது புஷ் மூலமும்)."),
        new("shelter", "shelters",
            ["shelter", "stay", "sleep", "house flooded", "homeless", "camp", "නවාතැන්", "රැඳී", "தங்குமிட", "முகாம்"],
            "Submit an Assistance request with the type Shelter and the number of people. The Shelters page lists approved shelters with capacity and accessibility.",
            "නවාතැන් වර්ගය සහ පුද්ගලයින් ගණන සමඟ සහාය ඉල්ලීමක් ඉදිරිපත් කරන්න. අනුමත නවාතැන් ධාරිතාව සහ ප්‍රවේශ්‍යතාව සමඟ නවාතැන් පිටුවේ ඇත.",
            "தங்குமிடம் என்ற வகையுடனும் நபர்களின் எண்ணிக்கையுடனும் உதவிக் கோரிக்கையைச் சமர்ப்பிக்கவும். அங்கீகரிக்கப்பட்ட தங்குமிடங்கள் கொள்ளளவு, அணுகல் விவரங்களுடன் தங்குமிடங்கள் பக்கத்தில் உள்ளன."),
        new("supplies", "requests",
            ["food", "water", "medicine", "medication", "drink", "hungry", "ආහාර", "ජල", "ඖෂධ", "බෙහෙත්", "உணவு", "நீர்", "தண்ணீர்", "மருந்து"],
            "Submit an Assistance request, choose Food, Water or Medicine, and give the quantity and your location. You can attach a photo or document as evidence.",
            "සහාය ඉල්ලීමක් ඉදිරිපත් කර ආහාර, ජලය හෝ ඖෂධ තෝරා ප්‍රමාණය සහ ඔබගේ ස්ථානය ලබා දෙන්න. සාක්ෂි ලෙස ඡායාරූපයක් හෝ ලේඛනයක් අමුණා දිය හැක.",
            "உதவிக் கோரிக்கையைச் சமர்ப்பித்து உணவு, நீர் அல்லது மருந்தைத் தேர்ந்தெடுத்து அளவையும் உங்கள் இருப்பிடத்தையும் வழங்கவும். சான்றாகப் புகைப்படம் அல்லது ஆவணத்தை இணைக்கலாம்."),
        new("volunteer", "volunteers",
            ["volunteer", "help others", "ස්වේච්ඡා", "தன்னார்வ"],
            "Open Volunteers to register your skills, district and availability. A volunteer coordinator verifies you before assigning tasks.",
            "ඔබගේ කුසලතා, දිස්ත්‍රික්කය සහ ලබා ගත හැකි කාලය ලියාපදිංචි කිරීමට ස්වේච්ඡා සේවකයින් විවෘත කරන්න. කාර්යයන් පැවරීමට පෙර ස්වේච්ඡා සම්බන්ධීකාරකයෙකු ඔබව තහවුරු කරයි.",
            "உங்கள் திறன்கள், மாவட்டம், கிடைக்கும் நேரத்தைப் பதிவுசெய்ய தன்னார்வலர்களைத் திறக்கவும். பணிகளை ஒதுக்குவதற்கு முன் தன்னார்வ ஒருங்கிணைப்பாளர் உங்களைச் சரிபார்ப்பார்."),
        new("donate", "organizations",
            ["donate", "donation", "money", "contribute", "පරිත්‍යාග", "ආධාර", "நன்கொடை"],
            "Open Organizations & donations to see registered relief organisations and approved campaigns. This platform records donations; it does not take payments.",
            "ලියාපදිංචි සහන සංවිධාන සහ අනුමත ව්‍යාපාර බැලීමට සංවිධාන සහ පරිත්‍යාග විවෘත කරන්න. මෙම වේදිකාව පරිත්‍යාග සටහන් කරයි; ගෙවීම් භාර නොගනී.",
            "பதிவுசெய்யப்பட்ட நிவாரண அமைப்புகளையும் அங்கீகரிக்கப்பட்ட பிரச்சாரங்களையும் காண அமைப்புகளும் நன்கொடைகளும் பக்கத்தைத் திறக்கவும். இந்தத் தளம் நன்கொடைகளைப் பதிவுசெய்கிறது; பணம் பெறுவதில்லை."),
        new("alerts", "alerts",
            ["alert", "warning", "weather", "flood warning", "rain", "cyclone", "අනතුරු ඇඟවීම", "කාලගුණ", "எச்சரிக்கை", "வானிலை"],
            "Open Alerts for official Department of Meteorology advisories, and the dashboard for verified emergency announcements.",
            "නිල කාලගුණ විද්‍යා දෙපාර්තමේන්තු උපදෙස් සඳහා අනතුරු ඇඟවීම් ද, තහවුරු කළ හදිසි නිවේදන සඳහා උපකරණ පුවරුව ද විවෘත කරන්න.",
            "அதிகாரப்பூர்வ வளிமண்டலவியல் திணைக்கள அறிவுறுத்தல்களுக்கு எச்சரிக்கைகளையும், சரிபார்க்கப்பட்ட அவசர அறிவிப்புகளுக்குக் கட்டுப்பாட்டுப் பலகையையும் திறக்கவும்."),
        new("profile", "profile",
            ["language", "sms", "email", "push", "notification", "profile", "household", "භාෂාව", "පැතිකඩ", "மொழி", "சுயவிவர", "அறிவிப்பு"],
            "Open My profile to set your preferred language, household details and how you receive updates (email, SMS or browser push).",
            "ඔබ කැමති භාෂාව, නිවාස තොරතුරු සහ යාවත්කාලීන ලැබෙන ආකාරය (ඊමේල්, SMS හෝ බ්‍රව්සර් තල්ලු) සැකසීමට මගේ පැතිකඩ විවෘත කරන්න.",
            "விருப்ப மொழி, குடும்ப விவரங்கள், புதுப்பிப்புகளைப் பெறும் முறை (மின்னஞ்சல், SMS அல்லது உலாவி புஷ்) ஆகியவற்றை அமைக்க என் சுயவிவரத்தைத் திறக்கவும்."),
    ];

    private static readonly (string En, string Si, string Ta) Fallback = (
        "I can help with: emergencies, request status, shelter, food, water or medicine, volunteering, donations, alerts and your profile. For immediate danger call 119 or 1990.",
        "මට උදව් කළ හැක්කේ: හදිසි අවස්ථා, ඉල්ලීම් තත්ත්වය, නවාතැන්, ආහාර, ජලය හෝ ඖෂධ, ස්වේච්ඡා සේවය, පරිත්‍යාග, අනතුරු ඇඟවීම් සහ ඔබගේ පැතිකඩ. ක්ෂණික අනතුරකදී 119 හෝ 1990 අමතන්න.",
        "நான் உதவக்கூடியவை: அவசரநிலைகள், கோரிக்கை நிலை, தங்குமிடம், உணவு, நீர் அல்லது மருந்து, தன்னார்வம், நன்கொடைகள், எச்சரிக்கைகள், உங்கள் சுயவிவரம். உடனடி ஆபத்தில் 119 அல்லது 1990 ஐ அழைக்கவும்.");

    public static AssistantReply Answer(string message, string language)
    {
        var text = (message ?? "").ToLowerInvariant();
        var lang = language is "si" or "ta" ? language : "en";
        foreach (var intent in Intents)
        {
            if (!intent.Keywords.Any(keyword => text.Contains(keyword, StringComparison.Ordinal))) continue;
            var reply = lang == "si" ? intent.Si : lang == "ta" ? intent.Ta : intent.En;
            return new AssistantReply(intent.Name, reply, intent.Page, intent.Name == "emergency");
        }
        return new AssistantReply("unknown", lang == "si" ? Fallback.Si : lang == "ta" ? Fallback.Ta : Fallback.En, null, false);
    }
}
