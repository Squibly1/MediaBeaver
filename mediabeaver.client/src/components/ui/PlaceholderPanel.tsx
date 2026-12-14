import type { LucideIcon } from 'lucide-react'
import type { ReactNode } from 'react'
import styles from './PlaceholderPanel.module.css'

interface PlaceholderPanelProps {
  icon: LucideIcon
  title: string
  children: ReactNode
}

/** A rounded card marking where a feature will go. Swap it for the real content as each feature is built. */
export function PlaceholderPanel({ icon: Icon, title, children }: PlaceholderPanelProps) {
  return (
    <section className={styles.panel}>
      <div className={styles.iconWrap}>
        <Icon size={22} strokeWidth={1.75} aria-hidden="true" />
      </div>
      <h2 className={styles.title}>{title}</h2>
      <div className={styles.body}>{children}</div>
    </section>
  )
}
