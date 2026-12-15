import { useRef, useState, type KeyboardEvent, type PointerEvent, type ReactNode } from 'react'
import styles from './SplitPane.module.css'

interface SplitPaneProps {
  /** Header bar above the left pane. It stays put while the pane below scrolls. */
  startHeader: ReactNode
  startContent: ReactNode
  /** Header bar above the right pane. */
  endHeader: ReactNode
  endContent: ReactNode
  /** Share of the width given to the left pane, from 0 to 1. */
  ratio: number
  onRatioChange: (ratio: number) => void
  minRatio?: number
  maxRatio?: number
  /** Accessible name for the divider, e.g. "Resize panes". */
  dividerLabel?: string
}

const KEYBOARD_STEP = 0.02
const DEFAULT_RATIO = 0.5

/**
 * Two side-by-side panes, each with a fixed header bar, split by a divider
 * that can be dragged (or moved with the arrow keys) to resize them. Double-click the divider to
 * reset it to the middle. Fills the height and width of its parent.
 *
 * The two bodies scroll together with one scroll bar, so rows on the left line up with rows on the right.
 */
export function SplitPane({
  startHeader,
  startContent,
  endHeader,
  endContent,
  ratio,
  onRatioChange,
  minRatio = 0.2,
  maxRatio = 0.8,
  dividerLabel = 'Resize panes',
}: SplitPaneProps) {
  const containerRef = useRef<HTMLDivElement>(null)
  const [isDragging, setIsDragging] = useState(false)

  const clamp = (value: number) => Math.min(maxRatio, Math.max(minRatio, value))

  const ratioAt = (clientX: number) => {
    const rect = containerRef.current?.getBoundingClientRect()
    return rect && rect.width > 0 ? clamp((clientX - rect.left) / rect.width) : ratio
  }

  const handlePointerDown = (event: PointerEvent<HTMLDivElement>) => {
    if (event.button !== 0) return
    event.preventDefault() // stops text being selected while dragging
    event.currentTarget.setPointerCapture(event.pointerId)
    setIsDragging(true)
  }

  const handlePointerMove = (event: PointerEvent<HTMLDivElement>) => {
    if (isDragging) onRatioChange(ratioAt(event.clientX))
  }

  const stopDragging = (event: PointerEvent<HTMLDivElement>) => {
    if (event.currentTarget.hasPointerCapture(event.pointerId)) {
      event.currentTarget.releasePointerCapture(event.pointerId)
    }
    setIsDragging(false)
  }

  const handleKeyDown = (event: KeyboardEvent<HTMLDivElement>) => {
    const moves: Record<string, number> = {
      ArrowLeft: clamp(ratio - KEYBOARD_STEP),
      ArrowRight: clamp(ratio + KEYBOARD_STEP),
      Home: minRatio,
      End: maxRatio,
      Enter: DEFAULT_RATIO,
    }
    if (event.key in moves) {
      event.preventDefault()
      onRatioChange(moves[event.key])
    }
  }

  const percent = Math.round(ratio * 100)

  return (
    <div
      ref={containerRef}
      className={styles.split}
      data-dragging={isDragging || undefined}
      style={{ gridTemplateColumns: `minmax(0, ${ratio}fr) auto minmax(0, ${1 - ratio}fr)` }}
    >
      <div className={`${styles.header} ${styles.start}`}>{startHeader}</div>
      <div
        className={styles.divider}
        role="separator"
        aria-orientation="vertical"
        aria-label={dividerLabel}
        aria-valuenow={percent}
        aria-valuemin={Math.round(minRatio * 100)}
        aria-valuemax={Math.round(maxRatio * 100)}
        tabIndex={0}
        title="Drag to resize. Double-click to reset."
        onPointerDown={handlePointerDown}
        onPointerMove={handlePointerMove}
        onPointerUp={stopDragging}
        onPointerCancel={stopDragging}
        onDoubleClick={() => onRatioChange(DEFAULT_RATIO)}
        onKeyDown={handleKeyDown}
      />
      <div className={`${styles.header} ${styles.end}`}>{endHeader}</div>
      {/* One scroll area for both panes, so content on the left stays level with content on the right. */}
      <div className={styles.scroll}>
        <div className={`${styles.body} ${styles.start}`}>{startContent}</div>
        <div className={`${styles.body} ${styles.end}`}>{endContent}</div>
      </div>
    </div>
  )
}
