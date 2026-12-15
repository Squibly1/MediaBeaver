import { useId, useState, type ReactNode } from 'react'
import styles from './form.module.css'

export interface FieldLayoutProps {
  label: string
  hint?: ReactNode
  /** Take one column of the section's grid instead of the full width. */
  half?: boolean
  /** Hide the label visually (it's still read out by screen readers). For compact layouts like header bars. */
  hideLabel?: boolean
}

/** Props every control spreads on: once the user leaves the field it is marked touched, so errors show. */
export interface TouchedProps {
  onBlur: () => void
  'data-touched': true | undefined
}

interface FieldProps extends FieldLayoutProps {
  /** Renders the control, given the ids to wire up for accessibility and the touched-tracking props. */
  children: (control: { id: string; hintId: string | undefined; touchedProps: TouchedProps }) => ReactNode
}

/** Label, control and hint text, linked together for screen readers. Used by the specific field components. */
export function Field({ label, hint, half, hideLabel, children }: FieldProps) {
  const id = useId()
  const hintId = hint ? `${id}-hint` : undefined
  const [touched, setTouched] = useState(false)
  const touchedProps: TouchedProps = { onBlur: () => setTouched(true), 'data-touched': touched || undefined }

  return (
    <div className={`${styles.field} ${half ? styles.half : ''}`}>
      <label htmlFor={id} className={hideLabel ? styles.visuallyHidden : styles.label}>
        {label}
      </label>
      {children({ id, hintId, touchedProps })}
      {hint && (
        <div id={hintId} className={styles.hint}>
          {hint}
        </div>
      )}
    </div>
  )
}
