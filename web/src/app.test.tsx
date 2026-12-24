import { cleanup, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { Attempt, Meet } from './api'
import { App } from './App'
import { today, weight } from './format'
import { MeetDay } from './MeetDay'
import { barAndCollarsKg, platesPerSide } from './plates'

afterEach(() => { cleanup(); vi.unstubAllGlobals(); vi.useRealTimers() })

test('loads plates heaviest first', () => {
  expect(platesPerSide(25)).toEqual([])
  expect(platesPerSide(180)).toEqual([25, 25, 25, 2.5])
  expect(platesPerSide(192.5)).toEqual([25, 25, 25, 5, 2.5, 1.25])
})

test('every loadable weight is loaded exactly', () => {
  for (let kg = 25; kg <= 600; kg += 2.5) {
    expect(platesPerSide(kg).reduce((sum, plate) => sum + plate, 0) * 2 + barAndCollarsKg).toBe(kg)
  }
})

test('shows weights in either unit', () => {
  expect(weight(142.8816, 'Lb')).toBe('315 lb')
  expect(weight(192.5, 'Kg')).toBe('192.5 kg')
})

test('uses the local date late in the evening', () => {
  vi.useFakeTimers({ now: new Date(2026, 11, 3, 23, 30) })
  expect(today()).toBe('2026-12-03')
})

const planned = (): Attempt[] => [180, 192.5, 200].map((plannedKg, i) => ({ number: i + 1, plannedKg, actualKg: null, result: 'Pending' }))
const meet = (squat: Attempt[], suggestedNextKg: number | null): Meet => ({
  id: 1, name: 'Chicago Open', date: '2027-03-06', totalKg: null,
  lifts: [
    { lift: 'Squat', attempts: squat, bestKg: null, suggestedNextKg },
    { lift: 'Bench', attempts: planned(), bestKg: null, suggestedNextKg: 180 },
    { lift: 'Deadlift', attempts: planned(), bestKg: null, suggestedNextKg: 180 },
  ],
})
const reply = (body: unknown, status = 200) => new Response(JSON.stringify(body), { status })

test('records a miss, then will not let the bar drop', async () => {
  const missed = planned()
  missed[0] = { ...missed[0], actualKg: 182.5, result: 'Miss' }
  const fetch = vi.fn().mockResolvedValueOnce(reply(meet(planned(), 180))).mockResolvedValueOnce(reply(meet(missed, 182.5)))
  vi.stubGlobal('fetch', fetch)
  render(<MeetDay id={1} />)

  await userEvent.click(await screen.findByRole('button', { name: 'Raise by 2.5 kg' }))
  await userEvent.click(screen.getByRole('button', { name: 'No lift' }))

  await screen.findByRole('heading', { name: 'Attempt 2' })
  expect(fetch.mock.calls[1][0]).toBe('/api/meets/1/attempts/Squat/1')
  expect(JSON.parse(fetch.mock.calls[1][1].body)).toEqual({ weightKg: 182.5, good: false })
  expect((screen.getByRole('button', { name: 'Lower by 2.5 kg' }) as HTMLButtonElement).disabled).toBe(true)
})

test('keeps the attempt open and says why when saving fails', async () => {
  vi.stubGlobal('fetch', vi.fn().mockResolvedValueOnce(reply(meet(planned(), 180))).mockRejectedValueOnce(new TypeError('offline')))
  render(<MeetDay id={1} />)
  await userEvent.click(await screen.findByRole('button', { name: 'Good lift' }))
  expect((await screen.findByRole('alert')).textContent).toContain('Could not reach the server')
  expect((screen.getByRole('button', { name: 'Good lift' }) as HTMLButtonElement).disabled).toBe(false)
})

test('starts a demo from the sign-in screen', async () => {
  location.hash = '#/meets'
  const fetch = vi.fn()
    .mockResolvedValueOnce(reply({}, 401))
    .mockResolvedValueOnce(reply({ email: null, isDemo: true }))
    .mockResolvedValueOnce(reply([{ id: 1, name: 'Lakefront Open', date: '2027-01-15' }]))
  vi.stubGlobal('fetch', fetch)
  render(<App />)
  await userEvent.click(await screen.findByRole('button', { name: 'Try the demo' }))
  await screen.findByRole('link', { name: /Lakefront Open/ })
  expect(fetch.mock.calls[1][0]).toBe('/api/account/demo')
})

test('returns to sign-in when the session has ended', async () => {
  location.hash = '#/meets'
  vi.stubGlobal('fetch', vi.fn().mockResolvedValueOnce(reply({ email: 'a@example.com', isDemo: false })).mockResolvedValueOnce(reply({}, 401)))
  render(<App />)
  await screen.findByRole('heading', { name: 'Sign in' })
})

test('offers a retry, not a sign-in form, when the server is down', async () => {
  vi.stubGlobal('fetch', vi.fn().mockRejectedValue(new TypeError('offline')))
  render(<App />)
  await screen.findByRole('button', { name: 'Try again' })
  expect(screen.queryByRole('button', { name: 'Sign in' })).toBeNull()
})
