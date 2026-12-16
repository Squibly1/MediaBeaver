import type { MouseEvent } from 'react'
import styles from './TruncatedText.module.css'

interface TruncatedTextProps {
  children: string
  className?: string
}

/**
 * One line of text that never wraps. If it doesn't fit, it's cut off with "…" and the full text
 * shows as a tooltip on hover (only when it's actually cut off).
 */
export function TruncatedText({ children, className }: TruncatedTextProps) {
  const showTooltipIfCut = (event: MouseEvent<HTMLSpanElement>) => {
    const element = event.currentTarget
    element.title = element.scrollWidth > element.clientWidth ? children : ''
  }

  return (
    <span className={`${styles.text} ${className ?? ''}`} onMouseEnter={showTooltipIfCut}>
      {children}
    </span>
  )
}
