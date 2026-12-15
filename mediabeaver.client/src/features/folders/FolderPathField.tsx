import { useState, type ReactNode } from 'react'
import { FolderOpen } from 'lucide-react'
import { TextField } from '../../components/form/TextField'
import formStyles from '../../components/form/form.module.css'
import { FolderPickerDialog } from './FolderPickerDialog'

interface FolderPathFieldProps {
  label: string
  value: string
  onChange: (value: string) => void
  hint?: ReactNode
  placeholder?: string
  half?: boolean
  /** Hide the label visually (screen readers still read it). */
  hideLabel?: boolean
}

/**
 * A read-only path box: the path is chosen with the server folder picker, opened by clicking the box,
 * its Browse button, or pressing Enter or Space while the box has focus.
 */
export function FolderPathField({ label, value, onChange, hint, placeholder, half, hideLabel }: FolderPathFieldProps) {
  const [isPicking, setIsPicking] = useState(false)

  return (
    <>
      <TextField
        label={label}
        value={value}
        onChange={onChange}
        hint={hint}
        placeholder={placeholder}
        half={half}
        hideLabel={hideLabel}
        mono
        readOnly
        spellCheck={false}
        className={formStyles.pickable}
        onClick={() => setIsPicking(true)}
        onKeyDown={(event) => {
          if (event.key === 'Enter' || event.key === ' ') {
            event.preventDefault()
            setIsPicking(true)
          }
        }}
        endAdornment={
          <button
            type="button"
            className={formStyles.iconButton}
            onClick={() => setIsPicking(true)}
            aria-label={`Browse for the ${label.toLowerCase()}`}
            title="Browse for a folder"
          >
            <FolderOpen size={18} aria-hidden />
          </button>
        }
      />
      {isPicking && (
        <FolderPickerDialog
          title={`Select the ${label.toLowerCase()}`}
          initialPath={value}
          onSelect={(path) => {
            onChange(path)
            setIsPicking(false)
          }}
          onClose={() => setIsPicking(false)}
        />
      )}
    </>
  )
}
