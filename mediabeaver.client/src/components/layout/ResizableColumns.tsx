import { Fragment, useRef, useState, type CSSProperties, type KeyboardEvent, type PointerEvent, type ReactNode } from 'react'
import styles from './ResizableColumns.module.css'

export interface Column {
  /** Stable key for React. */
  id: string
  /** Header bar at the top of the column. It stays put while the content below scrolls. */
  header: ReactNode
  content: ReactNode
}

interface ResizableColumnsProps {
  columns: readonly Column[]
  /** Share of the width for each column, summing to 1. */
  sizes: readonly number[]
  onSizesChange: (sizes: number[]) => void
  /** Smallest share any column can be dragged down to. */
  minSize?: number
}

const KEYBOARD_STEP = 0.02

/**
 * Columns side by side, each with a fixed header bar, split by dividers that can be dragged (or
 * moved with the arrow keys) to resize the two columns either side. Double-click a divider to make
 * those two columns equal. Fills the height and width of its parent.
 *
 * All the columns' content scrolls together with one scroll bar, so rows line up across columns.
 */
export function ResizableColumns({ columns, sizes, onSizesChange, minSize = 0.15 }: ResizableColumnsProps) {
  const containerRef = useRef<HTMLDivElement>(null)
  const [draggingIndex, setDraggingIndex] = useState<number | null>(null)

  /** Moves divider `index` (between columns index and index + 1) so the left column has `newLeft` of the width. */
  const resize = (index: number, newLeft: number) => {
    const pair = sizes[index] + sizes[index + 1]
    const left = Math.min(pair - minSize, Math.max(minSize, newLeft))
    const next = [...sizes]
    next[index] = left
    next[index + 1] = pair - left
    onSizesChange(next)
  }

  const handlePointerMove = (index: number, event: PointerEvent<HTMLDivElement>) => {
    if (draggingIndex !== index) return
    const rect = containerRef.current?.getBoundingClientRect()
    if (!rect || rect.width === 0) return
    const before = sizes.slice(0, index).reduce((sum, size) => sum + size, 0)
    resize(index, (event.clientX - rect.left) / rect.width - before)
  }

  const handleKeyDown = (index: number, event: KeyboardEvent<HTMLDivElement>) => {
    const pair = sizes[index] + sizes[index + 1]
    const moves: Record<string, number> = {
      ArrowLeft: sizes[index] - KEYBOARD_STEP,
      ArrowRight: sizes[index] + KEYBOARD_STEP,
      Home: minSize,
      End: pair - minSize,
      Enter: pair / 2,
    }
    if (event.key in moves) {
      event.preventDefault()
      resize(index, moves[event.key])
    }
  }

  // Columns take the odd grid tracks (1, 3, 5…) and dividers the even ones in between.
  const template = sizes.map((size) => `minmax(0, ${size}fr)`).join(' auto ')
  const place = (index: number, row: number) =>
    ({ '--column': index * 2 + 1, '--row': row }) as CSSProperties
  const edgeClass = (index: number) =>
    [index === 0 && styles.first, index === columns.length - 1 && styles.last].filter(Boolean).join(' ')

  return (
    <div
      ref={containerRef}
      className={styles.columns}
      data-dragging={draggingIndex !== null || undefined}
      style={{ gridTemplateColumns: template }}
    >
      {columns.map((column, index) => (
        <Fragment key={column.id}>
          <div className={`${styles.header} ${edgeClass(index)}`} style={place(index, index + 1)}>
            {column.header}
          </div>
          {index < columns.length - 1 && (
            <div
              className={styles.divider}
              style={{ '--column': index * 2 + 2 } as CSSProperties}
              role="separator"
              aria-orientation="vertical"
              aria-label={`Resize columns ${index + 1} and ${index + 2}`}
              aria-valuenow={Math.round(sizes[index] * 100)}
              tabIndex={0}
              title="Drag to resize. Double-click to even out."
              onPointerDown={(event) => {
                if (event.button !== 0) return
                event.preventDefault() // stops text being selected while dragging
                event.currentTarget.setPointerCapture(event.pointerId)
                setDraggingIndex(index)
              }}
              onPointerMove={(event) => handlePointerMove(index, event)}
              onPointerUp={() => setDraggingIndex(null)}
              onPointerCancel={() => setDraggingIndex(null)}
              onDoubleClick={() => resize(index, (sizes[index] + sizes[index + 1]) / 2)}
              onKeyDown={(event) => handleKeyDown(index, event)}
            />
          )}
        </Fragment>
      ))}

      {/* One scroll area for every column, so content stays level across columns. */}
      <div className={styles.scroll} style={{ '--header-rows': columns.length } as CSSProperties}>
        {columns.map((column, index) => (
          <div key={column.id} className={`${styles.body} ${edgeClass(index)}`} style={place(index, index + 1)}>
            {column.content}
          </div>
        ))}
      </div>
    </div>
  )
}
