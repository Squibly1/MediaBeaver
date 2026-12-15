import { Field, type FieldLayoutProps } from './Field'
import styles from './form.module.css'

interface TextAreaFieldProps extends FieldLayoutProps {
  value: string
  onChange: (value: string) => void
  rows?: number
  maxLength?: number
  required?: boolean
}

export function TextAreaField({ label, hint, half, value, onChange, rows = 6, maxLength, required }: TextAreaFieldProps) {
  return (
    <Field label={label} hint={hint} half={half}>
      {({ id, hintId, touchedProps }) => (
        <textarea
          id={id}
          {...touchedProps}
          aria-describedby={hintId}
          value={value}
          onChange={(e) => onChange(e.target.value)}
          rows={rows}
          maxLength={maxLength}
          required={required}
          className={`${styles.control} ${styles.textarea}`}
        />
      )}
    </Field>
  )
}
