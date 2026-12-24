import { useCallback, useEffect, useState } from 'react'

/** Loads data when `load` changes, ignoring answers that arrive after a newer request. */
export function useLoad<T>(load: () => Promise<T>) {
  const [state, setState] = useState<{ data?: T; error?: string; source?: () => Promise<T> }>({})
  const [version, setVersion] = useState(0)

  useEffect(() => {
    let current = true
    load().then(
      data => current && setState({ data, source: load }),
      (error: Error) => current && setState({ error: error.message, source: load }),
    )
    return () => { current = false }
  }, [load, version])

  const reload = useCallback(() => setVersion(v => v + 1), [])
  const fresh = state.source === load
  return { data: fresh ? state.data : undefined, error: fresh ? state.error : undefined, reload }
}
