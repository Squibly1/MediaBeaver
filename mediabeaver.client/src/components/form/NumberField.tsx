import { Field, type FieldLayoutProps } from './Field'
import styles from './form.module.css'

interface NumberFieldProps extends FieldLayoutProps {
  /** NaN while the box is empty. */
  value: number
  onChange: (value: number) => void
  min?: number
  max?: number
  step?: number
  required?: boolean
}

export function NumberField({ label, hint, half, value, onChange, min, max, step = 1, required }: NumberFieldProps) {
  return (
    <Field label={label} hint={hint} half={half}>
      {({ id, hintId, touchedProps }) => (
        <input
          type="number"
          inputMode="numeric"
          id={id}
          {...touchedProps}
          aria-describedby={hintId}
          value={Number.isNaN(value) ? '' : value}
          onChange={(e) => onChange(e.target.valueAsNumber)}
          min={min}
          max={max}
          step={step}
          required={required}
          className={`${styles.control} ${styles.number}`}
        />
      )}
    </Field>
  )
}
