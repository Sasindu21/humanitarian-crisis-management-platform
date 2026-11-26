export const MAX_EVIDENCE_BYTES = 5 * 1024 * 1024
export const EVIDENCE_TYPES = ['image/jpeg', 'image/png', 'image/webp', 'application/pdf']

/** Client-side checks mirror the server, which re-validates the actual file content. */
export function evidenceProblem(file) {
  if (!file) return 'Choose a file to upload.'
  if (!EVIDENCE_TYPES.includes(file.type)) return 'Only JPEG, PNG or WebP photos and PDF documents are accepted.'
  if (file.size > MAX_EVIDENCE_BYTES) return 'The file is larger than 5 MB.'
  return ''
}
