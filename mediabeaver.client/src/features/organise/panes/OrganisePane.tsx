import { useMemo } from 'react'
import { FileMusic, Folder, FolderInput, FolderTree, LoaderCircle } from 'lucide-react'
import { IconButton } from '../../../components/ui/IconButton'
import { StepHeading } from '../../../components/ui/StepHeading'
import { TruncatedText } from '../../../components/ui/TruncatedText'
import { FolderPathField } from '../../folders/FolderPathField'
import { useSettingsStore } from '../../settings/settingsStore'
import type { OrganisedFile } from '../organiseApi'
import { useOrganiseStore } from '../organiseStore'
import { ControlRow, EmptyState } from './paneParts'
import styles from './panes.module.css'

/* Step 3: choose the new library folder, then organise the ticked tracks into it. */

export function OrganiseHeader() {
  const newLibraryPath = useOrganiseStore((s) => s.newLibraryPath)
  const setNewLibraryPath = useOrganiseStore((s) => s.setNewLibraryPath)
  const tickedCount = useOrganiseStore((s) => s.selectedTracks.size)
  const organising = useOrganiseStore((s) => s.organiseStatus === 'organising')
  const organiseSelected = useOrganiseStore((s) => s.organiseSelected)
  // Settings are loaded by step 2's header. Until they arrive, assume the default: copy.
  const copyFiles = useSettingsStore((s) => s.saved?.fileSystem.copyFiles ?? true)

  const tracks = `${tickedCount} ticked ${tickedCount === 1 ? 'track' : 'tracks'}`
  const buttonLabel = organising
    ? 'Organising the files…'
    : tickedCount === 0
      ? 'Tick identified tracks in step 2 to organise them'
      : !newLibraryPath
        ? 'Choose a new library folder first'
        : `${copyFiles ? 'Copy' : 'Move'} the ${tracks} into the new library`

  return (
    <>
      <StepHeading step={3} title="Organise files" />
      <ControlRow>
        <FolderPathField
          label="New library path"
          hideLabel
          value={newLibraryPath}
          onChange={setNewLibraryPath}
          placeholder="C:\My\NewLibrary\path"
        />
        <IconButton
          label={buttonLabel}
          icon={
            organising ? (
              <LoaderCircle size={18} className={styles.spin} aria-hidden />
            ) : (
              <FolderInput size={18} aria-hidden />
            )
          }
          disabled={organising || tickedCount === 0 || !newLibraryPath}
          onClick={() => void organiseSelected()}
        />
      </ControlRow>
    </>
  )
}

/** The folder part of a path in the new library, as the library list shows folders: \AC_DC\Back in Black. */
function folderOf(path: string) {
  const end = path.lastIndexOf('\\')
  return '\\' + (end < 0 ? '' : path.slice(0, end))
}

const nameOf = (path: string) => path.slice(path.lastIndexOf('\\') + 1)

/** One group per folder in the new library, in folder order, each with its files in name order. */
function groupByNewFolder(files: readonly OrganisedFile[]) {
  const folders = new Map<string, string[]>()
  for (const file of files) {
    if (!file.newRelativePath) continue
    const folder = folderOf(file.newRelativePath)
    const names = folders.get(folder)
    if (names) names.push(nameOf(file.newRelativePath))
    else folders.set(folder, [nameOf(file.newRelativePath)])
  }
  const compare = (a: string, b: string) => a.localeCompare(b, undefined, { sensitivity: 'base' })
  return [...folders]
    .sort(([a], [b]) => compare(a, b))
    .map(([folder, names]) => ({ folder, names: names.sort(compare) }))
}

/** Step 3's results: the new library's folders, with the files put into each indented below. */
export function OrganiseResults() {
  const status = useOrganiseStore((s) => s.organiseStatus)
  const progress = useOrganiseStore((s) => s.organiseProgress)
  const organised = useOrganiseStore((s) => s.organisedFiles)
  const errors = useOrganiseStore((s) => s.organiseErrors)
  const failure = useOrganiseStore((s) => s.organiseFailure)
  const folders = useMemo(() => groupByNewFolder(organised), [organised])

  if (status === 'idle') {
    return (
      <EmptyState icon={FolderTree} title="New library">
        Choose a new library folder, tick identified tracks in step 2, then press the organise button. The
        folders and files in your new library will appear here.
      </EmptyState>
    )
  }

  return (
    <>
      {status === 'organising' && (
        <p className={styles.status} role="status">
          Organising… {progress.done} of {progress.total} {progress.total === 1 ? 'file' : 'files'} done
        </p>
      )}
      {folders.length > 0 && (
        <ul className={styles.rows} aria-label="New library">
          {folders.map(({ folder, names }) => (
            <li key={folder}>
              <div className={styles.row}>
                <Folder size={16} className={styles.rowIcon} aria-hidden />
                <TruncatedText className={styles.rowText}>{folder}</TruncatedText>
              </div>
              <ul className={styles.rows}>
                {names.map((name) => (
                  <li key={name} className={`${styles.row} ${styles.fileRow}`}>
                    <FileMusic size={16} className={`${styles.rowIcon} ${styles.musicIcon}`} aria-hidden />
                    <TruncatedText className={styles.rowText}>{name}</TruncatedText>
                  </li>
                ))}
              </ul>
            </li>
          ))}
        </ul>
      )}
      {errors.map((file) => (
        <p key={file.relativePath} className={styles.error} role="alert">
          Couldn't organise {nameOf(file.relativePath)}: {file.error}
        </p>
      ))}
      {failure && (
        <p className={styles.error} role="alert">
          Organising stopped: {failure}
        </p>
      )}
    </>
  )
}
