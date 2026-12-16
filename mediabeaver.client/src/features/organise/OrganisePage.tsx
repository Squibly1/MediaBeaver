import { useEffect, useMemo, type ReactNode } from 'react'
import {
  DiscAlbum,
  File as PlainFile, // renamed so it doesn't hide the browser's File type
  FileMusic,
  Folder,
  FolderInput,
  FolderTree,
  ListMusic,
  LoaderCircle,
  Music,
  Search,
  Sparkles,
  type LucideIcon,
} from 'lucide-react'
import { SelectField } from '../../components/form/SelectField'
import { ResizableColumns, type Column } from '../../components/layout/ResizableColumns'
import { IconButton } from '../../components/ui/IconButton'
import { PageHeader } from '../../components/ui/PageHeader'
import { StepHeading } from '../../components/ui/StepHeading'
import { TruncatedText } from '../../components/ui/TruncatedText'
import { FolderPathField } from '../folders/FolderPathField'
import { modelOptions } from '../settings/settingsOptions'
import { useSettingsStore } from '../settings/settingsStore'
import type { IdentifiedTrack } from './identifyApi'
import type { LibraryFile } from './libraryApi'
import { useOrganiseStore } from './organiseStore'
import styles from './OrganisePage.module.css'

/**
 * The organise workflow, one column per step: 1) list the library's files, 2) identify them with
 * the LLM, 3) move the chosen files into the new library's folder structure.
 *
 * Fills the visible height: the heading and the header bars stay put, and the columns' content
 * scrolls below them.
 */
export function OrganisePage() {
  const columnSizes = useOrganiseStore((s) => s.columnSizes)
  const setColumnSizes = useOrganiseStore((s) => s.setColumnSizes)

  const columns: Column[] = [
    {
      id: 'library',
      header: <LibraryHeader />,
      content: <LibraryFileList />,
    },
    {
      id: 'identify',
      header: <IdentifyHeader />,
      content: <IdentifyResults />,
    },
    {
      id: 'move',
      header: <MoveHeader />,
      content: (
        <EmptyState icon={FolderTree} title="New library">
          The folders and files in your new library will appear here once they've been moved.
        </EmptyState>
      ),
    },
  ]

  return (
    <div className={styles.page}>
      <div className={styles.intro}>
        <PageHeader title="Organise" description="Identify and tag your music files." />
      </div>
      <ResizableColumns columns={columns} sizes={columnSizes} onSizesChange={setColumnSizes} />
    </div>
  )
}

