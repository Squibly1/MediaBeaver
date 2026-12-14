import { useId, type ReactNode } from 'react'
import styles from './form.module.css'

interface FormSectionProps {
  title: string
  description?: string
  children: ReactNode
}

/** A titled group of related fields, laid out on a two-column grid. */
export function FormSection({ title, description, children }: FormSectionProps) {
  const titleId = useId()

  return (
    <section className={styles.section} aria-labelledby={titleId}>
      <header className={styles.sectionHeader}>
        <h2 id={titleId} className={styles.sectionTitle}>
          {title}
        </h2>
        {description && <p className={styles.sectionDescription}>{description}</p>}
      </header>
      <div className={styles.sectionBody}>{children}</div>
    </section>
  )
}
