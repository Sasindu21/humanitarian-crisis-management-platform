// Sign-in screen text in English, Sinhala and Tamil.
// Server-provided messages (validation errors, recovery responses) are shown as returned.
// Sinhala and Tamil wording should be reviewed by a native speaker before production use.

export const AUTH_LANGUAGES = { en: 'English', si: 'සිංහල', ta: 'தமிழ்' }
export const LANGUAGE_STORAGE_KEY = 'humanaid.language'

const en = {
  language: 'Language',
  brandSubtitle: 'Humanitarian Crisis Management · Sri Lanka',
  eyebrow: 'SECURE OPERATIONS ACCESS',
  title: {
    login: 'Welcome back.', register: 'Create your account.',
    forgot: 'Forgot your password?', reset: 'Choose a new password.',
  },
  subtitle: {
    login: 'Sign in to access your humanitarian operations workspace.',
    register: 'Public registrations receive Viewer access. Additional roles are assigned by administrators.',
    forgot: 'Enter your account email. If it matches an account, we will send a reset link. Check your inbox and spam folder.',
    reset: 'Use your reset link to choose a new password, then sign in again.',
  },
  button: {
    login: 'Sign in securely', register: 'Create Viewer account',
    forgot: 'Send reset link', reset: 'Reset password',
  },
  fullName: 'Full name',
  fullNamePlaceholder: 'Your full name',
  email: 'Email address',
  password: 'Password',
  newPassword: 'New password',
  passwordPlaceholder: 'Enter your password',
  newPasswordPlaceholder: 'Choose a new password',
  confirmPassword: 'Confirm new password',
  confirmPlaceholder: 'Repeat your new password',
  passwordPolicy: 'Use 8–128 characters with uppercase and lowercase letters, a number and a symbol.',
  showPassword: 'Show password',
  hidePassword: 'Hide password',
  show: 'Show',
  hide: 'Hide',
  wait: 'Please wait…',
  sessionExpired: 'Your session has expired. Please sign in again.',
  registered: 'Registration successful. Please sign in.',
  invalidLink: 'This reset link is missing or invalid. Request a new link to continue.',
  requestNewLink: 'Request a new reset link',
  forgotLink: 'Forgot your password?',
  newHere: 'New to Rakawarana?',
  createAccount: 'Create an account',
  backToSignIn: 'Back to sign in',
  footer: 'Protected access · Rakawarana crisis coordination platform',
}

