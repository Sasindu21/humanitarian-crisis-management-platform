// Official Sinhala and Tamil names of Sri Lanka's 9 provinces and 25 districts, keyed by the English name the
// API stores. Source: Department of Census and Statistics, Statistical Abstract 2023, Table 1.2 (trilingual).
// Must match backend/Data/Reference/lka-province-district-names-dcs-2023.json (checked by test/locationNames.test.js).
export const OFFICIAL_PLACE_NAMES = {
  // provinces
  'Western': { code: 'LK-1', si: 'බස්නාහිර', ta: 'மேல்' },
  'Central': { code: 'LK-2', si: 'මධ්‍යම', ta: 'மத்திய' },
  'Southern': { code: 'LK-3', si: 'දකුණු', ta: 'தென்' },
  'Northern': { code: 'LK-4', si: 'උතුරු', ta: 'வட' },
  'Eastern': { code: 'LK-5', si: 'නැගෙනහිර', ta: 'கிழக்கு' },
  'North Western': { code: 'LK-6', si: 'වයඹ', ta: 'வடமேல்' },
  'North Central': { code: 'LK-7', si: 'උතුරු මැද', ta: 'வடமத்திய' },
  'Uva': { code: 'LK-8', si: 'ඌව', ta: 'ஊவா' },
  'Sabaragamuwa': { code: 'LK-9', si: 'සබරගමුව', ta: 'சப்ரகமுவ' },
  // districts
  'Colombo': { code: 'LK-11', si: 'කොළඹ', ta: 'கொழும்பு' },
  'Gampaha': { code: 'LK-12', si: 'ගම්පහ', ta: 'கம்பஹா' },
  'Kalutara': { code: 'LK-13', si: 'කළුතර', ta: 'களுத்துறை' },
  'Kandy': { code: 'LK-21', si: 'මහනුවර', ta: 'கண்டி' },
  'Matale': { code: 'LK-22', si: 'මාතලේ', ta: 'மாத்தளை' },
  'Nuwara Eliya': { code: 'LK-23', si: 'නුවරඑළිය', ta: 'நுவரேலியா' },
  'Galle': { code: 'LK-31', si: 'ගාල්ල', ta: 'காலி' },
  'Matara': { code: 'LK-32', si: 'මාතර', ta: 'மாத்தறை' },
  'Hambantota': { code: 'LK-33', si: 'හම්බන්තොට', ta: 'அம்பாந்தோட்டை' },
  'Jaffna': { code: 'LK-41', si: 'යාපනය', ta: 'யாழ்ப்பாணம்' },
  'Kilinochchi': { code: 'LK-42', si: 'කිලිනොච්චි', ta: 'கிளிநொச்சி' },
  'Mannar': { code: 'LK-43', si: 'මන්නාරම්', ta: 'மன்னார்' },
  'Vavuniya': { code: 'LK-44', si: 'වවුනියා', ta: 'வவுனியா' },
  'Mullaitivu': { code: 'LK-45', si: 'මුලතිව්', ta: 'முல்லைத்தீவு' },
  'Batticaloa': { code: 'LK-51', si: 'මඩකලපුව', ta: 'மட்டக்களப்பு' },
  'Ampara': { code: 'LK-52', si: 'අම්පාර', ta: 'அம்பாறை' },
  'Trincomalee': { code: 'LK-53', si: 'ත්‍රිකුණාමලය', ta: 'திருகோணமலை' },
  'Kurunegala': { code: 'LK-61', si: 'කුරුණෑගල', ta: 'குருனாகல்' },
  'Puttalam': { code: 'LK-62', si: 'පුත්තලම', ta: 'புத்தளம்' },
  'Anuradhapura': { code: 'LK-71', si: 'අනුරාධපුර', ta: 'அநுராதபுரம்' },
  'Polonnaruwa': { code: 'LK-72', si: 'පොළොන්නරුව', ta: 'பொலன்னறுவை' },
  'Badulla': { code: 'LK-81', si: 'බදුල්ල', ta: 'பதுளை' },
  'Monaragala': { code: 'LK-82', si: 'මොණරාගල', ta: 'மொனறாகலை' },
  'Ratnapura': { code: 'LK-91', si: 'රත්නපුර', ta: 'இரத்தினபுரி' },
  'Kegalle': { code: 'LK-92', si: 'කෑගල්ල', ta: 'கேகாலை' },
}

export const OFFICIAL_PLACE_NAMES_BY_CODE = Object.fromEntries(
  Object.entries(OFFICIAL_PLACE_NAMES).map(([english, names]) => [names.code, { english, ...names }]))
