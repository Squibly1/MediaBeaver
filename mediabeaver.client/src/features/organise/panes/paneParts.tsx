import { useState, type ReactNode } from 'react'
import { LoaderCircle, RefreshCw, Trash2, TriangleAlert, type LucideIcon } from 'lucide-react'
import { ConfirmDialog } from '../../../components/ui/ConfirmDialog'
import { IconButton } from '../../../components/ui/IconButton'
import { useOrganiseStore } from '../organiseStore'
import { useColumnHasProblems, type ProblemColumn } from './problems'
import styles from './panes.module.css'

/**
 * A row's checkbox. Its row's label names it, so clicking anywhere on the row ticks it.
 * `indeterminate` shows a dash, for a folder with only some of its files ticked.
 */
export function RowCheckbox({
  checked,
  indeterminate = false,
  disabled = false,
  onChange,
}: {
  checked: boolean
  indeterminate?: boolean
  disabled?: boolean
  onChange: (checked: boolean) => void
}) {
  return (
    <input
      type="checkbox"
      className={styles.rowCheckbox}
      checked={checked}
      disabled={disabled}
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
 * It stays when the list is empty, with its checkbox disabled; the buttons disable themselves.
 * Beside "Select all", in brackets: how many are ticked, or with none ticked, how many the list has.
 * @param itemName What the list holds (e.g. "file"), for the count; leave out while nothing is listed yet.
 * @param truncated Only the first files are listed, so the count shows "10,000+".
 */
export function SelectAllRow({
  paths,
  selected,
  onChange,
  itemName,
  truncated = false,
  children,
}: {
  paths: readonly string[]
  selected: ReadonlySet<string>
  onChange: (paths: readonly string[], selected: boolean) => void
  itemName?: string
  truncated?: boolean
  children?: ReactNode
}) {
  const selectedCount = paths.filter((path) => selected.has(path)).length
  const total = paths.length
  const count =
    selectedCount > 0
      ? `${selectedCount.toLocaleString()} selected`
      : itemName && `${total.toLocaleString()}${truncated ? '+' : ''} ${total === 1 && !truncated ? itemName : `${itemName}s`}`
  return (
    <div className={`${styles.row} ${styles.selectAll}`}>
      <label className={`${styles.selectAllLabel} ${paths.length === 0 ? styles.selectAllEmpty : ''}`}>
        <RowCheckbox
          checked={paths.length > 0 && selectedCount === paths.length}
          indeterminate={selectedCount > 0 && selectedCount < paths.length}
          disabled={paths.length === 0}
          onChange={(tick) => onChange(paths, tick)}
        />
        <span className={styles.selectAllText}>
          Select all
          {count && ` (${count})`}
        </span>
      </label>
      {children}
    </div>
  )
}

/**
 * A progress message for the "Select all" row, just left of its buttons and right-aligned. It slides in
 * from the right when it appears, so it seems to come out of the button beside it.
 */
export function RowStatus({ children }: { children: ReactNode }) {
  return (
    <span className={styles.rowStatus} role="status">
      <span className={styles.rowStatusText}>{children}</span>
    </span>
  )
}

/** A refresh lasts at least this long on screen, so a quick one still shows it happened. */
const MIN_SPIN_MS = 500

/**
 * A button for the "Select all" row that lists the column's folder again now, rather than waiting for the
 * next automatic refresh. Its icon spins while it works.
 */
export function RefreshButton({
  label,
  disabled = false,
  onRefresh,
}: {
  label: string
  /** E.g. while there's nothing listed. */
  disabled?: boolean
  onRefresh: () => Promise<void>
}) {
  const [refreshing, setRefreshing] = useState(false)

  const refresh = async () => {
    setRefreshing(true)
    try {
      await Promise.all([onRefresh(), new Promise((resolve) => window.setTimeout(resolve, MIN_SPIN_MS))])
    } finally {
      setRefreshing(false)
    }
  }

  return (
    <IconButton
      label={refreshing ? 'Refreshing…' : label}
      className={styles.rowButton}
      icon={<RefreshCw size={16} className={refreshing ? styles.spin : undefined} aria-hidden />}
      disabled={refreshing || disabled}
      onClick={() => void refresh()}
    />
  )
}

/**
 * A button for the "Select all" row that deletes the ticked files, after asking in a dialog that lists them.
 * Turns red on hover, and its icon spins while it works.
 * @param paths The ticked files.
 * @param place Where the files are, for its messages: "library" or "new library".
 * @param blockedReason Why it can't be used now (e.g. organising is under way); null if it can.
 */
export function DeleteButton({
  paths,
  deleting,
  place,
  blockedReason,
  onDelete,
}: {
  paths: ReadonlySet<string>
  deleting: boolean
  place: string
  blockedReason: string | null
  onDelete: () => void
}) {
  const [confirming, setConfirming] = useState(false)
  const count = paths.size
  const files = `${count} ${count === 1 ? 'file' : 'files'}`
  const label = deleting
    ? 'Deleting the files…'
    : (blockedReason ??
      (count === 0 ? `Tick files in the ${place} to delete them` : `Delete the ${count} ticked ${count === 1 ? 'file' : 'files'} from the ${place}`))

  return (
    <>
      <IconButton
        label={label}
        className={`${styles.rowButton} ${styles.dangerButton}`}
        icon={deleting ? <LoaderCircle size={16} className={styles.spin} aria-hidden /> : <Trash2 size={16} aria-hidden />}
        disabled={deleting || blockedReason !== null || count === 0}
        onClick={() => setConfirming(true)}
      />
      {confirming && (
        <ConfirmDialog
          title={`Delete ${files}?`}
          items={[...paths].sort()}
          confirmLabel={`Delete ${files}`}
          danger
          onCancel={() => setConfirming(false)}
          onConfirm={() => {
            setConfirming(false)
            onDelete()
          }}
        >
          {count === 1 ? 'This file is' : `These ${files} are`} deleted from the {place} permanently, not put in the
          Recycle Bin. Any folders left empty are removed too.
        </ConfirmDialog>
      )}
    </>
  )
}

/**
 * A warning button for the "Select all" row, there while the column has problems (files that couldn't be
 * identified, deleted or organised): opens the problems dialog, which lists them. Red, to draw the eye.
 */
export function ProblemsButton({ column }: { column: ProblemColumn }) {
  const hasProblems = useColumnHasProblems(column)
  const setProblemsOpen = useOrganiseStore((s) => s.setProblemsOpen)
  if (!hasProblems) return null

  return (
    <IconButton
      label="Show what went wrong"
      className={`${styles.rowButton} ${styles.warningButton}`}
      icon={<TriangleAlert size={16} aria-hidden />}
      onClick={() => setProblemsOpen(true)}
    />
  )
}