const si = {
  language: 'භාෂාව',
  brandSubtitle: 'මානුෂීය අර්බුද කළමනාකරණය · ශ්‍රී ලංකාව',
  eyebrow: 'ආරක්ෂිත මෙහෙයුම් ප්‍රවේශය',
  title: {
    login: 'නැවත සාදරයෙන් පිළිගනිමු.', register: 'ඔබගේ ගිණුම සාදන්න.',
    forgot: 'මුරපදය අමතකද?', reset: 'නව මුරපදයක් තෝරන්න.',
  },
  subtitle: {
    login: 'මානුෂීය මෙහෙයුම් වැඩබිමට ප්‍රවේශ වීමට පුරනය වන්න.',
    register: 'පොදු ලියාපදිංචි කිරීම් සඳහා නරඹන්නා (Viewer) ප්‍රවේශය ලැබේ. අමතර භූමිකා පරිපාලකයින් විසින් පවරනු ලැබේ.',
    forgot: 'ඔබගේ ගිණුමේ විද්‍යුත් තැපැල් ලිපිනය ඇතුළත් කරන්න. එය ගිණුමකට ගැළපේ නම්, අපි යළි පිහිටුවීමේ සබැඳියක් එවන්නෙමු. ඔබගේ එන ලිපි සහ ස්පෑම් ෆෝල්ඩරය පරීක්ෂා කරන්න.',
    reset: 'නව මුරපදයක් තෝරා ගැනීමට ඔබගේ යළි පිහිටුවීමේ සබැඳිය භාවිත කර, පසුව නැවත පුරනය වන්න.',
  },
  button: {
    login: 'ආරක්ෂිතව පුරනය වන්න', register: 'නරඹන්නා ගිණුමක් සාදන්න',
    forgot: 'යළි පිහිටුවීමේ සබැඳිය යවන්න', reset: 'මුරපදය යළි පිහිටුවන්න',
  },
  fullName: 'සම්පූර්ණ නම',
  fullNamePlaceholder: 'ඔබගේ සම්පූර්ණ නම',
  email: 'විද්‍යුත් තැපැල් ලිපිනය',
  password: 'මුරපදය',
  newPassword: 'නව මුරපදය',
  passwordPlaceholder: 'ඔබගේ මුරපදය ඇතුළත් කරන්න',
  newPasswordPlaceholder: 'නව මුරපදයක් තෝරන්න',
  confirmPassword: 'නව මුරපදය තහවුරු කරන්න',
  confirmPlaceholder: 'නව මුරපදය නැවත ඇතුළත් කරන්න',
  passwordPolicy: 'අක්ෂර 8–128ක් භාවිත කරන්න; විශාල සහ කුඩා අකුරු, අංකයක් සහ සංකේතයක් ඇතුළත් කරන්න.',
  showPassword: 'මුරපදය පෙන්වන්න',
  hidePassword: 'මුරපදය සඟවන්න',
  show: 'පෙන්වන්න',
  hide: 'සඟවන්න',
  wait: 'කරුණාකර රැඳී සිටින්න…',
  sessionExpired: 'ඔබගේ සැසිය කල් ඉකුත් වී ඇත. කරුණාකර නැවත පුරනය වන්න.',
  registered: 'ලියාපදිංචිය සාර්ථකයි. කරුණාකර පුරනය වන්න.',
  invalidLink: 'මෙම යළි පිහිටුවීමේ සබැඳිය නොමැත හෝ වලංගු නොවේ. ඉදිරියට යාමට නව සබැඳියක් ඉල්ලන්න.',
  requestNewLink: 'නව යළි පිහිටුවීමේ සබැඳියක් ඉල්ලන්න',
  forgotLink: 'මුරපදය අමතකද?',
  newHere: 'රැකවරණ වෙත අලුත්ද?',
  createAccount: 'ගිණුමක් සාදන්න',
  backToSignIn: 'පුරනය වීමට ආපසු',
  footer: 'ආරක්ෂිත ප්‍රවේශය · රැකවරණ අර්බුද සම්බන්ධීකරණ වේදිකාව',
}

