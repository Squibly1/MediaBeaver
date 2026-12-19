import { useMemo } from 'react'
import { FolderInput, FolderTree, LoaderCircle } from 'lucide-react'
import { IconButton } from '../../../components/ui/IconButton'
import { StepHeading } from '../../../components/ui/StepHeading'
import { FolderPathField } from '../../folders/FolderPathField'
import { useOrganiseStore } from '../organiseStore'
import { FolderFileList } from './FolderFileList'
import {
  ControlRow,
  DeleteButton,
  EmptyState,
  ProblemsButton,
  RefreshButton,
  RowStatus,
  SelectAllRow,
} from './paneParts'
import { usePeriodicRefresh } from './usePeriodicRefresh'
import styles from './panes.module.css'

/* Step 3: choose the new library folder, then organise the ticked tracks into it. */

export function OrganiseHeader() {
  const newLibraryPath = useOrganiseStore((s) => s.newLibraryPath)
  const setNewLibraryPath = useOrganiseStore((s) => s.setNewLibraryPath)
  const tickedCount = useOrganiseStore((s) => s.selectedTracks.size)
  const deleting = useOrganiseStore((s) => s.deleting || s.deletingLibraryFiles)
  const organising = useOrganiseStore((s) => s.organiseStatus === 'organising')
  const organiseSelected = useOrganiseStore((s) => s.organiseSelected)

  const tracks = `${tickedCount} ticked ${tickedCount === 1 ? 'track' : 'tracks'}`
  const buttonLabel = organising
    ? 'Organising the files…'
    : deleting
      ? 'Files can be organised once deleting is finished'
      : tickedCount === 0
        ? 'Tick identified tracks in step 2 to organise them'
        : !newLibraryPath
          ? 'Choose a new library folder first'
          : `Copy the ${tracks} into the new library`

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
          disabled={organising || deleting || tickedCount === 0 || !newLibraryPath}
          onClick={() => void organiseSelected()}
        />
      </ControlRow>
    </>
  )
}

/**
 * Step 3's results: the new library's folders and files, kept up to date as files are organised into it
 * (or changed outside the app). Tick files to delete them.
 */
export function OrganiseResults() {
  const newLibraryPath = useOrganiseStore((s) => s.newLibraryPath)
  const listStatus = useOrganiseStore((s) => s.newLibraryStatus)
  const files = useOrganiseStore((s) => s.newLibraryFiles)
  const truncated = useOrganiseStore((s) => s.newLibraryTruncated)
  const listError = useOrganiseStore((s) => s.newLibraryError)
  const selectedNewFiles = useOrganiseStore((s) => s.selectedNewFiles)
  const setNewFilesSelected = useOrganiseStore((s) => s.setNewFilesSelected)
  const status = useOrganiseStore((s) => s.organiseStatus)
  const progress = useOrganiseStore((s) => s.organiseProgress)
  const deleting = useOrganiseStore((s) => s.deleting)
  const allPaths = useMemo(() => files.map((file) => file.relativePath), [files])
  const refreshNewLibrary = useOrganiseStore((s) => s.refreshNewLibrary)
  usePeriodicRefresh(newLibraryPath, refreshNewLibrary)

  const listed = Boolean(newLibraryPath) && listStatus === 'ready'
  // The "Select all" row is always there; with no files listed, its checkbox and buttons are disabled.
  const header = (
    <SelectAllRow
      paths={allPaths}
      selected={selectedNewFiles}
      onChange={setNewFilesSelected}
      itemName={listed ? 'file' : undefined}
      truncated={truncated}
    >
      {status === 'organising' ? (
        <RowStatus>
          Organising… {progress.done} of {progress.total} {progress.total === 1 ? 'file' : 'files'} done
        </RowStatus>
      ) : deleting ? (
        <RowStatus>Deleting…</RowStatus>
      ) : null}
      <ProblemsButton column="Organise files" />
      <DeleteNewLibraryFilesButton />
      <RefreshButton
        label="Refresh the new library's files"
        disabled={!listed || files.length === 0}
        onRefresh={refreshNewLibrary}
      />
    </SelectAllRow>
  )

  if (!newLibraryPath) {
    return (
      <>
        {header}
        <EmptyState icon={FolderTree} title="New library">
          Choose a new library folder, tick identified tracks in step 2, then press the organise button. The
          folders and files in your new library will appear here.
        </EmptyState>
      </>
    )
  }
  if (listStatus === 'scanning') {
    return (
      <>
        {header}
        <p className={styles.status} role="status">
          Listing files…
        </p>
      </>
    )
  }
  if (listStatus === 'error') {
    return (
      <>
        {header}
        <p className={styles.error} role="alert">
          Couldn't list the new library: {listError}
        </p>
      </>
    )
  }

  return (
    <>
      {header}
      {files.length > 0 ? (
        <FolderFileList
          files={files}
          selected={selectedNewFiles}
          onChange={setNewFilesSelected}
          label="New library files"
        />
      ) : (
        <EmptyState icon={FolderTree} title="Empty for now">
          There are no files in this folder yet. Tick identified tracks in step 2, then press the organise
          button to put them here.
        </EmptyState>
      )}
      {truncated && (
        <p className={styles.status}>Only the first {files.length.toLocaleString()} files are shown.</p>
      )}
    </>
  )
}

/** Deletes the ticked files from the new library, after asking, and any folders that leaves empty. */
function DeleteNewLibraryFilesButton() {
  const paths = useOrganiseStore((s) => s.selectedNewFiles)
  const deleting = useOrganiseStore((s) => s.deleting)
  const organising = useOrganiseStore((s) => s.organiseStatus === 'organising')
  const deleteSelected = useOrganiseStore((s) => s.deleteSelected)

  return (
    <DeleteButton
      paths={paths}
      deleting={deleting}
      place="new library"
      blockedReason={organising ? 'Files can be deleted once organising is finished' : null}
      onDelete={() => void deleteSelected()}
    />
  )
}

