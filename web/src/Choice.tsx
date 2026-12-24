interface Props<T extends string> {
  legend: string
  options: readonly T[]
  value: T
  onChange: (value: T) => void
  hideLegend?: boolean
}

/** A segmented control built on radio buttons, so arrow keys and screen readers work. */
export function Choice<T extends string>({ legend, options, value, onChange, hideLegend }: Props<T>) {
  return (
    <fieldset className="choice">
      <legend className={hideLegend ? 'sr-only' : undefined}>{legend}</legend>
      <div>
        {options.map(option => (
          <label key={option}>
            <input type="radio" name={legend} checked={option === value} onChange={() => onChange(option)} />
            <span>{option}</span>
          </label>
        ))}
      </div>
    </fieldset>
  )
}