const ta = {
  language: 'மொழி',
  brandSubtitle: 'மனிதாபிமான நெருக்கடி மேலாண்மை · இலங்கை',
  eyebrow: 'பாதுகாப்பான செயல்பாட்டு அணுகல்',
  title: {
    login: 'மீண்டும் வருக.', register: 'உங்கள் கணக்கை உருவாக்குங்கள்.',
    forgot: 'கடவுச்சொல்லை மறந்துவிட்டீர்களா?', reset: 'புதிய கடவுச்சொல்லைத் தேர்ந்தெடுங்கள்.',
  },
  subtitle: {
    login: 'உங்கள் மனிதாபிமான செயல்பாட்டுப் பணியிடத்தை அணுக உள்நுழையுங்கள்.',
    register: 'பொதுப் பதிவுகளுக்கு பார்வையாளர் (Viewer) அணுகல் வழங்கப்படும். கூடுதல் பாத்திரங்களை நிர்வாகிகள் ஒதுக்குவார்கள்.',
    forgot: 'உங்கள் கணக்கின் மின்னஞ்சல் முகவரியை உள்ளிடுங்கள். அது ஒரு கணக்குடன் பொருந்தினால், மீட்டமைப்பு இணைப்பை அனுப்புவோம். உங்கள் உள்பெட்டி மற்றும் ஸ்பேம் கோப்புறையைச் சரிபாருங்கள்.',
    reset: 'உங்கள் மீட்டமைப்பு இணைப்பைப் பயன்படுத்தி புதிய கடவுச்சொல்லைத் தேர்ந்தெடுத்து, மீண்டும் உள்நுழையுங்கள்.',
  },
  button: {
    login: 'பாதுகாப்பாக உள்நுழையுங்கள்', register: 'பார்வையாளர் கணக்கை உருவாக்குங்கள்',
    forgot: 'மீட்டமைப்பு இணைப்பை அனுப்புங்கள்', reset: 'கடவுச்சொல்லை மீட்டமையுங்கள்',
  },
  fullName: 'முழுப் பெயர்',
  fullNamePlaceholder: 'உங்கள் முழுப் பெயர்',
  email: 'மின்னஞ்சல் முகவரி',
  password: 'கடவுச்சொல்',
  newPassword: 'புதிய கடவுச்சொல்',
  passwordPlaceholder: 'உங்கள் கடவுச்சொல்லை உள்ளிடுங்கள்',
  newPasswordPlaceholder: 'புதிய கடவுச்சொல்லைத் தேர்ந்தெடுங்கள்',
  confirmPassword: 'புதிய கடவுச்சொல்லை உறுதிப்படுத்துங்கள்',
  confirmPlaceholder: 'புதிய கடவுச்சொல்லை மீண்டும் உள்ளிடுங்கள்',
  passwordPolicy: '8–128 எழுத்துகளைப் பயன்படுத்துங்கள்; பெரிய மற்றும் சிறிய எழுத்துகள், ஓர் எண் மற்றும் ஒரு குறியீடு இருக்க வேண்டும்.',
  showPassword: 'கடவுச்சொல்லைக் காட்டு',
  hidePassword: 'கடவுச்சொல்லை மறை',
  show: 'காட்டு',
  hide: 'மறை',
  wait: 'தயவுசெய்து காத்திருங்கள்…',
  sessionExpired: 'உங்கள் அமர்வு காலாவதியாகிவிட்டது. தயவுசெய்து மீண்டும் உள்நுழையுங்கள்.',
  registered: 'பதிவு வெற்றிகரமாக முடிந்தது. தயவுசெய்து உள்நுழையுங்கள்.',
  invalidLink: 'இந்த மீட்டமைப்பு இணைப்பு இல்லை அல்லது செல்லுபடியற்றது. தொடர புதிய இணைப்பைக் கோருங்கள்.',
  requestNewLink: 'புதிய மீட்டமைப்பு இணைப்பைக் கோருங்கள்',
  forgotLink: 'கடவுச்சொல்லை மறந்துவிட்டீர்களா?',
  newHere: 'Rakawarana-க்கு புதியவரா?',
  createAccount: 'கணக்கை உருவாக்குங்கள்',
  backToSignIn: 'உள்நுழைவுக்குத் திரும்பு',
  footer: 'பாதுகாக்கப்பட்ட அணுகல் · Rakawarana நெருக்கடி ஒருங்கிணைப்புத் தளம்',
}

const TEXT = { en, si, ta }

export function normalizeLanguage(value) {
  return Object.hasOwn(TEXT, value) ? value : 'en'
}

export function getAuthText(language) {
  return TEXT[normalizeLanguage(language)]
}

// Storage may be missing or throw (private windows, blocked site data); fall back to English.
export function readStoredLanguage(storage) {
  try {
    return normalizeLanguage(storage?.getItem(LANGUAGE_STORAGE_KEY))
  } catch {
    return 'en'
  }
}

export function storeLanguage(storage, language) {
  try {
    storage?.setItem(LANGUAGE_STORAGE_KEY, normalizeLanguage(language))
  } catch {
    // The preference is a convenience only.
  }
}
