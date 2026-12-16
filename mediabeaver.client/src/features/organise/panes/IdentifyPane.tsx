import { useEffect, useMemo } from 'react'
import { Disc3, DiscAlbum, Eraser, LoaderCircle, Music, Search, Sparkles, type LucideIcon } from 'lucide-react'
import { SelectField } from '../../../components/form/SelectField'
import { IconButton } from '../../../components/ui/IconButton'
import { StepHeading } from '../../../components/ui/StepHeading'
import { TruncatedText } from '../../../components/ui/TruncatedText'
import { modelOptions } from '../../settings/settingsOptions'
import { useSettingsStore } from '../../settings/settingsStore'
import type { IdentifiedTrack } from '../identifyApi'
import { useOrganiseStore } from '../organiseStore'
import { ControlRow, EmptyState, RowCheckbox, SelectAllRow } from './paneParts'
import identifyStyles from './IdentifyPane.module.css'
import styles from './panes.module.css'

/* Step 2: send the ticked files to the LLM, then tick the identified tracks to organise. */

/** The model starts as the one chosen in Settings, until it's changed here. */
export function IdentifyHeader() {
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
 * Tracks are greyed out once organised, as they've moved on to step 3; they can still be ticked.
 */
export function IdentifyResults() {
  const status = useOrganiseStore((s) => s.identifyStatus)
  const progress = useOrganiseStore((s) => s.identifyProgress)
  const tracks = useOrganiseStore((s) => s.identifiedTracks)
  const unidentified = useOrganiseStore((s) => s.unidentifiedFiles)
  const errors = useOrganiseStore((s) => s.identifyErrors)
  const forgetError = useOrganiseStore((s) => s.forgetError)
  const selectedTracks = useOrganiseStore((s) => s.selectedTracks)
  const setTracksSelected = useOrganiseStore((s) => s.setTracksSelected)
  const albums = useMemo(() => groupByAlbum(tracks), [tracks])
  const allPaths = useMemo(() => tracks.map((track) => track.relativePath), [tracks])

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
        <>
          <SelectAllRow paths={allPaths} selected={selectedTracks} onChange={setTracksSelected}>
            <ForgetButton />
          </SelectAllRow>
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
        </>
      )}
      {forgetError && (
        <p className={styles.error} role="alert">
          Couldn't forget the tracks: {forgetError}
        </p>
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

/**
 * Forgets what the LLM identified for the ticked tracks, so the next time they're identified they're
 * sent to the LLM again. Until then, the server remembers each track and answers without asking it.
 */
function ForgetButton() {
  const count = useOrganiseStore((s) => s.selectedTracks.size)
  const forgetting = useOrganiseStore((s) => s.forgetting)
  const identifying = useOrganiseStore((s) => s.identifyStatus === 'identifying')
  const forgetSelected = useOrganiseStore((s) => s.forgetSelected)

  const label = forgetting
    ? 'Forgetting the tracks…'
    : identifying
      ? 'Tracks can be forgotten once identifying is finished'
      : count === 0
        ? 'Tick tracks to forget what the LLM identified for them'
        : `Forget the ${count} ticked ${count === 1 ? 'track' : 'tracks'}, so the LLM identifies ${count === 1 ? 'it' : 'them'} again next time`

  return (
    <IconButton
      label={label}
      className={styles.rowButton}
      icon={
        forgetting ? <LoaderCircle size={16} className={styles.spin} aria-hidden /> : <Eraser size={16} aria-hidden />
      }
      disabled={forgetting || identifying || count === 0}
      onClick={() => void forgetSelected()}
    />
  )
}

/** The identified tracks already organised in step 3, by relative path. */
function useOrganisedPaths() {
  const organisedFiles = useOrganiseStore((s) => s.organisedFiles)
  return useMemo(() => new Set(organisedFiles.map((file) => file.relativePath)), [organisedFiles])
}

/**
 * An album or disc row, whose checkbox ticks all its tracks. Greyed out once every track is organised.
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
 * A row for each track: number, title and confidence. Greyed out once organised.
 * @param nested True for tracks under a disc row, indented one step further.
 */
function TrackRows({ tracks, nested = false }: { tracks: readonly IdentifiedTrack[]; nested?: boolean }) {
  const selectedTracks = useOrganiseStore((s) => s.selectedTracks)
  const setTracksSelected = useOrganiseStore((s) => s.setTracksSelected)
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
