import { useCallback, useEffect, useState, useSyncExternalStore } from 'react'
import { AccountPage } from './AccountPage'
import { api, signedOutEvent, type Account, type ApiError } from './api'
import { MeetDay } from './MeetDay'
import { Meets } from './Meets'
import { SignIn } from './SignIn'
import { Training } from './Training'

const subscribe = (changed: () => void) => {
  addEventListener('hashchange', changed)
  return () => removeEventListener('hashchange', changed)
}

export function App() {
  // undefined while checking for a session, null when signed out.
  const [account, setAccount] = useState<Account | null>()
  const [error, setError] = useState('')

  const check = useCallback(() => {
    api.account().then(setAccount, (e: ApiError) => (e.status === 401 ? setAccount(null) : setError(e.message)))
  }, [])

  useEffect(() => {
    const signedOut = () => setAccount(null)
    addEventListener(signedOutEvent, signedOut)
    check()
    return () => removeEventListener(signedOutEvent, signedOut)
  }, [check])

  function leave() {
    location.hash = '#/'
    setAccount(null)
  }

  if (account) return <SignedIn account={account} onSignedOut={leave} />
  return (
    <>
      <header><a className="brand" href="#/">Meet Planner</a></header>
      <main>
        {error && <p className="error" role="alert">{error} <button onClick={() => { setError(''); check() }}>Try again</button></p>}
        {account === null && <SignIn onSignedIn={setAccount} />}
      </main>
    </>
  )
}

function SignedIn({ account, onSignedOut }: { account: Account; onSignedOut: () => void }) {
  const hash = useSyncExternalStore(subscribe, () => location.hash)
  const meetId = /^#\/meets\/(\d+)$/.exec(hash)?.[1]
  const page = hash.startsWith('#/meets') ? 'meets' : hash === '#/account' ? 'account' : 'training'
  const current = (name: string) => (page === name ? 'page' : undefined)
  return (
    <>
      <header>
        <a className="brand" href="#/">Meet Planner</a>
        <nav aria-label="Main">
          <a href="#/" aria-current={current('training')}>Training</a>
          <a href="#/meets" aria-current={current('meets')}>Meets</a>
          <a href="#/account" aria-current={current('account')}>{account.isDemo ? 'Demo' : 'Account'}</a>
        </nav>
      </header>
      <main>
        {page === 'account' ? <AccountPage account={account} onSignedOut={onSignedOut} />
          : meetId ? <MeetDay key={meetId} id={Number(meetId)} />
          : page === 'meets' ? <Meets /> : <Training />}
      </main>
    </>
  )
}
