import type { ReactNode } from 'react'
import type { LucideIcon } from 'lucide-react'
import styles from './panes.module.css'

/**
 * A row's checkbox. Its row's label names it, so clicking anywhere on the row ticks it.
 * `indeterminate` shows a dash, for a folder with only some of its files ticked.
 */
export function RowCheckbox({
  checked,
  indeterminate = false,
  onChange,
}: {
  checked: boolean
  indeterminate?: boolean
  onChange: (checked: boolean) => void
}) {
  return (
    <input
      type="checkbox"
      className={styles.rowCheckbox}
      checked={checked}
      // There's no indeterminate attribute; it can only be set on the element.
      ref={(input) => {
        if (input) input.indeterminate = indeterminate
      }}
      onChange={(e) => onChange(e.target.checked)}
    />
  )
}

/** A field that takes the free width, with buttons on its right. */
export function ControlRow({ children }: { children: ReactNode }) {
  return <div className={styles.controlRow}>{children}</div>
}

export function EmptyState({ icon: Icon, title, children }: { icon: LucideIcon; title: string; children: string }) {
  return (
    <div className={styles.empty}>
      <span className={styles.emptyIcon}>
        <Icon size={20} aria-hidden />
      </span>
      <p className={styles.emptyTitle}>{title}</p>
      <p className={styles.emptyText}>{children}</p>
    </div>
  )
}

/**
 * A "Select all" row for the top of a list: ticks or unticks every path in it, and shows a dash
 * when only some are ticked. Its checkbox lines up with the list's folder and album checkboxes.
 * `children` (buttons that act on the ticked rows, styled with styles.rowButton) sit at its right-hand end.
 */
export function SelectAllRow({
  paths,
  selected,
  onChange,
  children,
}: {
  paths: readonly string[]
  selected: ReadonlySet<string>
  onChange: (paths: readonly string[], selected: boolean) => void
  children?: ReactNode
}) {
  const selectedCount = paths.filter((path) => selected.has(path)).length
  return (
    <div className={`${styles.row} ${styles.selectAll}`}>
      <label className={styles.selectAllLabel}>
        <RowCheckbox
          checked={paths.length > 0 && selectedCount === paths.length}
          indeterminate={selectedCount > 0 && selectedCount < paths.length}
          onChange={(tick) => onChange(paths, tick)}
        />
        <span className={styles.selectAllText}>
          Select all
          {selectedCount > 0 && ` (${selectedCount} of ${paths.length})`}
        </span>
      </label>
      {children}
    </div>
  )
}
