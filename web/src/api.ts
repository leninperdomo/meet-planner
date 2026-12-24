export const lifts = ['Squat', 'Bench', 'Deadlift'] as const
export type Lift = (typeof lifts)[number]
export type Unit = 'Kg' | 'Lb'
export type Strategy = 'Conservative' | 'Standard' | 'Aggressive'

export interface TrainingSet {
  id: number
  lift: Lift
  performedOn: string
  weightKg: number
  weightLb: number
  enteredUnit: Unit
  reps: number
  notes: string | null
  estimatedMaxKg: number | null
}
export interface SetInput {
  lift: Lift
  performedOn: string
  weight: number
  unit: Unit
  reps: number
  notes: string
}
export interface ProgressPoint { date: string; estimatedMaxKg: number }
export interface Account { email: string | null; isDemo: boolean }
export interface MeetSummary { id: number; name: string; date: string }
export interface Attempt {
  number: number
  plannedKg: number
  actualKg: number | null
  result: 'Pending' | 'Good' | 'Miss'
}
export interface MeetLift { lift: Lift; attempts: Attempt[]; bestKg: number | null; suggestedNextKg: number | null }
export interface Meet extends MeetSummary { lifts: MeetLift[]; totalKg: number | null }
export interface MeetInput {
  name: string
  date: string
  strategy: Strategy
  squatMaxKg: number | null
  benchMaxKg: number | null
  deadliftMaxKg: number | null
}

export class ApiError extends Error {
  /** Messages by field name, for showing next to inputs. */
  readonly fields: Record<string, string>
  readonly status: number

  constructor(message: string, fields: Record<string, string> = {}, status = 0) {
    super(message)
    this.status = status
    this.fields = fields
  }
}

/** Sent when the server no longer recognizes this session, so the app can show the sign-in screen. */
export const signedOutEvent = 'signed-out'

const statusMessages: Record<number, string> = {
  401: 'Sign in to continue.',
  404: 'That was not found. It may have been deleted.',
  429: 'Too many tries. Wait a minute, then try again.',
}

async function request<T>(path: string, method = 'GET', body?: unknown): Promise<T> {
  let response: Response
  try {
    response = await fetch(`/api${path}`, {
      method,
      headers: body === undefined ? undefined : { 'Content-Type': 'application/json' },
      body: body === undefined ? undefined : JSON.stringify(body),
    })
  } catch {
    throw new ApiError('Could not reach the server. Check your connection and try again.')
  }
  if (response.status === 401) dispatchEvent(new Event(signedOutEvent))
  if (response.status === 204) return undefined as T
  if (response.ok) return response.json()

  const problem: { detail?: string; errors?: Record<string, string[]> } = await response.json().catch(() => ({}))
  const fields = Object.fromEntries(Object.entries(problem.errors ?? {}).map(([field, messages]) => [field, messages[0]]))
  throw new ApiError(
    Object.values(fields)[0] ?? problem.detail ?? statusMessages[response.status] ?? 'Something went wrong on the server. Try again.',
    fields,
    response.status,
  )
}

export const api = {
  account: () => request<Account>('/account'),
  register: (email: string, password: string) => request<Account>('/account/register', 'POST', { email, password }),
  login: (email: string, password: string) => request<Account>('/account/login', 'POST', { email, password }),
  startDemo: () => request<Account>('/account/demo', 'POST'),
  logout: () => request<void>('/account/logout', 'POST'),
  deleteAccount: () => request<void>('/account', 'DELETE'),
  sets: (lift: Lift) => request<TrainingSet[]>(`/sets?lift=${lift}`),
  addSet: (set: SetInput) => request<TrainingSet>('/sets', 'POST', set),
  updateSet: (id: number, set: SetInput) => request<TrainingSet>(`/sets/${id}`, 'PUT', set),
  deleteSet: (id: number) => request<void>(`/sets/${id}`, 'DELETE'),
  progress: (lift: Lift) => request<ProgressPoint[]>(`/progress/${lift}`),
  meets: () => request<MeetSummary[]>('/meets'),
  meet: (id: number) => request<Meet>(`/meets/${id}`),
  addMeet: (meet: MeetInput) => request<Meet>('/meets', 'POST', meet),
  deleteMeet: (id: number) => request<void>(`/meets/${id}`, 'DELETE'),
  recordAttempt: (meetId: number, lift: Lift, number: number, weightKg: number, good: boolean) =>
    request<Meet>(`/meets/${meetId}/attempts/${lift}/${number}`, 'PUT', { weightKg, good }),
}
