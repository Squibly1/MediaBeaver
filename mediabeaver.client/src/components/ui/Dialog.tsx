import { useEffect, useId, useRef, type ReactNode } from 'react'
import { X } from 'lucide-react'
import styles from './Dialog.module.css'

interface DialogProps {
  title: string
  /** Called when the user presses Escape, clicks outside, or clicks the close button. */
  onClose: () => void
  children: ReactNode
  /** Buttons along the bottom. */
  footer?: ReactNode
  /** small suits a short message, such as a confirmation. */
  size?: 'default' | 'small'
}

/**
 * A modal dialog, open while it's rendered: show it with {isOpen && <Dialog …/>}. Built on the
 * browser's <dialog>, which keeps keyboard focus inside it and makes the page behind inert.
 * Mark the control that should get focus first with data-autofocus.
 */
export function Dialog({ title, onClose, children, footer, size = 'default' }: DialogProps) {
  const ref = useRef<HTMLDialogElement>(null)
  const titleId = useId()

  useEffect(() => {
    const dialog = ref.current
    dialog?.showModal()
    // Start on the element marked data-autofocus, if any (the browser would otherwise pick the close button).
    dialog?.querySelector<HTMLElement>('[data-autofocus]')?.focus()
    return () => dialog?.close()
  }, [])

  return (
    <dialog
      ref={ref}
      className={`${styles.dialog} ${size === 'small' ? styles.small : ''}`}
      aria-labelledby={titleId}
      onCancel={(event) => {
        event.preventDefault() // Escape: let the parent decide, by unmounting
        onClose()
      }}
      // The dialog's own box only shows as the backdrop around the panel, so a click on it is a click outside
      onClick={(event) => event.target === event.currentTarget && onClose()}
    >
      <div className={styles.panel}>
        <header className={styles.header}>
          <h2 id={titleId} className={styles.title}>
            {title}
          </h2>
          <button type="button" className={styles.close} onClick={onClose} aria-label="Close">
            <X size={18} aria-hidden />
          </button>
        </header>
        <div className={styles.body}>{children}</div>
        {footer && <footer className={styles.footer}>{footer}</footer>}
      </div>
    </dialog>
  )
}
