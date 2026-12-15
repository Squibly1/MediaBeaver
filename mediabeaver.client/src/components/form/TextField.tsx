import type { InputHTMLAttributes, ReactNode } from 'react'
import { Field, type FieldLayoutProps } from './Field'
import styles from './form.module.css'

type InputProps = Omit<InputHTMLAttributes<HTMLInputElement>, 'id' | 'value' | 'onChange' | 'children'>

interface TextFieldProps extends FieldLayoutProps, InputProps {
  value: string
  onChange: (value: string) => void
  /** Use a fixed-width font, for paths and patterns. */
  mono?: boolean
  /** Shown inside the right edge of the input, e.g. an icon button. */
  endAdornment?: ReactNode
}

export function TextField({
  label,
  hint,
  half,
  hideLabel,
  value,
  onChange,
  mono,
  endAdornment,
  className,
  onBlur,
  ...inputProps
}: TextFieldProps) {
  return (
    <Field label={label} hint={hint} half={half} hideLabel={hideLabel}>
      {({ id, hintId, touchedProps }) => {
        const input = (
          <input
            type="text"
            {...inputProps}
            id={id}
            data-touched={touchedProps['data-touched']}
            onBlur={(e) => {
              touchedProps.onBlur()
              onBlur?.(e)
            }}
            aria-describedby={hintId}
            value={value}
            onChange={(e) => onChange(e.target.value)}
            className={`${styles.control} ${mono ? styles.mono : ''} ${endAdornment ? styles.withAdornment : ''} ${className ?? ''}`}
          />
        )

        if (!endAdornment) return input

        return (
          <div className={styles.inputWrap}>
            {input}
            <div className={styles.adornment}>{endAdornment}</div>
          </div>
        )
      }}
    </Field>
  )
}
