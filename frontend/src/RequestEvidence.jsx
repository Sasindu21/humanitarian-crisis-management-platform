import { useEffect, useRef, useState } from 'react'
import { authenticatedFetch } from './authApi.js'
import { formatSqlDate } from './sqlDate.js'
import { t } from './i18n.js'
import './RequestEvidence.css'

async function errorMessage(response) {
  const data = await response.json().catch(() => null)
  return data?.message || data?.title || 'Could not complete the evidence request. Try again.'
}

function EvidencePanel({ requestId, closed }) {
  const [files, setFiles] = useState([])
  const [loading, setLoading] = useState(true)
  const [busy, setBusy] = useState(false)
  const [downloadId, setDownloadId] = useState(null)
  const [reload, setReload] = useState(0)
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')
  const [caption, setCaption] = useState('')
  const input = useRef(null)

  useEffect(() => {
    const controller = new AbortController()
    async function load() {
      try {
        const response = await authenticatedFetch(`/api/emergency-requests/${requestId}/evidence`, { signal: controller.signal })
        if (!response.ok) throw new Error(await errorMessage(response))
        const rows = await response.json()
        if (!Array.isArray(rows)) throw new Error('Unexpected evidence response.')
        if (!controller.signal.aborted) { setFiles(rows); setError('') }
      } catch (cause) {
        if (!controller.signal.aborted) setError(cause.message)
      } finally {
        if (!controller.signal.aborted) setLoading(false)
      }
    }
    void load()
    return () => controller.abort()
  }, [requestId, reload])

  async function upload(event) {
    event.preventDefault()
    if (busy) return
    const file = input.current?.files?.[0]
    setNotice('')
    if (!file || file.size === 0 || file.size > 5 * 1024 * 1024 || !/\.(jpe?g|png|pdf)$/i.test(file.name)) {
      setError('Choose a non-empty JPG, PNG or PDF file up to 5 MB.')
      return
    }
    setError('')
    setBusy(true)
    try {
      const body = new FormData()
      body.append('file', file)
      body.append('caption', caption.trim())
      const response = await authenticatedFetch(`/api/emergency-requests/${requestId}/evidence`, { method: 'POST', body })
      if (!response.ok) throw new Error(await errorMessage(response))
      const saved = await response.json()
      if (!Number.isInteger(saved.id)) throw new Error('The server did not confirm the upload. Refresh before retrying.')
      setFiles((current) => [...current, saved])
      setCaption('')
      input.current.value = ''
      setNotice('Evidence attached. Refresh progress to see the history entry.')
    } catch (cause) {
      setError(cause.message)
    } finally {
      setBusy(false)
    }
  }

  async function download(file) {
    if (downloadId !== null) return
    setDownloadId(file.id)
    setError('')
    let url
    try {
      const response = await authenticatedFetch(`/api/emergency-requests/${requestId}/evidence/${file.id}`)
      if (!response.ok) throw new Error(await errorMessage(response))
      url = URL.createObjectURL(await response.blob())
      const link = document.createElement('a')
      link.href = url
      link.download = file.fileName
      document.body.append(link)
      link.click()
      link.remove()
      // Allow the browser to begin the download before releasing the temporary URL.
      setTimeout(() => URL.revokeObjectURL(url), 1000)
    } catch (cause) {
      if (url) URL.revokeObjectURL(url)
      setError(cause.message)
    } finally {
      setDownloadId(null)
    }
  }

  return <section className="request-evidence" aria-label={t('Supporting evidence')}>
    <div className="evidence-heading"><strong>{t('Supporting evidence')}</strong>
      <button type="button" className="small-button" disabled={loading || busy} onClick={() => {
        setLoading(true); setReload((value) => value + 1)
      }}>{t('Refresh')}</button></div>
    <p>{t('JPG, PNG or PDF. Up to 5 MB per file and five files per request. Visible only to you and authorised case staff.')}</p>
    {loading && <p role="status">{t('Loading evidence…')}</p>}
    {error && <p role="alert">{t(error)}</p>}
    {notice && <p role="status">{t(notice)}</p>}
    {!loading && <>
      {files.length === 0 && <p>{t('No evidence attached yet.')}</p>}
      <ul>{files.map((file) => <li key={file.id}>
        <strong>{file.fileName}</strong>
        <small>{(file.size / 1024).toFixed(1)} KB · {formatSqlDate(file.uploadedAt)}</small>
        {file.caption && <p>{file.caption}</p>}
        <button type="button" className="small-button" disabled={downloadId !== null}
          onClick={() => download(file)}>{t(downloadId === file.id ? 'Downloading…' : 'Download file')}</button>
      </li>)}</ul>
      {!closed && files.length < 5 && <form onSubmit={upload}>
        <label>{t('Evidence file')}<input ref={input} type="file" required disabled={busy}
          accept=".jpg,.jpeg,.png,.pdf" /></label>
        <label>{t('Caption (optional)')}<textarea rows={2} maxLength={300} disabled={busy}
          value={caption} onChange={(event) => setCaption(event.target.value)} /></label>
        <button className="small-button" disabled={busy}>{t(busy ? 'Uploading…' : 'Attach evidence')}</button>
      </form>}
      {closed && <p>{t('Evidence uploads are closed for completed or cancelled requests.')}</p>}
    </>}
  </section>
}

export default function RequestEvidence({ requestId, closed }) {
  const [open, setOpen] = useState(false)
  return <div className="evidence-toggle">
    <button type="button" className="small-button" aria-expanded={open}
      onClick={() => setOpen((value) => !value)}>{t(open ? 'Hide evidence' : 'Photos and documents')}</button>
    {open && <EvidencePanel key={requestId} requestId={requestId} closed={closed} />}
  </div>
}
