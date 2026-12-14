import { useId, type ReactNode } from 'react'
import styles from './form.module.css'

export interface FieldLayoutProps {
  label: string
  hint?: ReactNode
  /** Take one column of the section's grid instead of the full width. */
  half?: boolean
}

interface FieldProps extends FieldLayoutProps {
  /** Renders the control, given the ids to wire up for accessibility. */
  children: (ids: { id: string; hintId: string | undefined }) => ReactNode
}

/** Label, control and hint text, linked together for screen readers. Used by the specific field components. */
export function Field({ label, hint, half, children }: FieldProps) {
  const id = useId()
  const hintId = hint ? `${id}-hint` : undefined

  return (
    <div className={`${styles.field} ${half ? styles.half : ''}`}>
      <label htmlFor={id} className={styles.label}>
        {label}
      </label>
      {children({ id, hintId })}
      {hint && (
        <div id={hintId} className={styles.hint}>
          {hint}
        </div>
      )}
    </div>
  )
}
