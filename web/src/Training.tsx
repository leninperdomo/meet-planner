import { useCallback, useState, type FormEvent } from 'react'
import { api, ApiError, lifts, type Lift, type TrainingSet, type Unit } from './api'
import { Choice } from './Choice'
import { num, showDay, today, weight } from './format'
import { ProgressChart } from './ProgressChart'
import { useLoad } from './useLoad'

const units = ['Kg', 'Lb'] as const
const blank = () => ({ performedOn: today(), weight: '', reps: '', notes: '' })
const enteredWeight = (set: TrainingSet) => (set.enteredUnit === 'Lb' ? set.weightLb : set.weightKg)

export function Training() {
  const [lift, setLift] = useState<Lift>('Squat')
  const [unit, setUnit] = useState<Unit>(() => (localStorage.getItem('unit') === 'Kg' ? 'Kg' : 'Lb'))
  const [form, setForm] = useState(blank)
  const [editing, setEditing] = useState<number | null>(null)
  const [error, setError] = useState<ApiError | null>(null)
  const [saving, setSaving] = useState(false)

  const load = useCallback(async () => {
    const [sets, progress] = await Promise.all([api.sets(lift), api.progress(lift)])
    return { sets, progress }
  }, [lift])
  const { data, error: loadError, reload } = useLoad(load)

  function changeUnit(next: Unit) {
    setUnit(next)
    localStorage.setItem('unit', next)
  }

  function stopEditing() {
    setEditing(null)
    setForm(blank())
    setError(null)
  }

  function edit(set: TrainingSet) {
    changeUnit(set.enteredUnit)
    setEditing(set.id)
    setError(null)
    setForm({ performedOn: set.performedOn, weight: String(enteredWeight(set)), reps: String(set.reps), notes: set.notes ?? '' })
    document.getElementById('weight')?.focus()
  }

  async function save(event: FormEvent) {
    event.preventDefault()
    setSaving(true)
    setError(null)
    const input = { lift, unit, performedOn: form.performedOn, weight: Number(form.weight), reps: Number(form.reps), notes: form.notes }
    try {
      if (editing === null) {
        await api.addSet(input)
        // The next set is usually the same weight, so only the notes are cleared.
        setForm({ ...form, notes: '' })
      } else {
        await api.updateSet(editing, input)
        stopEditing()
      }
      reload()
    } catch (e) {
      setError(e as ApiError)
    } finally {
      setSaving(false)
    }
  }

  async function remove(set: TrainingSet) {
    if (!confirm(`Delete ${num(enteredWeight(set), 2)} ${set.enteredUnit.toLowerCase()} for ${set.reps} on ${showDay(set.performedOn)}?`)) return
    try {
      await api.deleteSet(set.id)
      if (editing === set.id) stopEditing()
      reload()
    } catch (e) {
      setError(e as ApiError)
    }
  }

  const days = Map.groupBy(data?.sets ?? [], set => set.performedOn)
  const best = data?.progress.length ? Math.max(...data.progress.map(p => p.estimatedMaxKg)) : null

  return (
    <>
      <div className="bar">
        <h1>Training</h1>
        <Choice legend="Units" hideLegend options={units} value={unit} onChange={changeUnit} />
      </div>
      <Choice legend="Lift" hideLegend options={lifts} value={lift} onChange={next => { setLift(next); stopEditing() }} />

      <div className="columns">
        <form onSubmit={save} className="panel">
          <h2>{editing === null ? `Log a ${lift.toLowerCase()} set` : 'Edit set'}</h2>
          <div className="fields">
            <label>Weight ({unit.toLowerCase()})
              <input id="weight" type="number" inputMode="decimal" min="1" step="any" required value={form.weight} onChange={e => setForm({ ...form, weight: e.target.value })} />
            </label>
            <label>Reps
              <input type="number" inputMode="numeric" min="1" max="100" required value={form.reps} onChange={e => setForm({ ...form, reps: e.target.value })} />
            </label>
            <label className="wide">Date
              <input type="date" required value={form.performedOn} onChange={e => setForm({ ...form, performedOn: e.target.value })} />
            </label>
            <label className="wide">Notes (optional)
              <input maxLength={500} value={form.notes} onChange={e => setForm({ ...form, notes: e.target.value })} />
            </label>
          </div>
          {error && <p className="error" role="alert">{error.message}</p>}
          <button className="primary" disabled={saving}>{editing === null ? 'Log set' : 'Save changes'}</button>
          {editing !== null && <button type="button" onClick={stopEditing}>Cancel</button>}
        </form>

        <section aria-label="Progress">
          {loadError && <p className="error" role="alert">{loadError} <button onClick={reload}>Try again</button></p>}
          {best !== null && data && (
            <>
              <p className="stat"><strong>{weight(best, unit)}</strong> best estimated {lift.toLowerCase()} max</p>
              <ProgressChart points={data.progress} unit={unit} name={lift.toLowerCase()} />
              <details>
                <summary>Show as a table</summary>
                <table>
                  <thead><tr><th>Date</th><th>Estimated max</th></tr></thead>
                  <tbody>{data.progress.map(p => <tr key={p.date}><td>{showDay(p.date)}</td><td>{weight(p.estimatedMaxKg, unit)}</td></tr>)}</tbody>
                </table>
              </details>
            </>
          )}
          {data && best === null && (
            <p className="empty">Log a {lift.toLowerCase()} set of 10 reps or fewer to see your estimated max here.</p>
          )}
        </section>
      </div>

      {days.size > 0 && <h2>{lift} history</h2>}
      {[...days].map(([day, sets]) => (
        <section key={day} className="day">
          <h3>{showDay(day)}</h3>
          <ul>
            {sets.map(set => {
              const label = `${num(enteredWeight(set), 2)} ${set.enteredUnit.toLowerCase()} × ${set.reps}`
              return (
                <li key={set.id}>
                  <span className="set">{label}</span>
                  <span className="muted">
                    {set.estimatedMaxKg !== null && `Est. max ${weight(set.estimatedMaxKg, unit)}`}
                    {set.notes && <span className="notes">{set.notes}</span>}
                  </span>
                  <span className="actions">
                    <button aria-label={`Edit ${label}`} onClick={() => edit(set)}>Edit</button>
                    <button aria-label={`Delete ${label}`} onClick={() => remove(set)}>Delete</button>
                  </span>
                </li>
              )
            })}
          </ul>
        </section>
      ))}
    </>
  )
}
