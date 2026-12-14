import styles from './PageHeader.module.css'

interface PageHeaderProps {
  title: string
  description?: string
}

/** Heading at the top of every page. It also sets the browser tab title (React 19 hoists <title> into <head>). */
export function PageHeader({ title, description }: PageHeaderProps) {
  return (
    <header className={styles.header}>
      <title>{`${title} · Media Beaver`}</title>
      <h1 className={styles.title}>{title}</h1>
      {description && <p className={styles.description}>{description}</p>}
    </header>
  )
}
