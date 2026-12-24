export const barAndCollarsKg = 25
const plates = [25, 20, 15, 10, 5, 2.5, 1.25]

/** Plates for one side of a 20 kg bar with 2.5 kg collars, heaviest first. */
export function platesPerSide(totalKg: number): number[] {
  let side = (totalKg - barAndCollarsKg) / 2
  const loaded: number[] = []
  for (const plate of plates) {
    while (side >= plate) {
      loaded.push(plate)
      side -= plate
    }
  }
  return loaded
}
