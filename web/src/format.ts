import type { Unit } from './api'

const kgPerLb = 0.45359237

export const toLb = (kg: number) => kg / kgPerLb
export const inUnit = (kg: number, unit: Unit) => (unit === 'Kg' ? kg : toLb(kg))
export const num = (value: number, digits = 1) => value.toLocaleString('en-US', { maximumFractionDigits: digits })
export const weight = (kg: number, unit: Unit, digits = 1) => `${num(inUnit(kg, unit), digits)} ${unit.toLowerCase()}`

/** Dates arrive as yyyy-mm-dd. Reading them as local time keeps them on the right day. */
export const parseDay = (day: string) => new Date(`${day}T00:00`)
export const showDay = (day: string, year = true) =>
  parseDay(day).toLocaleDateString('en-US', { month: 'short', day: 'numeric', year: year ? 'numeric' : undefined })

export function today() {
  const now = new Date()
  return `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(now.getDate()).padStart(2, '0')}`
}
