import { useMemo } from 'react'
import { ListMusic } from 'lucide-react'
import { StepHeading } from '../../../components/ui/StepHeading'
import { FolderPathField } from '../../folders/FolderPathField'
import { useOrganiseStore } from '../organiseStore'
import { FolderFileList } from './FolderFileList'
import { DeleteButton, EmptyState, ProblemsButton, RefreshButton, RowStatus, SelectAllRow } from './paneParts'
import { usePeriodicRefresh } from './usePeriodicRefresh'
import styles from './panes.module.css'

/* Step 1: choose the library folder, then tick the files to work on. */

export function LibraryHeader() {
  const libraryPath = useOrganiseStore((s) => s.libraryPath)
  const setLibraryPath = useOrganiseStore((s) => s.setLibraryPath)

  return (
    <>
      <StepHeading step={1} title="List library contents" />
      <FolderPathField
        label="Library path"
        hideLabel
        value={libraryPath}
        onChange={setLibraryPath}
        placeholder="C:\My\Library\path"
      />
    </>
  )
}

/**
 * Step 1's results: a row for each folder, with the files in it indented below. Bold, as the
 * files are at this step now; greyed out once identified, as they've moved on to step 2. Tick
 * files, or a whole folder, to choose which to work on. Identified files can be ticked again.
 */
export function LibraryFileList() {
  const scanStatus = useOrganiseStore((s) => s.scanStatus)
  const files = useOrganiseStore((s) => s.libraryFiles)
  const truncated = useOrganiseStore((s) => s.libraryTruncated)
  const scanError = useOrganiseStore((s) => s.scanError)
  const selectedFiles = useOrganiseStore((s) => s.selectedFiles)
  const setFilesSelected = useOrganiseStore((s) => s.setFilesSelected)
  const libraryPath = useOrganiseStore((s) => s.libraryPath)
  const refreshLibrary = useOrganiseStore((s) => s.refreshLibrary)
  const deleting = useOrganiseStore((s) => s.deletingLibraryFiles)
  const organising = useOrganiseStore((s) => s.organiseStatus === 'organising')
  const deleteLibrarySelected = useOrganiseStore((s) => s.deleteLibrarySelected)
  const allPaths = useMemo(() => files.map((file) => file.relativePath), [files])
  const identifiedTracks = useOrganiseStore((s) => s.identifiedTracks)
  const identified = useMemo(() => new Set(identifiedTracks.map((track) => track.relativePath)), [identifiedTracks])
  usePeriodicRefresh(scanStatus === 'ready' ? libraryPath : '', refreshLibrary)

  // The "Select all" row is always there; with no files listed, its checkbox and buttons are disabled.
  const header = (
    <SelectAllRow
      paths={allPaths}
      selected={selectedFiles}
      onChange={setFilesSelected}
      itemName={scanStatus === 'ready' ? 'file' : undefined}
      truncated={truncated}
    >
      {deleting && <RowStatus>Deleting…</RowStatus>}
      <ProblemsButton column="List library contents" />
      <DeleteButton
        paths={selectedFiles}
        deleting={deleting}
        place="library"
        blockedReason={organising ? 'Files can be deleted once organising is finished' : null}
        onDelete={() => void deleteLibrarySelected()}
      />
      <RefreshButton
        label="Refresh the library's files"
        disabled={scanStatus !== 'ready' || files.length === 0}
        onRefresh={refreshLibrary}
      />
    </SelectAllRow>
  )

  if (scanStatus === 'idle') {
    return (
      <>
        {header}
        <EmptyState icon={ListMusic} title="Library contents">
          Choose your library path above to list the music files in it.
        </EmptyState>
      </>
    )
  }
  if (scanStatus === 'scanning') {
    return (
      <>
        {header}
        <p className={styles.status} role="status">
          Listing files…
        </p>
      </>
    )
  }
  if (scanStatus === 'error') {
    return (
      <>
        {header}
        <p className={styles.error} role="alert">
          Couldn't list the library: {scanError}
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
          selected={selectedFiles}
          onChange={setFilesSelected}
          isGreyedOut={(path) => identified.has(path)}
          label="Library files"
        />
      ) : (
        <EmptyState icon={ListMusic} title="No files found">
          This folder and its subfolders don't contain any files.
        </EmptyState>
      )}
      {truncated && (
        <p className={styles.status}>Only the first {files.length.toLocaleString()} files are shown.</p>
      )}
    </>
  )
}
