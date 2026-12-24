import { useState, type FormEvent } from 'react'
import { api, type Account, type ApiError } from './api'

export function SignIn({ onSignedIn }: { onSignedIn: (account: Account) => void }) {
  const [creating, setCreating] = useState(false)
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)

  async function enter(start: () => Promise<Account>) {
    setBusy(true)
    setError('')
    try {
      onSignedIn(await start())
    } catch (e) {
      setError((e as ApiError).message)
      setBusy(false)
    }
  }

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const form = new FormData(event.currentTarget)
    const [email, password] = [String(form.get('email')), String(form.get('password'))]
    enter(() => (creating ? api.register(email, password) : api.login(email, password)))
  }

  return (
    <div className="welcome">
      <section>
        <h1>Plan your attempts from the training you log.</h1>
        <p>Log squat, bench and deadlift sets, watch your estimated max, and walk into a meet with nine attempts ready and the plates worked out.</p>
        <button className="primary" disabled={busy} onClick={() => enter(api.startDemo)}>Try the demo</button>
        <p className="muted">No sign-up. You get your own copy of sample data, deleted after 24 hours.</p>
      </section>
      <form onSubmit={submit} className="panel">
        <h2>{creating ? 'Create an account' : 'Sign in'}</h2>
        <label>Email
          <input name="email" type="email" autoComplete="email" required maxLength={254} />
        </label>
        <label>Password
          <input name="password" type="password" autoComplete={creating ? 'new-password' : 'current-password'} required
            minLength={creating ? 10 : undefined} maxLength={128} aria-describedby={creating ? 'password-help' : undefined} />
        </label>
        {creating && <p id="password-help" className="muted">Use at least 10 characters.</p>}
        {error && <p className="error" role="alert">{error}</p>}
        <button className="primary" disabled={busy}>{creating ? 'Create account' : 'Sign in'}</button>
        <button type="button" className="fix" onClick={() => { setCreating(!creating); setError('') }}>
          {creating ? 'I already have an account' : 'Create an account'}
        </button>
      </form>
    </div>
  )
}
