import { useState } from 'react'
import { api, type Account } from './api'

export function AccountPage({ account, onSignedOut }: { account: Account; onSignedOut: () => void }) {
  const [error, setError] = useState('')

  async function leave(action: () => Promise<void>) {
    try {
      await action()
      onSignedOut()
    } catch (e) {
      setError((e as Error).message)
    }
  }

  function remove() {
    if (confirm('Delete your account with all its training and meets? This cannot be undone.')) leave(api.deleteAccount)
  }

  return (
    <>
      <h1>Account</h1>
      <p>{account.isDemo ? 'You are using a demo. It is deleted after 24 hours, or when you end it.' : `Signed in as ${account.email}`}</p>
      {error && <p className="error" role="alert">{error}</p>}
      <p className="row">
        {account.isDemo
          ? <button onClick={() => leave(api.deleteAccount)}>End demo</button>
          : <><button onClick={() => leave(api.logout)}>Sign out</button> <button className="danger" onClick={remove}>Delete account</button></>}
      </p>
    </>
  )
}
