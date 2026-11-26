import { useEffect, useRef } from 'react'

// Decorative "coordination network": drifting points joined by fading lines that lean toward the
// pointer. Purely visual (aria-hidden, no pointer capture). It draws one still frame for
// reduced-motion users and pauses while the tab is hidden or the canvas is off-screen.
const PALETTES = {
  dark: { node: '169, 243, 219', link: '120, 220, 200', glow: '75, 227, 183' },
  light: { node: '8, 120, 108', link: '8, 120, 108', glow: '8, 120, 108' },
}

export default function LiveNetworkBackground({ tone = 'dark', density = 1, className = '' }) {
  const canvasRef = useRef(null)

  useEffect(() => {
    const canvas = canvasRef.current
    const host = canvas?.parentElement
    const context = canvas?.getContext('2d')
    if (!canvas || !host || !context) return undefined

    const colours = PALETTES[tone] ?? PALETTES.dark
    const reduceMotion = window.matchMedia?.('(prefers-reduced-motion: reduce)').matches ?? false
    const pointer = { x: -9999, y: -9999, active: false }
    let width = 0
    let height = 0
    let nodes = []
    let frame = 0
    let visible = true

    function seed() {
      const ratio = Math.min(window.devicePixelRatio || 1, 2)
      const rect = host.getBoundingClientRect()
      width = Math.max(1, rect.width)
      height = Math.max(1, rect.height)
      canvas.width = Math.round(width * ratio)
      canvas.height = Math.round(height * ratio)
      canvas.style.width = `${width}px`
      canvas.style.height = `${height}px`
      context.setTransform(ratio, 0, 0, ratio, 0, 0)
      const count = Math.round(Math.min(110, Math.max(24, (width * height) / 16000)) * density)
      nodes = Array.from({ length: count }, () => ({
        x: Math.random() * width,
        y: Math.random() * height,
        vx: (Math.random() - 0.5) * 0.35,
        vy: (Math.random() - 0.5) * 0.35,
        r: 1.4 + Math.random() * 2,
        pulse: Math.random() * Math.PI * 2,
      }))
    }

    function draw(time = 0) {
      context.clearRect(0, 0, width, height)
      const linkDistance = Math.min(170, Math.max(110, width / 9))
      for (const node of nodes) {
        if (!reduceMotion) {
          if (pointer.active) {
            const dx = pointer.x - node.x
            const dy = pointer.y - node.y
            const distance = Math.hypot(dx, dy)
            if (distance < 220 && distance > 1) {
              node.vx += (dx / distance) * 0.012
              node.vy += (dy / distance) * 0.012
            }
          }
          node.vx = Math.max(-0.6, Math.min(0.6, node.vx * 0.995))
          node.vy = Math.max(-0.6, Math.min(0.6, node.vy * 0.995))
          node.x += node.vx
          node.y += node.vy
          if (node.x < -20) node.x = width + 20
          if (node.x > width + 20) node.x = -20
          if (node.y < -20) node.y = height + 20
          if (node.y > height + 20) node.y = -20
        }
      }

      for (let i = 0; i < nodes.length; i += 1) {
        for (let j = i + 1; j < nodes.length; j += 1) {
          const a = nodes[i]
          const b = nodes[j]
          const distance = Math.hypot(a.x - b.x, a.y - b.y)
          if (distance < linkDistance) {
            context.strokeStyle = `rgba(${colours.link}, ${(1 - distance / linkDistance) * 0.42})`
            context.lineWidth = 1
            context.beginPath()
            context.moveTo(a.x, a.y)
            context.lineTo(b.x, b.y)
            context.stroke()
          }
        }
      }

      if (pointer.active) {
        for (const node of nodes) {
          const distance = Math.hypot(pointer.x - node.x, pointer.y - node.y)
          if (distance < 180) {
            context.strokeStyle = `rgba(${colours.glow}, ${(1 - distance / 180) * 0.6})`
            context.beginPath()
            context.moveTo(pointer.x, pointer.y)
            context.lineTo(node.x, node.y)
            context.stroke()
          }
        }
      }

      for (const node of nodes) {
        const glow = reduceMotion ? 0.7 : 0.55 + Math.sin(time / 900 + node.pulse) * 0.3
        context.fillStyle = `rgba(${colours.node}, ${glow})`
        context.beginPath()
        context.arc(node.x, node.y, node.r, 0, Math.PI * 2)
        context.fill()
      }
    }

    function loop(time) {
      if (visible && !document.hidden) draw(time)
      frame = window.requestAnimationFrame(loop)
    }

    function move(event) {
      const rect = host.getBoundingClientRect()
      pointer.x = event.clientX - rect.left
      pointer.y = event.clientY - rect.top
      pointer.active = pointer.x >= 0 && pointer.y >= 0 && pointer.x <= rect.width && pointer.y <= rect.height
    }

    function leave() {
      pointer.active = false
    }

    seed()
    draw()
    const resize = new ResizeObserver(() => { seed(); draw() })
    resize.observe(host)
    const intersection = 'IntersectionObserver' in window
      ? new IntersectionObserver(([entry]) => { visible = entry.isIntersecting })
      : null
    intersection?.observe(host)
    if (!reduceMotion) {
      host.addEventListener('pointermove', move, { passive: true })
      host.addEventListener('pointerleave', leave)
      frame = window.requestAnimationFrame(loop)
    }

    return () => {
      window.cancelAnimationFrame(frame)
      resize.disconnect()
      intersection?.disconnect()
      host.removeEventListener('pointermove', move)
      host.removeEventListener('pointerleave', leave)
    }
  }, [tone, density])

  return <canvas ref={canvasRef} className={`live-network ${className}`.trim()} aria-hidden="true" />
}
