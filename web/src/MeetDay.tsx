import { useCallback, useState } from 'react'
import { api, lifts, type Lift, type Meet, type MeetLift } from './api'
import { Barbell } from './Barbell'
import { Choice } from './Choice'
import { showDay, weight } from './format'
import { barAndCollarsKg } from './plates'
import { useLoad } from './useLoad'

const step = 2.5
const maxKg = 600

export function MeetDay({ id }: { id: number }) {
  const load = useCallback(() => api.meet(id), [id])
  const { data, error, reload } = useLoad(load)
  const [updated, setUpdated] = useState<Meet | null>(null)
  const [chosen, setChosen] = useState<Lift | null>(null)
  const [deleteError, setDeleteError] = useState('')

  if (error) return <p className="error" role="alert">{error} <button onClick={reload}>Try again</button> <a href="#/meets">All meets</a></p>
  const meet = updated ?? data
  if (!meet) return <p className="muted">Loading meet…</p>

  // Open on the lift in progress, so a refresh in the warm-up room loses nothing.
  const lift = chosen ?? meet.lifts.find(l => l.suggestedNextKg !== null)?.lift ?? 'Deadlift'
  const current = meet.lifts.find(l => l.lift === lift)!
  const done = current.attempts.filter(a => a.result !== 'Pending').length
  const next = lifts[lifts.indexOf(lift) + 1]

  async function remove() {
    if (!confirm(`Delete ${meet!.name} and its attempts?`)) return
    try {
      await api.deleteMeet(id)
      location.hash = '#/meets'
    } catch (e) {
      setDeleteError((e as Error).message)
    }
  }

  return (
    <>
      <div className="bar">
        <div>
          <h1>{meet.name}</h1>
          <p className="muted">{showDay(meet.date)}</p>
        </div>
        <p className="total">Total <strong>{meet.totalKg === null ? '–' : weight(meet.totalKg, 'Kg')}</strong></p>
      </div>
      <Choice legend="Lift" hideLegend options={lifts} value={lift} onChange={setChosen} />
      <Platform key={`${lift}-${done}`} meetId={id} lift={current} onRecorded={saved => { setChosen(lift); setUpdated(saved) }} />
      {done === 3 && next && <button className="primary" onClick={() => setChosen(next)}>Go to {next.toLowerCase()}</button>}
      <p className="foot">
        <button onClick={remove}>Delete meet</button>
        {deleteError && <span className="error" role="alert">{deleteError}</span>}
      </p>
    </>
  )
}

function Platform({ meetId, lift, onRecorded }: { meetId: number; lift: MeetLift; onRecorded: (meet: Meet) => void }) {
  const recorded = lift.attempts.filter(a => a.result !== 'Pending')
  const latest = recorded.at(-1)
  const [fixing, setFixing] = useState(false)
  const [kg, setKg] = useState(lift.suggestedNextKg)
  const [error, setError] = useState('')
  const [saving, setSaving] = useState(false)

  const number = fixing ? latest!.number : recorded.length + 1
  const before = lift.attempts.find(a => a.number === number - 1)
  const lowest = before ? before.actualKg! + (before.result === 'Good' ? step : 0) : barAndCollarsKg

  async function record(good: boolean) {
    setSaving(true)
    setError('')
    try {
      const saved = await api.recordAttempt(meetId, lift.lift, number, kg!, good)
      setFixing(false)
      setKg(saved.lifts.find(l => l.lift === lift.lift)!.suggestedNextKg)
      onRecorded(saved)
    } catch (e) {
      setError((e as Error).message)
    } finally {
      setSaving(false)
    }
  }

  function toggleFix() {
    setKg(fixing ? lift.suggestedNextKg : latest!.actualKg)
    setError('')
    setFixing(!fixing)
  }

  return (
    <div className="platform">
      <ol className="attempts">
        {lift.attempts.map(a => (
          <li key={a.number} className={a.result.toLowerCase()} aria-current={a.number === number ? 'step' : undefined}>
            <span>Attempt {a.number}</span>
            <strong>{weight(a.actualKg ?? a.plannedKg, 'Kg')}</strong>
            <span>{a.result === 'Pending' ? 'Planned' : a.result === 'Good' ? '✓ Good lift' : '✕ No lift'}</span>
          </li>
        ))}
      </ol>

      {kg === null ? (
        <p className="result">{lift.bestKg === null ? `No good ${lift.lift.toLowerCase()} this time, so there is no total.` : `Best ${lift.lift.toLowerCase()}: ${weight(lift.bestKg, 'Kg')}`}</p>
      ) : (
        <section aria-label={`Attempt ${number}`}>
          <h2>{fixing ? `Correct attempt ${number}` : `Attempt ${number}`}</h2>
          <div className="weight">
            <button aria-label="Lower by 2.5 kg" disabled={kg <= lowest} onClick={() => setKg(kg - step)}>−</button>
            <p aria-live="polite"><strong>{weight(kg, 'Kg')}</strong><span>{weight(kg, 'Lb')}</span></p>
            <button aria-label="Raise by 2.5 kg" disabled={kg >= maxKg} onClick={() => setKg(kg + step)}>+</button>
          </div>
          <Barbell kg={kg} />
          {error && <p className="error" role="alert">{error}</p>}
          <div className="verdict">
            <button className="good" disabled={saving} onClick={() => record(true)}>Good lift</button>
            <button className="miss" disabled={saving} onClick={() => record(false)}>No lift</button>
          </div>
        </section>
      )}
      {latest && <button className="fix" onClick={toggleFix}>{fixing ? 'Cancel correction' : `Correct attempt ${latest.number}`}</button>}
    </div>
  )
}
