import { useEffect, useState } from 'react'
import { authenticatedFetch } from './authApi.js'
import { t, useI18n } from './i18n.js'
import './RequestTimeline.css'

const messages = {
  en: {
    open: 'View progress', close: 'Hide progress', refresh: 'Refresh progress',
    heading: 'Request history', loading: 'Loading request history…', error: 'Could not load request history. Try again.',
    incomplete: 'Some history records are unavailable.', current: 'Current status',
    Submitted: 'Request submitted', Assessed: 'AI assessment completed',
    ReviewApprove: 'Coordinator approved the recommendation', ReviewOverride: 'Coordinator recorded a different priority',
    ReviewReject: 'Coordinator declined the recommendation', ReviewDefer: 'Coordinator deferred the review',
    CaseUpdate: 'Case update', actor: 'Recorded by',
    Assign: 'Assigned to a case staff member', Escalate: 'Escalated for coordinator attention',
    ResolveEscalation: 'Escalation review completed',
    EvidenceUploaded: 'Supporting evidence attached',
    StartWork: 'Case work started', Complete: 'Assistance completed', Cancel: 'Case cancelled after staff review',
    MergeDuplicate: 'Duplicate merged into the main request', DuplicateLinked: 'Duplicate request linked to this case',
    related: 'Related request', merged: 'Merged into request',
  },
  si: {
    open: 'ප්‍රගතිය බලන්න', close: 'ප්‍රගතිය සඟවන්න', refresh: 'ප්‍රගතිය යාවත්කාලීන කරන්න',
    heading: 'ඉල්ලීමේ ඉතිහාසය', loading: 'ඉල්ලීමේ ඉතිහාසය ලබාගනිමින්…', error: 'ඉතිහාසය ලබාගත නොහැක. නැවත උත්සාහ කරන්න.',
    incomplete: 'සමහර ඉතිහාස වාර්තා ලබාගත නොහැක.', current: 'වත්මන් තත්ත්වය',
    Submitted: 'ඉල්ලීම ඉදිරිපත් කර ඇත', Assessed: 'AI ඇගයීම අවසන්',
    ReviewApprove: 'නිලධාරියා නිර්දේශය අනුමත කර ඇත', ReviewOverride: 'නිලධාරියා වෙනත් ප්‍රමුඛතාවක් සටහන් කර ඇත',
    ReviewReject: 'නිලධාරියා නිර්දේශය ප්‍රතික්ෂේප කර ඇත', ReviewDefer: 'නිලධාරියා සමාලෝචනය කල් දමා ඇත',
    CaseUpdate: 'ඉල්ලීමේ යාවත්කාලීනය', actor: 'සටහන් කළේ',
    Assign: 'ඉල්ලීම නිලධාරියෙකුට පවරා ඇත', Escalate: 'සම්බන්ධීකරණ නිලධාරියා වෙත යොමු කර ඇත',
    ResolveEscalation: 'ඉහළ මට්ටමේ සමාලෝචනය අවසන්',
    EvidenceUploaded: 'තහවුරු කිරීමේ ගොනුවක් එක් කර ඇත',
    StartWork: 'ඉල්ලීමේ වැඩ ආරම්භ කළා', Complete: 'සහාය ලබාදීම අවසන්', Cancel: 'නිලධාරී සමාලෝචනයෙන් පසු අවලංගු කළා',
    MergeDuplicate: 'අනුපිටපත ප්‍රධාන ඉල්ලීමට සම්බන්ධ කළා', DuplicateLinked: 'මෙම ඉල්ලීමට අනුපිටපතක් සම්බන්ධ කළා',
    related: 'සම්බන්ධිත ඉල්ලීම', merged: 'සම්බන්ධ කළ ප්‍රධාන ඉල්ලීම',
  },
  ta: {
    open: 'முன்னேற்றத்தைப் பார்க்கவும்', close: 'முன்னேற்றத்தை மறைக்கவும்', refresh: 'முன்னேற்றத்தைப் புதுப்பிக்கவும்',
    heading: 'கோரிக்கை வரலாறு', loading: 'கோரிக்கை வரலாறு ஏற்றப்படுகிறது…', error: 'வரலாற்றை ஏற்ற முடியவில்லை. மீண்டும் முயற்சிக்கவும்.',
    incomplete: 'சில வரலாற்றுப் பதிவுகள் கிடைக்கவில்லை.', current: 'தற்போதைய நிலை',
    Submitted: 'கோரிக்கை சமர்ப்பிக்கப்பட்டது', Assessed: 'AI மதிப்பீடு முடிந்தது',
    ReviewApprove: 'ஒருங்கிணைப்பாளர் பரிந்துரையை அங்கீகரித்தார்', ReviewOverride: 'ஒருங்கிணைப்பாளர் வேறு முன்னுரிமையைப் பதிவு செய்தார்',
    ReviewReject: 'ஒருங்கிணைப்பாளர் பரிந்துரையை நிராகரித்தார்', ReviewDefer: 'ஒருங்கிணைப்பாளர் மதிப்பாய்வை ஒத்திவைத்தார்',
    CaseUpdate: 'கோரிக்கை புதுப்பிப்பு', actor: 'பதிவு செய்தவர்',
    Assign: 'வழக்கு அலுவலரிடம் ஒப்படைக்கப்பட்டது', Escalate: 'ஒருங்கிணைப்பாளரின் கவனத்திற்கு அனுப்பப்பட்டது',
    ResolveEscalation: 'மேல்நிலை மதிப்பாய்வு முடிந்தது',
    EvidenceUploaded: 'ஆதாரக் கோப்பு இணைக்கப்பட்டது',
    StartWork: 'வழக்குப் பணி தொடங்கியது', Complete: 'உதவி வழங்கல் முடிந்தது', Cancel: 'அலுவலர் மதிப்பாய்வின் பின் ரத்து செய்யப்பட்டது',
    MergeDuplicate: 'நகல் முதன்மைக் கோரிக்கையுடன் இணைக்கப்பட்டது', DuplicateLinked: 'நகல் கோரிக்கை இந்த வழக்குடன் இணைக்கப்பட்டது',
    related: 'தொடர்புடைய கோரிக்கை', merged: 'இணைக்கப்பட்ட முதன்மைக் கோரிக்கை',
  },
}
const dates = new Intl.DateTimeFormat('en-LK', {
  dateStyle: 'medium', timeStyle: 'short', timeZone: 'Asia/Colombo',
})

