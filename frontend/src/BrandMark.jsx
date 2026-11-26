import { BRAND } from './brand.js'

/** Shield, roof and heart: protection, shelter and care. */
export default function BrandMark({ size = 36, className = '' }) {
  return (
    <span className={`brand-logo ${className}`.trim()} style={{ width: size, height: size }} aria-hidden="true" title={BRAND.name}>
      <svg viewBox="0 0 24 24" width={Math.round(size * 0.62)} height={Math.round(size * 0.62)}>
        <path d="M12 2.4 4.4 5.4v6.2c0 4.6 3.1 8.5 7.6 10 4.5-1.5 7.6-5.4 7.6-10V5.4L12 2.4Z" fill="#0f2f3d" />
        <path d="M8.1 11.2 12 8.1l3.9 3.1" fill="none" stroke="#a9f3db" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round" />
        <path d="M12 17.4s-2.7-1.7-2.7-3.6a1.45 1.45 0 0 1 2.7-.75 1.45 1.45 0 0 1 2.7.75c0 1.9-2.7 3.6-2.7 3.6Z" fill="#4be3b7" />
      </svg>
    </span>
  )
}
