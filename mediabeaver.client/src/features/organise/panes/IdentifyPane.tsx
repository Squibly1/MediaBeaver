import { useEffect, useMemo, useState } from 'react'
import { Disc3, DiscAlbum, LoaderCircle, Music, RefreshCw, Search, Sparkles, Trash2, TriangleAlert, type LucideIcon } from 'lucide-react'
import { TextField } from '../../../components/form/TextField'
import { ConfirmDialog } from '../../../components/ui/ConfirmDialog'
import { IconButton } from '../../../components/ui/IconButton'
import { StepHeading } from '../../../components/ui/StepHeading'
import { TruncatedText } from '../../../components/ui/TruncatedText'
import { modelOptions } from '../../settings/settingsOptions'
import { useSettingsStore } from '../../settings/settingsStore'
import type { IdentifiedTrack } from '../identifyApi'
import type { LibraryFile } from '../libraryApi'
import { useOrganiseStore } from '../organiseStore'
import { ControlRow, EmptyState, ProblemsButton, RowCheckbox, RowStatus, SelectAllRow } from './paneParts'
import identifyStyles from './IdentifyPane.module.css'
import styles from './panes.module.css'

/* Step 2: send the ticked files to the LLM, then tick the identified tracks to organise. */

/** Shows the model chosen in Settings, greyed out: it can only be changed there. */
export function IdentifyHeader() {
  const loadSettings = useSettingsStore((s) => s.load)
  const settingsModel = useSettingsStore((s) => s.saved?.connection.model)
  const settingsFailed = useSettingsStore((s) => s.loadStatus === 'error')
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
        <TextField
          label="Model"
          hideLabel
          value={settingsFailed ? "Couldn't load the model from Settings" : modelName(settingsModel)}
          onChange={() => {}}
          disabled
          title="The model that identifies files. Change it in Settings."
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

/** A model's name for showing (e.g. "Claude Haiku 5.5"), from its ID; the ID itself if it isn't one of the options. */
const modelName = (model: string | undefined) =>
  model === undefined ? 'Loading…' : (modelOptions.find((option) => option.value === model)?.label.split(' · ')[0] ?? model)

interface AlbumGroup {
  key: string
  band: string
  album: string
  year: string
  tracks: IdentifiedTrack[]
  /** The tracks split by disc, in disc order; empty unless the album has more than one disc. */
  discs: DiscGroup[]
}

interface DiscGroup {
  disc: number
  tracks: IdentifiedTrack[]
}

/** The year from a year or a full date ("1980-07-25" gives 1980), or the value as it is. */
const yearOf = (value: string) => value.match(/\d{4}/)?.[0] ?? value.trim()

/** "01" and "1/10" both give 1; anything else is shown as it is. */
function trackNumberOf(value: string) {
  const number = Number.parseInt(value, 10)
  return Number.isNaN(number) ? value.trim() : String(number)
}

/** The disc a track is on; 1 if the LLM gave none. */
const discOf = (track: IdentifiedTrack) => Number.parseInt(track.discNumber, 10) || 1

/** How many discs the LLM said the release has; 1 if it didn't say. */
const discTotalOf = (track: IdentifiedTrack) => Number.parseInt(track.discTotal, 10) || 1

/**
 * The album's tracks split by disc, if it's a multi-disc album: its tracks are on more than one disc,
 * or the LLM said the release has more than one (so disc 2 of 2 shows as such even when scanned alone).
 */
function splitByDisc(tracks: readonly IdentifiedTrack[]): DiscGroup[] {
  const discs = new Map<number, IdentifiedTrack[]>()
  for (const track of tracks) discs.set(discOf(track), [...(discs.get(discOf(track)) ?? []), track])
  if (discs.size < 2 && !tracks.some((track) => discTotalOf(track) > 1)) return []
  return [...discs].map(([disc, discTracks]) => ({ disc, tracks: discTracks }))
}

/**
 * One group per band, album and year, in the order they first appear, each with its tracks in disc and track order,
 * and split by disc if it's a multi-disc album.
 */
function groupByAlbum(tracks: readonly IdentifiedTrack[]) {
  const groups = new Map<string, AlbumGroup>()
  for (const track of tracks) {
    const band = track.albumArtist.trim() || track.artist.trim() || 'Unknown artist'
    const album = track.album.trim() || 'Unknown album'
    const year = yearOf(track.year)
    const key = [band, album, year].join('\u0000').toLowerCase()
    const group = groups.get(key)
    if (group) group.tracks.push(track)
    else groups.set(key, { key, band, album, year, tracks: [track], discs: [] })
  }

  const order = (value: string) => Number.parseInt(value, 10) || Number.MAX_SAFE_INTEGER
  for (const group of groups.values()) {
    group.tracks.sort(
      (a, b) =>
        discOf(a) - discOf(b) || order(a.trackNumber) - order(b.trackNumber) || a.title.localeCompare(b.title),
    )
    group.discs = splitByDisc(group.tracks)
  }
  return [...groups.values()]
}

/** .95 style, as in the design; a perfect score shows as 1.00. */
const formatConfidence = (confidence: number) =>
  confidence >= 1 ? '1.00' : confidence.toFixed(2).replace(/^0/, '')

/** Red at 0, through amber, to green at 1. Dark enough to read on the light background. */
const confidenceColour = (confidence: number) => `hsl(${Math.round(confidence * 120)} 70% 36%)`

/**
 * Step 2's results: an album row for each band, album and year, with its tracks indented below.
 * A multi-disc album has a row for each disc between the album and its tracks.
 * Tracks are greyed out while their file is in step 3's new library list, as an item is only bold in the
 * furthest step it's in; they can still be ticked.
 */
export function IdentifyResults() {
  const status = useOrganiseStore((s) => s.identifyStatus)
  const progress = useOrganiseStore((s) => s.identifyProgress)
  const tracks = useOrganiseStore((s) => s.identifiedTracks)
  const unidentified = useOrganiseStore((s) => s.unidentifiedFiles)
  const errors = useOrganiseStore((s) => s.identifyErrors)
  const selectedTracks = useOrganiseStore((s) => s.selectedTracks)
  const setTracksSelected = useOrganiseStore((s) => s.setTracksSelected)
  const albums = useMemo(() => groupByAlbum(tracks), [tracks])
  const allPaths = useMemo(() => tracks.map((track) => track.relativePath), [tracks])
  const planIdentifiedTracks = useOrganiseStore((s) => s.planIdentifiedTracks)

  // Work out where the tracks go in the new library whenever they change (and when the page opens, as the file
  // structure settings may have changed), shortly after, so a burst of results makes one request.
  useEffect(() => {
    const timer = window.setTimeout(() => void planIdentifiedTracks(), 250)
    return () => window.clearTimeout(timer)
  }, [tracks, planIdentifiedTracks])

  // The "Select all" row is always there; with no tracks, its checkbox and the forget button are disabled.
  const header = (
    <SelectAllRow
      paths={allPaths}
      selected={selectedTracks}
      onChange={setTracksSelected}
      itemName={status === 'done' ? 'track' : undefined}
    >
      {status === 'identifying' ? (
        <RowStatus>
          Identifying… {progress.done} of {progress.total} {progress.total === 1 ? 'folder' : 'folders'} done
        </RowStatus>
      ) : null}
      <ProblemsButton column="Identify files" />
      <ForgetButton />
      <ReidentifyButton />
    </SelectAllRow>
  )

  if (status === 'idle') {
    return (
      <>
        {header}
        <EmptyState icon={Sparkles} title="Media info">
          Tick files in step 1, then press the search button to identify them. The band, album and title
          of each will appear here.
        </EmptyState>
      </>
    )
  }

  return (
    <>
      {header}
      {(albums.length > 0 || status === 'identifying') && (
        <>
          <ul className={styles.rows} aria-label="Identified tracks">
            {albums.map((album) => (
              <li key={album.key}>
                <GroupRow
                  tracks={album.tracks}
                  icon={DiscAlbum}
                  label={`${album.band}, ${album.album}${album.year ? ` (${album.year})` : ''}`}
                />
                {album.discs.length > 0 ? (
                  <ul className={styles.rows}>
                    {album.discs.map((disc) => (
                      <li key={disc.disc}>
                        <GroupRow tracks={disc.tracks} icon={Disc3} label={`Disc ${disc.disc}`} nested />
                        <TrackRows tracks={disc.tracks} nested />
                      </li>
                    ))}
                  </ul>
                ) : (
                  <TrackRows tracks={album.tracks} />
                )}
              </li>
            ))}
          </ul>
          <FolderSkeletons />
        </>
      )}
      {status === 'done' && albums.length === 0 && (
        <p className={styles.status}>
          {errors.length > 0 || unidentified.length > 0
            ? 'Nothing was identified. Press the warning button above to see why.'
            : "The LLM didn't return any tracks."}
        </p>
      )}
    </>
  )
}

/** The most placeholder track rows shown for one folder, so a huge folder doesn't fill the column with them. */
const MAX_SKELETON_TRACKS = 12

/** Placeholder bar widths, varied like real titles, repeating. */
const SKELETON_WIDTHS = ['62%', '48%', '71%', '55%', '40%', '66%']

/**
 * A shimmering placeholder for each folder the LLM is identifying now: an album row with the folder's
 * name, and a row for each of its files (up to a limit), lined up with the real rows. Each is replaced
 * by the album's tracks when they arrive.
 */
function FolderSkeletons() {
  const folders = useOrganiseStore((s) => s.foldersBeingIdentified)
  if (folders.length === 0) return null

  return (
    <ul className={styles.rows} aria-label="Folders being identified" aria-busy>
      {folders.map(({ folder, fileCount }) => (
        <li key={folder}>
          <div className={styles.row}>
            <span className={`${styles.skeletonBar} ${styles.skeletonIcon}`} />
            <span className={`${styles.skeletonBar} ${styles.skeletonIcon}`} />
            <span className={styles.skeletonText} title={`Identifying ${folder}`}>
              {folder}
            </span>
          </div>
          <ul className={styles.rows}>
            {Array.from({ length: Math.min(fileCount, MAX_SKELETON_TRACKS) }, (_, i) => (
              <li key={i} className={`${styles.row} ${styles.fileRow}`}>
                <span className={`${styles.skeletonBar} ${styles.skeletonIcon}`} />
                <span className={`${styles.skeletonBar} ${styles.skeletonIcon}`} />
                <span className={styles.skeletonBar} style={{ width: SKELETON_WIDTHS[i % SKELETON_WIDTHS.length] }} />
              </li>
            ))}
          </ul>
        </li>
      ))}
    </ul>
  )
}

/**
 * The delete button: forgets what the LLM identified for the ticked tracks, after asking, so the next time they're
 * identified they're sent to the LLM again. Until then, the server remembers each track and answers without asking
 * it. The files themselves aren't touched. Turns red on hover.
 */
function ForgetButton() {
  const selected = useOrganiseStore((s) => s.selectedTracks)
  const forgetting = useOrganiseStore((s) => s.forgetting)
  const identifying = useOrganiseStore((s) => s.identifyStatus === 'identifying')
  const forgetSelected = useOrganiseStore((s) => s.forgetSelected)
  const [confirming, setConfirming] = useState(false)
  const count = selected.size
  const tracks = `${count} ${count === 1 ? 'track' : 'tracks'}`

  const label = forgetting
    ? 'Deleting the tracks…'
    : identifying
      ? 'Tracks can be deleted once identifying is finished'
      : count === 0
        ? 'Tick tracks to delete what the LLM identified for them'
        : `Delete what the LLM identified for the ${count} ticked ${count === 1 ? 'track' : 'tracks'}, so it identifies ${count === 1 ? 'it' : 'them'} again next time`

  return (
    <>
      <IconButton
        label={label}
        className={`${styles.rowButton} ${styles.dangerButton}`}
        icon={
          forgetting ? <LoaderCircle size={16} className={styles.spin} aria-hidden /> : <Trash2 size={16} aria-hidden />
        }
        disabled={forgetting || identifying || count === 0}
        onClick={() => setConfirming(true)}
      />
      {confirming && (
        <ConfirmDialog
          title={`Forget ${tracks}?`}
          items={[...selected].sort()}
          confirmLabel={`Forget ${tracks}`}
          onCancel={() => setConfirming(false)}
          onConfirm={() => {
            setConfirming(false)
            void forgetSelected()
          }}
        >
          What the LLM identified for {count === 1 ? 'this track' : `these ${tracks}`} is forgotten, and{' '}
          {count === 1 ? 'it leaves' : 'they leave'} this column. The next time {count === 1 ? "it's" : "they're"}{' '}
          identified, {count === 1 ? "it's" : "they're"} sent to the LLM again. The files themselves aren't touched.
        </ConfirmDialog>
      )}
    </>
  )
}

/**
 * Sends the ticked tracks' files to the LLM again, replacing what it identified for them (here and in what the
 * server remembers). Its icon spins while it works.
 */
function ReidentifyButton() {
  const count = useOrganiseStore((s) => s.selectedTracks.size)
  const forgetting = useOrganiseStore((s) => s.forgetting)
  const identifying = useOrganiseStore((s) => s.identifyStatus === 'identifying')
  const refreshSelected = useOrganiseStore((s) => s.refreshSelected)
  const [refreshing, setRefreshing] = useState(false)

  const refresh = async () => {
    setRefreshing(true)
    try {
      await refreshSelected()
    } finally {
      setRefreshing(false)
    }
  }

  const label = refreshing
    ? 'Identifying the tracks again…'
    : identifying || forgetting
      ? 'Tracks can be identified again once this is finished'
      : count === 0
        ? 'Tick tracks to have the LLM identify them again'
        : `Have the LLM identify the ${count} ticked ${count === 1 ? 'track' : 'tracks'} again, replacing ${count === 1 ? 'its' : 'their'} details`

  return (
    <IconButton
      label={label}
      className={styles.rowButton}
      icon={<RefreshCw size={16} className={refreshing ? styles.spin : undefined} aria-hidden />}
      disabled={refreshing || identifying || forgetting || count === 0}
      onClick={() => void refresh()}
    />
  )
}

/** The last result of inNewLibrary, shared by every row, so it's worked out once per change rather than per row. */
let inNewLibraryCache: {
  planned: ReadonlyMap<string, string>
  files: readonly LibraryFile[]
  paths: ReadonlySet<string>
} | null = null

/** The tracks (by library path) whose file is in step 3's new library list: where organising would put it. */
function inNewLibrary(planned: ReadonlyMap<string, string>, files: readonly LibraryFile[]) {
  if (inNewLibraryCache?.planned === planned && inNewLibraryCache.files === files) return inNewLibraryCache.paths
  const listed = new Set(files.map((file) => file.relativePath.toLowerCase()))
  const paths = new Set([...planned].filter(([, newPath]) => listed.has(newPath)).map(([path]) => path))
  inNewLibraryCache = { planned, files, paths }
  return paths
}

/**
 * The identified tracks that are in step 3's column, by relative path: they're greyed out here, as an item is
 * only bold in the furthest step it's in. Follows the new library list, so a file deleted there (in the app or
 * outside it) makes its track bold here again, and a file organised in an earlier visit greys its track out.
 */
function useOrganisedPaths() {
  const planned = useOrganiseStore((s) => s.plannedPaths)
  const files = useOrganiseStore((s) => s.newLibraryFiles)
  return inNewLibrary(planned, files)
}

let clashCache: { planned: ReadonlyMap<string, string>; clashes: ReadonlyMap<string, readonly string[]> } | null = null

/**
 * The tracks (by library path) that would go to the same place in the new library as another identified track,
 * each with the others' paths. Only one of them can be organised there; the others are left out.
 */
function useClashes() {
  return clashesIn(useOrganiseStore((s) => s.plannedPaths))
}

/** Works out useClashes' answer, once per change to the planned places rather than per row. */
function clashesIn(planned: ReadonlyMap<string, string>) {
  if (clashCache?.planned === planned) return clashCache.clashes
  const byPlace = new Map<string, string[]>()
  for (const [path, newPath] of planned) byPlace.set(newPath, [...(byPlace.get(newPath) ?? []), path])
  const clashes = new Map<string, readonly string[]>()
  for (const paths of byPlace.values()) {
    if (paths.length < 2) continue
    for (const path of paths) clashes.set(path, paths.filter((other) => other !== path))
  }
  clashCache = { planned, clashes }
  return clashes
}

/**
 * An album or disc row, whose checkbox ticks all its tracks. Greyed out once every track is in the new library.
 * @param nested True for a disc row, indented under its album.
 */
function GroupRow({
  tracks,
  icon: Icon,
  label,
  nested = false,
}: {
  tracks: readonly IdentifiedTrack[]
  icon: LucideIcon
  label: string
  nested?: boolean
}) {
  const selectedTracks = useOrganiseStore((s) => s.selectedTracks)
  const setTracksSelected = useOrganiseStore((s) => s.setTracksSelected)
  const organised = useOrganisedPaths()
  const paths = tracks.map((track) => track.relativePath)
  const tickedCount = paths.filter((path) => selectedTracks.has(path)).length
  const allOrganised = paths.every((path) => organised.has(path))

  return (
    <label className={`${styles.row} ${nested ? styles.fileRow : ''} ${allOrganised ? styles.processed : ''}`}>
      <RowCheckbox
        checked={tickedCount === paths.length}
        indeterminate={tickedCount > 0 && tickedCount < paths.length}
        onChange={(tick) => setTracksSelected(paths, tick)}
      />
      <Icon size={16} className={styles.rowIcon} aria-hidden />
      <TruncatedText className={styles.rowText}>{label}</TruncatedText>
    </label>
  )
}

/**
 * A row for each track: number, title and confidence. Greyed out while it's in the new library.
 * @param nested True for tracks under a disc row, indented one step further.
 */
function TrackRows({ tracks, nested = false }: { tracks: readonly IdentifiedTrack[]; nested?: boolean }) {
  const selectedTracks = useOrganiseStore((s) => s.selectedTracks)
  const setTracksSelected = useOrganiseStore((s) => s.setTracksSelected)
  const clashes = useClashes()
  const organised = useOrganisedPaths()
  const indent = nested ? identifyStyles.discTrackRow : styles.fileRow

  return (
    <ul className={styles.rows}>
      {tracks.map((track) => (
        <li key={track.relativePath}>
          <label className={`${styles.row} ${indent} ${organised.has(track.relativePath) ? styles.processed : ''}`}>
            <RowCheckbox
              checked={selectedTracks.has(track.relativePath)}
              onChange={(tick) => setTracksSelected([track.relativePath], tick)}
            />
            <Music size={16} className={`${styles.rowIcon} ${styles.musicIcon}`} aria-hidden />
            <TruncatedText className={styles.rowText}>
              {`${trackNumberOf(track.trackNumber)} ${track.title}`}
            </TruncatedText>
            {clashes.has(track.relativePath) && <ClashFlag others={clashes.get(track.relativePath)!} />}
            <span
              className={identifyStyles.confidence}
              style={{ color: confidenceColour(track.confidence) }}
              title={`Confidence: ${Math.round(track.confidence * 100)}%`}
            >
              ({formatConfidence(track.confidence)})
            </span>
          </label>
        </li>
      ))}
    </ul>
  )
}

/**
 * A warning on a track that would go to the same place in the new library as another track. Organising them
 * together keeps the first and leaves the others out, so one doesn't replace another.
 */
function ClashFlag({ others }: { others: readonly string[] }) {
  const label =
    `Goes to the same place in the new library as ${others.join(', ')}. ` +
    'Organised together, only the first is kept and the others are left out. Identify one of them again to tell them apart.'
  return (
    <span className={identifyStyles.clash} title={label} aria-label={label} role="img">
      <TriangleAlert size={14} aria-hidden />
    </span>
  )
}
