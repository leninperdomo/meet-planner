import { useState, type FormEvent } from 'react'
import { api, ApiError, type Strategy } from './api'
import { Choice } from './Choice'
import { showDay } from './format'
import { useLoad } from './useLoad'

const strategies = ['Conservative', 'Standard', 'Aggressive'] as const
const strategyHelp: Record<Strategy, string> = {
  Conservative: 'Attempts at 88%, 93% and 98% of your max. Good for a first meet.',
  Standard: 'Attempts at 90%, 96% and 100% of your max.',
  Aggressive: 'Attempts at 92%, 98% and 103% of your max, to go for a record.',
}
const maxFields = [['squatMaxKg', 'Squat'], ['benchMaxKg', 'Bench'], ['deadliftMaxKg', 'Deadlift']] as const

export function Meets() {
  const { data: meets, error: loadError, reload } = useLoad(api.meets)
  const [strategy, setStrategy] = useState<Strategy>('Standard')
  const [error, setError] = useState<ApiError | null>(null)
  const [saving, setSaving] = useState(false)

  async function create(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const form = new FormData(event.currentTarget)
    const max = (field: string) => (form.get(field) ? Number(form.get(field)) : null)
    setSaving(true)
    setError(null)
    try {
      const meet = await api.addMeet({
        name: String(form.get('name')), date: String(form.get('date')), strategy,
        squatMaxKg: max('squatMaxKg'), benchMaxKg: max('benchMaxKg'), deadliftMaxKg: max('deadliftMaxKg'),
      })
      location.hash = `#/meets/${meet.id}`
    } catch (e) {
      setError(e as ApiError)
      setSaving(false)
    }
  }

  return (
    <>
      <div className="bar"><h1>Meets</h1></div>
      <div className="columns">
        <form onSubmit={create} className="panel">
          <h2>Plan a meet</h2>
          <div className="fields">
            <label className="wide">Name<input name="name" required maxLength={100} /></label>
            <label className="wide">Date<input name="date" type="date" required /></label>
          </div>
          <Choice legend="Attempts" options={strategies} value={strategy} onChange={setStrategy} />
          <p className="muted">{strategyHelp[strategy]}</p>
          <div className="fields three">
            {maxFields.map(([field, lift]) => (
              <label key={field}>{lift} max (kg)
                <input name={field} type="number" inputMode="decimal" min="25" max="600" step="any" aria-invalid={!!error?.fields[field]} />
              </label>
            ))}
          </div>
          <p className="muted">Leave a max blank to use your best estimate from the last 12 weeks.</p>
          {error && (
            <div className="error" role="alert">
              {maxFields.filter(([field]) => error.fields[field]).map(([field, lift]) => <p key={field}>{lift}: {error.fields[field]}</p>)}
              {!maxFields.some(([field]) => error.fields[field]) && <p>{error.message}</p>}
            </div>
          )}
          <button className="primary" disabled={saving}>Plan attempts</button>
        </form>
        <section aria-label="Your meets">
          {loadError && <p className="error" role="alert">{loadError} <button onClick={reload}>Try again</button></p>}
          {meets?.length === 0 && <p className="empty">Your meets will appear here once you plan one.</p>}
          <ul className="meets">
            {meets?.map(meet => (
              <li key={meet.id}><a href={`#/meets/${meet.id}`}><strong>{meet.name}</strong> <span className="muted">{showDay(meet.date)}</span></a></li>
            ))}
          </ul>
        </section>
      </div>
    </>
  )
}
