import { num } from './format'
import { platesPerSide } from './plates'

const size: Record<number, [height: number, width: number]> = {
  25: [120, 17], 20: [120, 15], 15: [106, 13], 10: [88, 12], 5: [64, 10], 2.5: [50, 8], 1.25: [40, 7],
}

/** One side of the loaded bar, in competition plate colors. */
export function Barbell({ kg }: { kg: number }) {
  const plates = platesPerSide(kg)
  const counts = [...Map.groupBy(plates, p => p)].map(([plate, all]) => `${all.length} × ${num(plate, 2)}`)
  const summary = plates.length ? `Each side: ${counts.join(', ')} kg` : 'Empty bar and collars'
  // Each plate starts where the ones inside it end.
  const edge = (count: number) => plates.slice(0, count).reduce((x, plate) => x + size[plate][1] + 1.5, 62)
  const x = edge(plates.length)
  const drawn = plates.map((plate, i) => {
    const [h, w] = size[plate]
    return <rect key={i} className={`plate p${String(plate).replace('.', '-')}`} x={edge(i)} y={65 - h / 2} width={w} height={h} rx="2" />
  })
  const end = Math.max(250, x + 40)
  return (
    <figure className="barbell">
      <svg viewBox={`0 0 ${end} 130`} aria-hidden="true">
        <rect className="steel" x="0" y="61" width="54" height="8" />
        <rect className="steel" x="54" y="53" width="7" height="24" rx="1" />
        <rect className="steel" x="61" y="58" width={end - 61} height="14" rx="2" />
        {drawn}
        <rect className="collar" x={x} y="50" width="13" height="30" rx="2" />
      </svg>
      <figcaption>{summary}</figcaption>
    </figure>
  )
}