function LibraryHeader() {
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
 * A row's checkbox. Its row's label names it, so clicking anywhere on the row ticks it.
 * `indeterminate` shows a dash, for a folder with only some of its files ticked.
 */
function RowCheckbox({
  checked,
  indeterminate = false,
  onChange,
}: {
  checked: boolean
  indeterminate?: boolean
  onChange: (checked: boolean) => void
}) {
  return (
    <input
      type="checkbox"
      className={styles.rowCheckbox}
      checked={checked}
      // There's no indeterminate attribute; it can only be set on the element.
      ref={(input) => {
        if (input) input.indeterminate = indeterminate
      }}
      onChange={(e) => onChange(e.target.checked)}
    />
  )
}

/**
 * Step 1's results: a row for each folder, with the files in it indented below. Bold, as the
 * files are at this step now. Tick files, or a whole folder, to choose which to work on.
 */
function LibraryFileList() {
  const scanStatus = useOrganiseStore((s) => s.scanStatus)
  const files = useOrganiseStore((s) => s.libraryFiles)
  const truncated = useOrganiseStore((s) => s.libraryTruncated)
  const scanError = useOrganiseStore((s) => s.scanError)
  const selectedFiles = useOrganiseStore((s) => s.selectedFiles)
  const setFilesSelected = useOrganiseStore((s) => s.setFilesSelected)
  const folders = useMemo(() => groupByFolder(files), [files])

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
      <ul className={styles.rows} aria-label="Library files">
        {folders.map(({ folder, files: folderFiles }) => {
          const paths = folderFiles.map((file) => file.relativePath)
          const selectedCount = paths.filter((path) => selectedFiles.has(path)).length
          return (
            <li key={folder}>
              <label className={styles.row}>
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
                      <label className={`${styles.row} ${styles.fileRow}`}>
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

/** The model starts as the one chosen in Settings, until it's changed here. */
function IdentifyHeader() {
  const model = useOrganiseStore((s) => s.model)
  const setModel = useOrganiseStore((s) => s.setModel)
  const loadSettings = useSettingsStore((s) => s.load)
  const settingsModel = useSettingsStore((s) => s.saved?.connection.model)
  const selectedCount = useOrganiseStore((s) => s.selectedFiles.size)
  const identifying = useOrganiseStore((s) => s.identifyStatus === 'identifying')
  const identifySelected = useOrganiseStore((s) => s.identifySelected)

  useEffect(() => {
    void loadSettings()
  }, [loadSettings])

  const buttonLabel = identifying
    ? 'Identifying the files…'
    : selectedCount === 0
      ? 'Tick files in step 1 to identify them'
      : `Identify the ${selectedCount} ticked ${selectedCount === 1 ? 'file' : 'files'}`

  return (
    <>
      <StepHeading step={2} title="Identify files" />
      <ControlRow>
        <SelectField
          label="Model"
          hideLabel
          value={model ?? settingsModel ?? modelOptions[0].value}
          options={modelOptions}
          onChange={setModel}
        />
        <IconButton
          label={buttonLabel}
          icon={
            identifying ? (
              <LoaderCircle size={18} className={styles.spin} aria-hidden />
            ) : (
              <Search size={18} aria-hidden />
            )
          }
          disabled={identifying || selectedCount === 0}
          onClick={() => void identifySelected()}
        />
      </ControlRow>
    </>
  )
}

interface AlbumGroup {
  key: string
  band: string
  album: string
  year: string
  tracks: IdentifiedTrack[]
}

/** The year from a year or a full date ("1980-07-25" gives 1980), or the value as it is. */
const yearOf = (value: string) => value.match(/\d{4}/)?.[0] ?? value.trim()

/** "01" and "1/10" both give 1; anything else is shown as it is. */
function trackNumberOf(value: string) {
  const number = Number.parseInt(value, 10)
  return Number.isNaN(number) ? value.trim() : String(number)
}

/** One group per band, album and year, in the order they first appear, each with its tracks in track order. */
function groupByAlbum(tracks: readonly IdentifiedTrack[]) {
  const groups = new Map<string, AlbumGroup>()
  for (const track of tracks) {
    const band = track.albumArtist.trim() || track.artist.trim() || 'Unknown artist'
    const album = track.album.trim() || 'Unknown album'
    const year = yearOf(track.year)
    const key = [band, album, year].join('\u0000').toLowerCase()
    const group = groups.get(key)
    if (group) group.tracks.push(track)
    else groups.set(key, { key, band, album, year, tracks: [track] })
  }

  const order = (track: IdentifiedTrack) => Number.parseInt(track.trackNumber, 10) || Number.MAX_SAFE_INTEGER
  for (const group of groups.values()) {
    group.tracks.sort((a, b) => order(a) - order(b) || a.title.localeCompare(b.title))
  }
  return [...groups.values()]
}

/** .95 style, as in the design; a perfect score shows as 1.00. */
const formatConfidence = (confidence: number) =>
  confidence >= 1 ? '1.00' : confidence.toFixed(2).replace(/^0/, '')

/** Red at 0, through amber, to green at 1. Dark enough to read on the light background. */
const confidenceColour = (confidence: number) => `hsl(${Math.round(confidence * 120)} 70% 36%)`

/** Step 2's results: an album row for each band, album and year, with its tracks indented below. */
function IdentifyResults() {
  const status = useOrganiseStore((s) => s.identifyStatus)
  const progress = useOrganiseStore((s) => s.identifyProgress)
  const tracks = useOrganiseStore((s) => s.identifiedTracks)
  const unidentified = useOrganiseStore((s) => s.unidentifiedFiles)
  const errors = useOrganiseStore((s) => s.identifyErrors)
  const albums = useMemo(() => groupByAlbum(tracks), [tracks])

  if (status === 'idle') {
    return (
      <EmptyState icon={Sparkles} title="Media info">
        Tick files in step 1, then press the search button to identify them. The band, album and title
        of each will appear here.
      </EmptyState>
    )
  }

  return (
    <>
      {status === 'identifying' && (
        <p className={styles.status} role="status">
          Identifying… {progress.done} of {progress.total} {progress.total === 1 ? 'folder' : 'folders'} done
        </p>
      )}
      {albums.length > 0 && (
        <ul className={styles.rows} aria-label="Identified tracks">
          {albums.map((album) => (
            <li key={album.key}>
              <div className={styles.row}>
                <DiscAlbum size={16} className={styles.rowIcon} aria-hidden />
                <TruncatedText className={styles.rowText}>
                  {`${album.band}, ${album.album}${album.year ? ` (${album.year})` : ''}`}
                </TruncatedText>
              </div>
              <ul className={styles.rows}>
                {album.tracks.map((track) => (
                  <li key={track.relativePath} className={`${styles.row} ${styles.fileRow}`}>
                    <Music size={16} className={`${styles.rowIcon} ${styles.musicIcon}`} aria-hidden />
                    <TruncatedText className={styles.rowText}>
                      {`${trackNumberOf(track.trackNumber)} ${track.title}`}
                    </TruncatedText>
                    <span
                      className={styles.confidence}
                      style={{ color: confidenceColour(track.confidence) }}
                      title={`Confidence: ${Math.round(track.confidence * 100)}%`}
                    >
                      ({formatConfidence(track.confidence)})
                    </span>
                  </li>
                ))}
              </ul>
            </li>
          ))}
        </ul>
      )}
      {errors.map((error) => (
        <p key={error.folder} className={styles.error} role="alert">
          Couldn't identify {error.folder}: {error.message}
        </p>
      ))}
      {unidentified.length > 0 && (
        <p className={styles.status}>
          {unidentified.length} {unidentified.length === 1 ? 'file was' : 'files were'} left out of the
          LLM's reply. Try identifying {unidentified.length === 1 ? 'it' : 'them'} again.
        </p>
      )}
      {status === 'done' && albums.length === 0 && errors.length === 0 && unidentified.length === 0 && (
        <p className={styles.status}>The LLM didn't return any tracks.</p>
      )}
    </>
  )
}

function MoveHeader() {
  const newLibraryPath = useOrganiseStore((s) => s.newLibraryPath)
  const setNewLibraryPath = useOrganiseStore((s) => s.setNewLibraryPath)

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
        <IconButton label="Organise the selected files" icon={<FolderInput size={18} aria-hidden />} />
      </ControlRow>
    </>
  )
}

/** A field that takes the free width, with buttons on its right. */
function ControlRow({ children }: { children: ReactNode }) {
  return <div className={styles.controlRow}>{children}</div>
}

function EmptyState({ icon: Icon, title, children }: { icon: LucideIcon; title: string; children: string }) {
  return (
    <div className={styles.empty}>
      <span className={styles.emptyIcon}>
        <Icon size={20} aria-hidden />
      </span>
      <p className={styles.emptyTitle}>{title}</p>
      <p className={styles.emptyText}>{children}</p>
    </div>
  )
}
