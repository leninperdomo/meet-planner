import { useEffect, useRef, useState } from 'react'
import type { ProgressPoint, Unit } from './api'
import { inUnit, num, parseDay, showDay } from './format'

const height = 240
const pad = { top: 24, right: 20, bottom: 30, left: 44 }

function ticks(min: number, max: number) {
  const step = [5, 10, 20, 25, 50, 100, 200].find(s => (max - min) / s <= 4) ?? 500
  const from = Math.floor(min / step) * step
  const count = Math.max(1, Math.ceil((max - from) / step))
  return Array.from({ length: count + 1 }, (_, i) => from + i * step)
}

export function ProgressChart({ points, unit, name }: { points: ProgressPoint[]; unit: Unit; name: string }) {
  const box = useRef<HTMLDivElement>(null)
  const [width, setWidth] = useState(600)
  const [active, setActive] = useState<number | null>(null)

  useEffect(() => {
    const observer = new ResizeObserver(([entry]) => setWidth(entry.contentRect.width))
    observer.observe(box.current!)
    return () => observer.disconnect()
  }, [])

  const values = points.map(p => inUnit(p.estimatedMaxKg, unit))
  const yTicks = ticks(Math.min(...values), Math.max(...values))
  const [low, high] = [yTicks[0], yTicks[yTicks.length - 1]]
  const times = points.map(p => parseDay(p.date).getTime())
  const span = times[times.length - 1] - times[0]
  const x = (i: number) => span === 0 ? (pad.left + width - pad.right) / 2
    : pad.left + ((times[i] - times[0]) / span) * (width - pad.left - pad.right)
  const y = (value: number) => height - pad.bottom - ((value - low) / (high - low)) * (height - pad.top - pad.bottom)

  const last = points.length - 1
  const shown = active === null ? null : Math.min(active, last)

  function pick(clientX: number) {
    const at = clientX - box.current!.getBoundingClientRect().left
    setActive(points.reduce((best, _, i) => (Math.abs(x(i) - at) < Math.abs(x(best) - at) ? i : best), 0))
  }

  return (
    <div className="chart" ref={box}>
      <svg
        width={width} height={height} role="img" tabIndex={0}
        aria-label={`Estimated ${name} max over time, from ${num(values[0])} to ${num(values[last])} ${unit.toLowerCase()}. Use the arrow keys to read each day.`}
        onPointerMove={e => pick(e.clientX)} onPointerDown={e => pick(e.clientX)}
        onPointerLeave={() => setActive(null)} onBlur={() => setActive(null)}
        onKeyDown={e => {
          const move = { ArrowLeft: -1, ArrowRight: 1 }[e.key]
          if (move) setActive(Math.max(0, Math.min(last, shown === null ? last : shown + move)))
        }}
      >
        {yTicks.map(tick => (
          <g key={tick}>
            <line className="grid" x1={pad.left} x2={width - pad.right} y1={y(tick)} y2={y(tick)} />
            <text x={pad.left - 8} y={y(tick)} dy="0.32em" textAnchor="end">{num(tick)}</text>
          </g>
        ))}
        <text x={x(0)} y={height - 8} textAnchor={span === 0 ? 'middle' : 'start'}>{showDay(points[0].date)}</text>
        {span > 0 && <text x={x(last)} y={height - 8} textAnchor="end">{showDay(points[last].date)}</text>}
        {shown !== null && <line className="crosshair" x1={x(shown)} x2={x(shown)} y1={pad.top} y2={height - pad.bottom} />}
        <polyline points={values.map((v, i) => `${x(i)},${y(v)}`).join(' ')} />
        {values.map((v, i) => (
          (points.length <= 40 || i === shown || i === last) &&
          <circle key={points[i].date} cx={x(i)} cy={y(v)} r={i === shown ? 6 : 4} />
        ))}
      </svg>
      {shown !== null && (
        <div className="tooltip" role="status" style={{ left: Math.max(60, Math.min(width - 60, x(shown))), top: y(values[shown]) }}>
          <strong>{num(values[shown])} {unit.toLowerCase()}</strong> {showDay(points[shown].date)}
        </div>
      )}
    </div>
  )
}
