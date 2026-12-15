import { useCallback, useEffect, useRef, useState, type FormEvent } from 'react'
import { ArrowUp, Folder, FolderHeart, HardDrive, Monitor, type LucideIcon } from 'lucide-react'
import { Button } from '../../components/ui/Button'
import { Dialog } from '../../components/ui/Dialog'
import formStyles from '../../components/form/form.module.css'
import { ApiError } from '../../lib/apiClient'
import { fetchFolders, type FolderKind, type FolderListing } from './foldersApi'
import styles from './FolderPickerDialog.module.css'

interface FolderPickerDialogProps {
  title: string
  /** Where to start browsing. Blank, or a folder that doesn't exist, starts at the top level. */
  initialPath: string
  onSelect: (path: string) => void
  onClose: () => void
}

const kindIcons: Record<FolderKind, LucideIcon> = {
  Drive: HardDrive,
  Place: FolderHeart,
  Folder: Folder,
}

const errorMessage = (error: unknown) =>
  error instanceof ApiError || error instanceof Error ? error.message : 'Something went wrong'

/**
 * Browses folders on the server (a web page can't see real paths on the server's disk any other way).
 * Click a folder to open it, then choose "Select this folder".
 */
export function FolderPickerDialog({ title, initialPath, onSelect, onClose }: FolderPickerDialogProps) {
  const [listing, setListing] = useState<FolderListing | null>(null)
  const [isLoading, setIsLoading] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const [pathInput, setPathInput] = useState(initialPath)
  // Only the latest request may update the dialog, so fast clicking can't show an older folder.
  const latestRequest = useRef(0)

  /** Fetches a folder and shows it. All state changes happen after the request, once it's known to be the latest. */
  const load = useCallback(async (path: string, fallBackToTop: boolean) => {
    const request = ++latestRequest.current
    try {
      const result = await fetchFolders(path.trim()).catch((err: unknown) => {
        if (fallBackToTop) return fetchFolders('')
        throw err
      })
      if (request !== latestRequest.current) return
      setListing(result)
      setPathInput(result.path ?? '')
      setError(null)
    } catch (err) {
      if (request !== latestRequest.current) return
      setError(errorMessage(err))
    } finally {
      if (request === latestRequest.current) setIsLoading(false)
    }
  }, [])

  const browse = (path: string) => {
    setIsLoading(true)
    void load(path, false)
  }

  useEffect(() => {
    // load() only sets state after its request finishes (isLoading already starts true), so this
    // doesn't cause the extra render the rule guards against.
    // oxlint-disable-next-line react/set-state-in-effect
    void load(initialPath, true)
  }, [load, initialPath])

  const handleGo = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault()
    browse(pathInput)
  }

  const currentPath = listing?.path ?? null
  const isTopLevel = listing !== null && currentPath === null

  return (
    <Dialog
      title={title}
      onClose={onClose}
      footer={
        <>
          <span className={`${styles.selection} ${currentPath ? styles.selectionPath : ''}`} title={currentPath ?? undefined}>
            {currentPath ?? 'Open a folder to select it.'}
          </span>
          <Button onClick={onClose}>Cancel</Button>
          <Button variant="primary" disabled={!currentPath || isLoading} onClick={() => currentPath && onSelect(currentPath)}>
            Select this folder
          </Button>
        </>
      }
    >
      <div className={styles.toolbar}>
        <button
          type="button"
          className={styles.toolButton}
          onClick={() => browse(listing?.parent ?? '')}
          disabled={isTopLevel || listing === null}
          aria-label="Up one folder"
          title="Up one folder"
        >
          <ArrowUp size={18} aria-hidden />
        </button>
        <button
          type="button"
          className={styles.toolButton}
          onClick={() => browse('')}
          disabled={isTopLevel}
          aria-label="Drives and common folders"
          title="Drives and common folders"
        >
          <Monitor size={18} aria-hidden />
        </button>
        <form className={styles.pathForm} onSubmit={handleGo}>
          <input
            className={`${formStyles.control} ${formStyles.mono}`}
            value={pathInput}
            onChange={(event) => setPathInput(event.target.value)}
            placeholder="Type a path and press Enter"
            aria-label="Folder path"
            data-autofocus
            spellCheck={false}
          />
        </form>
      </div>

      {error && (
        <p className={styles.error} role="alert">
          {error}
        </p>
      )}

      <div className={styles.list} aria-busy={isLoading}>
        {listing === null ? (
          isLoading && <p className={styles.empty}>Loading folders…</p>
        ) : listing.folders.length === 0 ? (
          <p className={styles.empty}>This folder has no subfolders.</p>
        ) : (
          <ul className={styles.items}>
            {listing.folders.map((folder) => {
              const Icon = kindIcons[folder.kind]
              return (
                <li key={folder.path}>
                  <button
                    type="button"
                    className={styles.item}
                    onClick={() => browse(folder.path)}
                    title={folder.path}
                  >
                    <Icon size={18} className={styles.itemIcon} data-kind={folder.kind} aria-hidden />
                    <span className={styles.itemName}>{folder.name}</span>
                  </button>
                </li>
              )
            })}
          </ul>
        )}
      </div>
    </Dialog>
  )
}
