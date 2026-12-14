import type { InputHTMLAttributes } from 'react'
import { Field, type FieldLayoutProps } from './Field'
import styles from './form.module.css'

type InputProps = Omit<InputHTMLAttributes<HTMLInputElement>, 'id' | 'value' | 'onChange' | 'children'>

interface TextFieldProps extends FieldLayoutProps, InputProps {
  value: string
  onChange: (value: string) => void
  /** Use a fixed-width font, for paths and patterns. */
  mono?: boolean
}

export function TextField({ label, hint, half, value, onChange, mono, className, ...inputProps }: TextFieldProps) {
  return (
    <Field label={label} hint={hint} half={half}>
      {({ id, hintId }) => (
        <input
          type="text"
          {...inputProps}
          id={id}
          aria-describedby={hintId}
          value={value}
          onChange={(e) => onChange(e.target.value)}
          className={`${styles.control} ${mono ? styles.mono : ''} ${className ?? ''}`}
        />
      )}
    </Field>
  )
}
