import { useMemo } from 'react'
import {
  File as PlainFile, // renamed so it doesn't hide the browser's File type
  FileMusic,
  Folder,
  ListMusic,
} from 'lucide-react'
import { StepHeading } from '../../../components/ui/StepHeading'
import { TruncatedText } from '../../../components/ui/TruncatedText'
import { FolderPathField } from '../../folders/FolderPathField'
import type { LibraryFile } from '../libraryApi'
import { useOrganiseStore } from '../organiseStore'
import { EmptyState, RowCheckbox, SelectAllRow } from './paneParts'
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

/** Splits the files into one group per folder. The server sorts by folder, so each folder's files arrive together. */
function groupByFolder(files: readonly LibraryFile[]) {
  const groups: { folder: string; files: LibraryFile[] }[] = []
  for (const file of files) {
    const last = groups.at(-1)
    if (last?.folder === file.folder) last.files.push(file)
    else groups.push({ folder: file.folder, files: [file] })
  }
  return groups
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
  const folders = useMemo(() => groupByFolder(files), [files])
  const allPaths = useMemo(() => files.map((file) => file.relativePath), [files])
  const identifiedTracks = useOrganiseStore((s) => s.identifiedTracks)
  const identified = useMemo(() => new Set(identifiedTracks.map((track) => track.relativePath)), [identifiedTracks])

  if (scanStatus === 'idle') {
    return (
      <EmptyState icon={ListMusic} title="Library contents">
        Choose your library path above to list the music files in it.
      </EmptyState>
    )
  }
  if (scanStatus === 'scanning') {
    return (
      <p className={styles.status} role="status">
        Listing files…
      </p>
    )
  }
  if (scanStatus === 'error') {
    return (
      <p className={styles.error} role="alert">
        Couldn't list the library: {scanError}
      </p>
    )
  }
  if (files.length === 0) {
    return (
      <EmptyState icon={ListMusic} title="No files found">
        This folder and its subfolders don't contain any files.
      </EmptyState>
    )
  }

  return (
    <>
      <SelectAllRow paths={allPaths} selected={selectedFiles} onChange={setFilesSelected} />
      <ul className={styles.rows} aria-label="Library files">
        {folders.map(({ folder, files: folderFiles }) => {
          const paths = folderFiles.map((file) => file.relativePath)
          const selectedCount = paths.filter((path) => selectedFiles.has(path)).length
          const allIdentified = paths.every((path) => identified.has(path))
          return (
            <li key={folder}>
              <label className={`${styles.row} ${allIdentified ? styles.processed : ''}`}>
                <RowCheckbox
                  checked={selectedCount === paths.length}
                  indeterminate={selectedCount > 0 && selectedCount < paths.length}
                  onChange={(selected) => setFilesSelected(paths, selected)}
                />
                <Folder size={16} className={styles.rowIcon} aria-hidden />
                <TruncatedText className={styles.rowText}>{folder}</TruncatedText>
              </label>
              <ul className={styles.rows}>
                {folderFiles.map((file) => {
                  const FileIcon = file.isMusic ? FileMusic : PlainFile
                  return (
                    <li key={file.relativePath}>
                      <label
                        className={`${styles.row} ${styles.fileRow} ${identified.has(file.relativePath) ? styles.processed : ''}`}
                      >
                        <RowCheckbox
                          checked={selectedFiles.has(file.relativePath)}
                          onChange={(selected) => setFilesSelected([file.relativePath], selected)}
                        />
                        <FileIcon
                          size={16}
                          className={`${styles.rowIcon} ${file.isMusic ? styles.musicIcon : ''}`}
                          aria-label={file.isMusic ? 'Music file' : 'Other file'}
                        />
                        <TruncatedText className={styles.rowText}>{file.name}</TruncatedText>
                      </label>
                    </li>
                  )
                })}
              </ul>
            </li>
          )
        })}
      </ul>
      {truncated && (
        <p className={styles.status}>Only the first {files.length.toLocaleString()} files are shown.</p>
      )}
    </>
  )
}