function TimelineContent({ requestId, text }) {
  const [reload, setReload] = useState(0)
  const [result, setResult] = useState(null)
  const [busy, setBusy] = useState(true)
  const [failed, setFailed] = useState(false)

  useEffect(() => {
    const controller = new AbortController()
    async function load() {
      setBusy(true)
      setFailed(false)
      try {
        const response = await authenticatedFetch(
          `/api/emergency-requests/${requestId}/timeline`, { signal: controller.signal })
        if (!response.ok) throw new Error('Timeline unavailable')
        const data = await response.json()
        if (!Array.isArray(data.events)) throw new Error('Unexpected timeline')
        if (!controller.signal.aborted) setResult(data)
      } catch {
        if (!controller.signal.aborted) setFailed(true)
      } finally {
        if (!controller.signal.aborted) setBusy(false)
      }
    }
    void load()
    return () => controller.abort()
  }, [requestId, reload])

  return (
    <section className="request-timeline" aria-label={text.heading}>
      <div className="timeline-heading"><strong>{text.heading}</strong>
        <button type="button" className="small-button" disabled={busy}
          onClick={() => setReload((value) => value + 1)}>{text.refresh}</button>
      </div>
      {busy && <p role="status">{text.loading}</p>}
      {failed && <p role="alert">{text.error}</p>}
      {!busy && !failed && result && <>
        <p>{text.current}: {t(result.currentStatus)}</p>
        {result.mergedIntoRequestId && <p>{text.merged}: #{result.mergedIntoRequestId}</p>}
        {result.incomplete && <p role="status">{text.incomplete}</p>}
        <ol>{result.events.map((event) => (
          <li key={event.id}>
            <strong>{text[event.kind] || text.CaseUpdate}</strong>
            <time dateTime={event.occurredAt}>{dates.format(new Date(event.occurredAt))}</time>
            {event.detail && <p>{t(event.detail)}</p>}
            {event.relatedRequestId && <p>{text.related}: #{event.relatedRequestId}</p>}
            {event.actorId && <small>{text.actor}: {event.actorId}</small>}
          </li>
        ))}</ol>
      </>}
    </section>
  )
}

export default function RequestTimeline({ requestId }) {
  const [open, setOpen] = useState(false)
  const { language } = useI18n()
  const text = messages[language] || messages.en
  return (
    <div className="request-progress">
      <button type="button" className="small-button" aria-expanded={open}
        onClick={() => setOpen((value) => !value)}>{open ? text.close : text.open}</button>
      {open && <TimelineContent key={requestId} requestId={requestId} text={text} />}
    </div>
  )
}
