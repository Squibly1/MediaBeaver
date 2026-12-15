import { Field, type FieldLayoutProps } from './Field'
import styles from './form.module.css'

export interface SelectOption<T extends string = string> {
  value: T
  label: string
}

interface SelectFieldProps<T extends string> extends FieldLayoutProps {
  value: T
  options: readonly SelectOption<T>[]
  onChange: (value: T) => void
}

export function SelectField<T extends string>({ label, hint, half, hideLabel, value, options, onChange }: SelectFieldProps<T>) {
  // Keep a saved value that isn't in the list (e.g. a retired model) visible rather than silently changing it.
  const allOptions = options.some((o) => o.value === value) ? options : [{ value, label: value }, ...options]

  return (
    <Field label={label} hint={hint} half={half} hideLabel={hideLabel}>
      {({ id, hintId, touchedProps }) => (
        <select
          id={id}
          {...touchedProps}
          aria-describedby={hintId}
          value={value}
          onChange={(e) => onChange(e.target.value as T)}
          className={styles.control}
        >
          {allOptions.map((option) => (
            <option key={option.value} value={option.value}>
              {option.label}
            </option>
          ))}
        </select>
      )}
    </Field>
  )
}
