import type { ButtonHTMLAttributes, ReactNode } from 'react'
import styles from './IconButton.module.css'

interface IconButtonProps extends Omit<ButtonHTMLAttributes<HTMLButtonElement>, 'children'> {
  /** Read out by screen readers and shown as a tooltip, since the button has no text. */
  label: string
  icon: ReactNode
  variant?: 'primary' | 'secondary'
}

/** A square button showing only an icon, the same height as a text box so they sit side by side. */
export function IconButton({ label, icon, variant = 'secondary', type = 'button', className, ...props }: IconButtonProps) {
  return (
    <button
      type={type}
      aria-label={label}
      title={label}
      className={`${styles.button} ${styles[variant]} ${className ?? ''}`}
      {...props}
    >
      {icon}
    </button>
  )
}
