import type { ReactNode } from 'react'
import { Button } from './Button'
import { Dialog } from './Dialog'
import styles from './ConfirmDialog.module.css'

/** How many of `items` are listed before the rest are summed up as "and N more". */
const MAX_LISTED = 6

interface ConfirmDialogProps {
  title: string
  /** What will happen, and anything that can't be undone. */
  children: ReactNode
  /** The things it applies to, such as file paths. Lists the first few. */
  items?: readonly string[]
  /** The confirm button's text, naming the action (e.g. "Delete 3 files"). */
  confirmLabel: string
  /** Shows the confirm button in red, for something that can't be undone. */
  danger?: boolean
  onConfirm: () => void
  /** Called on Cancel, Escape, the close button or a click outside. */
  onCancel: () => void
}

/**
 * Asks the user to confirm an action, in place of window.confirm. Open while it's rendered:
 * show it with {isOpen && <ConfirmDialog …/>}. Cancel has focus first, so pressing Enter by mistake does nothing.
 */
export function ConfirmDialog({
  title,
  children,
  items = [],
  confirmLabel,
  danger = false,
  onConfirm,
  onCancel,
}: ConfirmDialogProps) {
  const listed = items.slice(0, MAX_LISTED)
  const more = items.length - listed.length

  return (
    <Dialog
      title={title}
      size="small"
      onClose={onCancel}
      footer={
        <>
          <Button onClick={onCancel} data-autofocus>
            Cancel
          </Button>
          <Button variant={danger ? 'danger' : 'primary'} onClick={onConfirm}>
            {confirmLabel}
          </Button>
        </>
      }
    >
      <p className={styles.message}>{children}</p>
      {listed.length > 0 && (
        <ul className={styles.items}>
          {listed.map((item) => (
            <li key={item} className={styles.item} title={item}>
              {item}
            </li>
          ))}
          {more > 0 && <li className={styles.more}>and {more} more</li>}
        </ul>
      )}
    </Dialog>
  )
}
