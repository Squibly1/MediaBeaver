import { create, type StoreApi } from 'zustand'
import { forgetIdentifiedTracks, identifyFiles, type IdentifiedTrack } from './identifyApi'
import { deleteLibraryFiles, fetchLibraryFiles, type LibraryFile } from './libraryApi'
import {
  deleteNewLibraryFiles,
  fetchNewLibraryFiles,
  organiseFiles,
  planNewPaths,
  type DeletedFile,
  type OrganisedFile,
  type PlannedFile,
} from './organiseApi'

type ScanStatus = 'idle' | 'scanning' | 'ready' | 'error'
type IdentifyStatus = 'idle' | 'identifying' | 'done'
type OrganiseStatus = 'idle' | 'organising' | 'done'

/** How many folders are sent to the LLM at once. More is faster, but runs into rate limits sooner. */
const FOLDERS_AT_ONCE = 3

/** How many tracks go in each organise request, so progress shows as the files are copied. */
const TRACKS_PER_REQUEST = 20

/** A folder whose files are with the LLM now, shown as a placeholder until its tracks arrive. */
export interface FolderBeingIdentified {
  /** The folder, e.g. \ACDC\Back In Black. */
  folder: string
  /** How many of its files were sent. */
  fileCount: number
}

export interface IdentifyError {
  /** The folder whose prompt failed, e.g. \ACDC\Back In Black. */
  folder: string
  message: string
}

interface OrganiseState {
  /** Step 1: the folder to scan. */
  libraryPath: string
  /** Step 1: the files found in the library folder. */
  scanStatus: ScanStatus
  libraryFiles: LibraryFile[]
  /** The library had more files than the server lists. */
  libraryTruncated: boolean
  scanError: string | null
  /** Step 1: deleting the ticked files. */
  deletingLibraryFiles: boolean
  /** Library files that couldn't be deleted, and why. */
  libraryDeleteErrors: DeletedFile[]
  /** Why a whole library delete failed (e.g. the server couldn't be reached), if it did. */
  libraryDeleteFailure: string | null
  /** Step 1: the files ticked to work on, by relative path. */
  selectedFiles: ReadonlySet<string>
  /** Step 2: the identified tracks ticked to organise, by relative path. */
  selectedTracks: ReadonlySet<string>
  /** Step 2: identifying the ticked files, one prompt per folder. */
  identifyStatus: IdentifyStatus
  /** Folders sent, and folders answered (or failed), so far. */
  identifyProgress: { done: number; total: number }
  /** Folders sent to the LLM and not answered yet. */
  foldersBeingIdentified: FolderBeingIdentified[]
  /**
   * What the LLM identified: what it identified before for the library's files (remembered by the server),
   * plus every run since the library folder was chosen.
   */
  identifiedTracks: IdentifiedTrack[]
  /** Files the LLM left out of its replies, by relative path. */
  unidentifiedFiles: string[]
  /** Folders whose prompt failed, and why. */
  identifyErrors: IdentifyError[]
  /** Step 2: forgetting the ticked tracks. */
  forgetting: boolean
  /** Why forgetting failed, if it did. */
  forgetError: string | null
  /** Step 3: where organised files go. */
  newLibraryPath: string
  /** Step 3: the files in the new library, listed when it's chosen and refreshed as it changes. */
  newLibraryStatus: ScanStatus
  newLibraryFiles: LibraryFile[]
  newLibraryTruncated: boolean
  newLibraryError: string | null
  /** Step 3: the new library's files ticked to delete, by relative path. */
  selectedNewFiles: ReadonlySet<string>
  /** Step 3: deleting the ticked files. */
  deleting: boolean
  /** Files that couldn't be deleted, and why. */
  deleteErrors: DeletedFile[]
  /** Why a whole delete failed (e.g. the server couldn't be reached), if it did. */
  deleteFailure: string | null
  /** Step 3: organising the ticked tracks into the new library. */
  organiseStatus: OrganiseStatus
  /** Tracks sent, and tracks done (or failed), so far. */
  organiseProgress: { done: number; total: number }
  /**
   * Where each identified track would go in the new library (by its library path; lower case, as Windows ignores
   * case), so a track whose file is in the new library list shows greyed out in step 2.
   */
  plannedPaths: ReadonlyMap<string, string>
  /** Files that couldn't be organised, and why. From the last run only. */
  organiseErrors: OrganisedFile[]
  /** Why the last organise run failed as a whole (e.g. the server couldn't be reached), if it did. */
  organiseFailure: string | null
  /**
   * Whether the problems dialog is open: it lists what went wrong in the latest identify, forget, delete and
   * organise. It opens by itself when one of those finishes with problems.
   */
  problemsOpen: boolean
  /** Share of the width for each of the three columns. */
  columnSizes: number[]

  /**
   * Puts back the library and new library folders used last time (remembered in this browser), listing their
   * files, unless they're already set. Called when the Organise page opens.
   */
  restoreLastPaths: () => void
  /** Sets the library folder and lists its files straight away. */
  setLibraryPath: (value: string) => void
  /**
   * Lists the library's files again, quietly: the list only changes if the files did. Called every few
   * seconds while the page is open, and by its refresh button, to pick up changes made elsewhere.
   */
  refreshLibrary: () => Promise<void>
  /** Ticks or unticks the given files. */
  setFilesSelected: (relativePaths: readonly string[], selected: boolean) => void
  /**
   * Deletes the ticked files from the library, and any folders that leaves empty. They leave step 2 too, but
   * what the LLM identified stays remembered, so if they come back they needn't be sent again.
   */
  deleteLibrarySelected: () => Promise<void>
  /** Ticks or unticks the given identified tracks. */
  setTracksSelected: (relativePaths: readonly string[], selected: boolean) => void
  /** Sends the ticked files to the LLM, one prompt per folder, adding to the earlier results. */
  identifySelected: () => Promise<void>
  /**
   * Sends the ticked tracks' files to the LLM again, rather than answering from what it identified before,
   * replacing their results here and what the server remembers. Not while identifying or forgetting.
   */
  refreshSelected: () => Promise<void>
  /**
   * Forgets what the LLM identified for the ticked tracks, so they're sent to the LLM the next time
   * they're identified. They leave the Identify column, and their library files are no longer greyed out.
   */
  forgetSelected: () => Promise<void>
  /**
   * Works out where each identified track would go in the new library, following the file structure settings,
   * so step 2 can grey out the tracks already there. Called whenever step 2's tracks change, and when the page
   * opens (the settings may have changed).
   */
  planIdentifiedTracks: () => Promise<void>
  /** Sets the new library folder and lists its files straight away. */
  setNewLibraryPath: (value: string) => void
  /**
   * Lists the new library's files again, quietly: the list only changes if the files did. Called after
   * organising and deleting, and every few seconds while the page is open, to pick up changes made elsewhere.
   */
  refreshNewLibrary: () => Promise<void>
  /** Ticks or unticks the given files in the new library. */
  setNewFilesSelected: (relativePaths: readonly string[], selected: boolean) => void
  /** Deletes the ticked files from the new library, and any folders that leaves empty. */
  deleteSelected: () => Promise<void>
  /**
   * Copies or moves the ticked tracks into the new library, writing their identified details into
   * their tags, adding to the earlier results. Moved files leave the library list.
   */
  organiseSelected: () => Promise<void>
  /** Opens or closes the problems dialog. */
  setProblemsOpen: (open: boolean) => void
  setColumnSizes: (sizes: number[]) => void
}

/** The scan in progress, so choosing another folder cancels it. */
let scanInProgress: AbortController | null = null
/** The identify run in progress, so a new run or another library folder cancels it. */
let identifyInProgress: AbortController | null = null
/** The organise run in progress, so another library folder cancels it. */
let organiseInProgress: AbortController | null = null
/** The plan request in progress, so a newer one (the tracks changed again) replaces it. */
let planInProgress: AbortController | null = null
/** A refresh of a folder's listing that's in progress. */
interface Listing {
  path: string
  controller: AbortController
  /** Asked for again while it was running, so it runs once more when it finishes. */
  again: boolean
}

/** The library and new library refreshes in progress, so another folder cancels them and they don't pile up. */
const libraryListing: { current: Listing | null } = { current: null }
const newLibraryListing: { current: Listing | null } = { current: null }

/**
 * Lists a folder again with `work`, unless it's already being listed: then it's listed once more when that
 * finishes, in case the files changed since it began. Listing a different folder cancels the old one.
 */
async function relist(slot: { current: Listing | null }, path: string, work: (signal: AbortSignal) => Promise<void>) {
  if (slot.current?.path === path) {
    slot.current.again = true
    return
  }
  slot.current?.controller.abort()
  const listing: Listing = { path, controller: new AbortController(), again: false }
  slot.current = listing
  try {
    await work(listing.controller.signal)
  } finally {
    if (slot.current === listing) slot.current = null
  }
  if (listing.again && !listing.controller.signal.aborted) await relist(slot, path, work)
}

/**
 * Step 2's tracks and notes narrowed to the files in the library list, as step 2 only shows files that are
 * in the library now: an album deleted from the library leaves step 2 too. What the server remembers is
 * kept, so if the files come back, so do their tracks, without asking the LLM again. Unchanged parts are
 * returned as they were, so nothing re-renders needlessly.
 */
function onlyInLibrary(
  s: Pick<OrganiseState, 'identifiedTracks' | 'identifyStatus' | 'selectedTracks' | 'unidentifiedFiles' | 'identifyErrors'>,
  files: readonly LibraryFile[],
) {
  const listed = new Set(files.map((file) => file.relativePath))
  const identifiedTracks = s.identifiedTracks.every((track) => listed.has(track.relativePath))
    ? s.identifiedTracks
    : s.identifiedTracks.filter((track) => listed.has(track.relativePath))
  const unidentifiedFiles = s.unidentifiedFiles.every((path) => listed.has(path))
    ? s.unidentifiedFiles
    : s.unidentifiedFiles.filter((path) => listed.has(path))
  const selectedTracks = [...s.selectedTracks].every((path) => listed.has(path))
    ? s.selectedTracks
    : new Set([...s.selectedTracks].filter((path) => listed.has(path)))
  // With nothing left to show, step 2 goes back to explaining what to do.
  const nothingToShow = identifiedTracks.length === 0 && unidentifiedFiles.length === 0 && s.identifyErrors.length === 0
  const identifyStatus = nothingToShow && s.identifyStatus === 'done' ? ('idle' as const) : s.identifyStatus
  return { identifiedTracks, unidentifiedFiles, selectedTracks, identifyStatus }
}

/** The ticked paths that are still listed: files that have gone (deleted elsewhere, say) can't stay ticked. */
function onlyListed(ticked: ReadonlySet<string>, files: readonly LibraryFile[]) {
  const listed = new Set(files.map((file) => file.relativePath))
  return [...ticked].every((path) => listed.has(path)) ? ticked : new Set([...ticked].filter((path) => listed.has(path)))
}

const noIdentifyResults = {
  identifyStatus: 'idle',
  identifyProgress: { done: 0, total: 0 },
  foldersBeingIdentified: [],
  identifiedTracks: [],
  unidentifiedFiles: [],
  identifyErrors: [],
  forgetError: null,
  selectedTracks: new Set<string>(),
} satisfies Partial<OrganiseState>

const noOrganiseResults = {
  organiseStatus: 'idle',
  organiseProgress: { done: 0, total: 0 },
  organiseErrors: [],
  organiseFailure: null,
  problemsOpen: false,
  deleteErrors: [],
  deleteFailure: null,
} satisfies Partial<OrganiseState>

/** Two listings of the same files in the same order, so the old one can stay and nothing re-renders. */
const sameFiles = (a: readonly LibraryFile[], b: readonly LibraryFile[]) =>
  a.length === b.length && a.every((file, i) => file.relativePath === b[i].relativePath)

/** Splits the ticked files by folder, keeping the library's order, as each folder gets its own prompt. */
function selectedByFolder(files: readonly LibraryFile[], selected: ReadonlySet<string>) {
  const folders = new Map<string, string[]>()
  for (const file of files) {
    if (!selected.has(file.relativePath)) continue
    const paths = folders.get(file.folder)
    if (paths) paths.push(file.relativePath)
    else folders.set(file.folder, [file.relativePath])
  }
  return [...folders]
}

/** A copy of a set of ticked paths, with the given ones ticked or unticked. */
function withTicks(ticked: ReadonlySet<string>, paths: readonly string[], tick: boolean) {
  const next = new Set(ticked)
  for (const path of paths) {
    if (tick) next.add(path)
    else next.delete(path)
  }
  return next
}

/**
 * Sends the ticked files to the LLM, one prompt per folder, a few folders at a time, adding to step 2's earlier
 * results: a file identified again replaces its earlier result. Files identified before are answered from what the
 * server remembers, unless `refresh` is set: then they're all sent again, and the new answers remembered instead.
 */
async function identifyTicked(
  set: StoreApi<OrganiseState>['setState'],
  get: StoreApi<OrganiseState>['getState'],
  ticked: ReadonlySet<string>,
  refresh: boolean,
) {
  const { libraryPath, libraryFiles } = get()
  const folders = selectedByFolder(libraryFiles, ticked)
  if (folders.length === 0) return

  identifyInProgress?.abort()
  const controller = new AbortController()
  identifyInProgress = controller
  // Earlier results stay. Only the notes about the files and folders being sent again are cleared.
  const sentFiles = new Set(folders.flatMap(([, paths]) => paths))
  const sentFolders = new Set(folders.map(([folder]) => folder))
  set((s) => ({
    identifyStatus: 'identifying',
    identifyProgress: { done: 0, total: folders.length },
    unidentifiedFiles: s.unidentifiedFiles.filter((path) => !sentFiles.has(path)),
    identifyErrors: s.identifyErrors.filter((error) => !sentFolders.has(error.folder)),
  }))

  // A few folders at a time; each result is shown as soon as it arrives.
  // Whether this run had problems, to open the problems dialog when it ends.
  let problems = false
  const queue = [...folders]
  const work = async () => {
    for (let next = queue.shift(); next; next = queue.shift()) {
      const [folder, paths] = next
      // A placeholder for the folder until it's answered (or fails, or the run is cancelled).
      const placeholder: FolderBeingIdentified = { folder, fileCount: paths.length }
      set((s) => ({ foldersBeingIdentified: [...s.foldersBeingIdentified, placeholder] }))
      try {
        const result = await identifyFiles(libraryPath, paths, refresh, controller.signal)
        if (controller.signal.aborted) return
        // A file identified again replaces its earlier result rather than appearing twice.
        const returned = new Set(result.tracks.map((track) => track.relativePath))
        set((s) => ({
          identifiedTracks: [...s.identifiedTracks.filter((track) => !returned.has(track.relativePath)), ...result.tracks],
          unidentifiedFiles: [...s.unidentifiedFiles, ...result.unidentified],
        }))
        if (result.unidentified.length > 0) problems = true
      } catch (error) {
        if (controller.signal.aborted) return
        const message = error instanceof Error ? error.message : 'Something went wrong'
        set((s) => ({ identifyErrors: [...s.identifyErrors, { folder, message }] }))
        problems = true
      } finally {
        set((s) => ({ foldersBeingIdentified: s.foldersBeingIdentified.filter((f) => f !== placeholder) }))
      }
      set((s) => ({ identifyProgress: { ...s.identifyProgress, done: s.identifyProgress.done + 1 } }))
    }
  }
  await Promise.all(Array.from({ length: Math.min(FOLDERS_AT_ONCE, folders.length) }, work))

  if (!controller.signal.aborted) set(problems ? { identifyStatus: 'done', problemsOpen: true } : { identifyStatus: 'done' })
}

/**
 * The tracks that would go to the same place in the new library as an earlier track in the list, as errors: the
 * first of each keeps its place, and the others are left out, so organising them can't replace it. None if the
 * places can't be worked out (the server's own check, per batch, still applies).
 */
async function findClashes(tracks: readonly IdentifiedTrack[], signal: AbortSignal): Promise<OrganisedFile[]> {
  let planned: PlannedFile[]
  try {
    planned = (await planNewPaths([...tracks], signal)).files
  } catch {
    return []
  }
  const first = new Map<string, string>()
  const clashes: OrganisedFile[] = []
  for (const { relativePath, newRelativePath } of planned) {
    const key = newRelativePath.toLowerCase()
    const earlier = first.get(key)
    if (earlier === undefined) {
      first.set(key, relativePath)
      continue
    }
    clashes.push({
      relativePath,
      newRelativePath,
      error: clashMessage(earlier, newRelativePath),
      errorKind: 'Clash',
    })
  }
  return clashes
}

/** Why a track was left out. The same words as the server's (LibraryOrganiser.ClashMessage). */
const clashMessage = (earlier: string, newRelativePath: string) =>
  `Identified as the same track as ${earlier}, which has gone to ${newRelativePath}.`

/** Where the last library and new library folders are remembered, in the browser's local storage. */
const LAST_LIBRARY_PATH = 'mediabeaver.organise.libraryPath'
const LAST_NEW_LIBRARY_PATH = 'mediabeaver.organise.newLibraryPath'

/** Remembers a folder for next time; a blank one forgets it. Storage being unavailable just means it isn't remembered. */
function rememberPath(key: string, path: string) {
  try {
    if (path) localStorage.setItem(key, path)
    else localStorage.removeItem(key)
  } catch {
    // e.g. storage turned off in the browser
  }
}

/** The folder remembered under the key, or '' if there isn't one. */
function recalledPath(key: string) {
  try {
    return localStorage.getItem(key) ?? ''
  } catch {
    return ''
  }
}

/** State for the Organise page. Kept when you leave the page, so your choices and layout are still there when you return. */
export const useOrganiseStore = create<OrganiseState>()((set, get) => ({
  libraryPath: '',
  scanStatus: 'idle',
  libraryFiles: [],
  libraryTruncated: false,
  scanError: null,
  deletingLibraryFiles: false,
  libraryDeleteErrors: [],
  libraryDeleteFailure: null,
  selectedFiles: new Set(),
  ...noIdentifyResults,
  forgetting: false,
  plannedPaths: new Map(),
  newLibraryPath: '',
  newLibraryStatus: 'idle',
  newLibraryFiles: [],
  newLibraryTruncated: false,
  newLibraryError: null,
  selectedNewFiles: new Set(),
  deleting: false,
  ...noOrganiseResults,
  columnSizes: [1 / 3, 1 / 3, 1 / 3],

  restoreLastPaths: () => {
    const { libraryPath, newLibraryPath, setLibraryPath, setNewLibraryPath } = get()
    const lastLibrary = recalledPath(LAST_LIBRARY_PATH)
    const lastNewLibrary = recalledPath(LAST_NEW_LIBRARY_PATH)
    if (!libraryPath && lastLibrary) setLibraryPath(lastLibrary)
    if (!newLibraryPath && lastNewLibrary) setNewLibraryPath(lastNewLibrary)
  },

  setLibraryPath: (value) => {
    rememberPath(LAST_LIBRARY_PATH, value)
    scanInProgress?.abort()
    libraryListing.current?.controller.abort()
    libraryListing.current = null
    identifyInProgress?.abort()
    organiseInProgress?.abort()
    set({
      libraryPath: value,
      scanStatus: 'scanning',
      libraryFiles: [],
      libraryTruncated: false,
      scanError: null,
      libraryDeleteErrors: [],
      libraryDeleteFailure: null,
      selectedFiles: new Set(),
      ...noIdentifyResults,
      ...noOrganiseResults,
    })

    const controller = new AbortController()
    scanInProgress = controller
    fetchLibraryFiles(value, controller.signal).then(
      ({ files, truncated, identified }) => {
        if (controller.signal.aborted) return
        // Files the LLM identified before go straight into step 2, without asking it again.
        set({
          scanStatus: 'ready',
          libraryFiles: files,
          libraryTruncated: truncated,
          identifiedTracks: identified,
          identifyStatus: identified.length > 0 ? 'done' : 'idle',
        })
      },
      (error: unknown) => {
        if (controller.signal.aborted) return // replaced by a newer scan
        set({ scanStatus: 'error', scanError: error instanceof Error ? error.message : 'Something went wrong' })
      },
    )
  },
  setFilesSelected: (relativePaths, selected) =>
    set((state) => ({ selectedFiles: withTicks(state.selectedFiles, relativePaths, selected) })),

  deleteLibrarySelected: async () => {
    const { libraryPath, selectedFiles, deletingLibraryFiles, organiseStatus } = get()
    const paths = [...selectedFiles]
    // Not while organising, as the files may be being copied.
    if (paths.length === 0 || !libraryPath || deletingLibraryFiles || organiseStatus === 'organising') return

    set({ deletingLibraryFiles: true, libraryDeleteErrors: [], libraryDeleteFailure: null })
    try {
      const { files } = await deleteLibraryFiles(libraryPath, paths)
      if (get().libraryPath !== libraryPath) return
      const deleted = new Set(files.filter((file) => file.error === null).map((file) => file.relativePath))
      set((s) => {
        const libraryFiles = s.libraryFiles.filter((file) => !deleted.has(file.relativePath))
        return {
          libraryDeleteErrors: files.filter((file) => file.error !== null),
          problemsOpen: s.problemsOpen || files.some((file) => file.error !== null),
          libraryFiles,
          selectedFiles: onlyListed(s.selectedFiles, libraryFiles),
          // Deleted files leave step 2 too, as it only shows files in the library.
          ...onlyInLibrary(s, libraryFiles),
        }
      })
    } catch (error) {
      set({ libraryDeleteFailure: error instanceof Error ? error.message : 'Something went wrong', problemsOpen: true })
    } finally {
      set({ deletingLibraryFiles: false })
    }
    void get().refreshLibrary()
  },
  setTracksSelected: (relativePaths, selected) =>
    set((state) => ({ selectedTracks: withTicks(state.selectedTracks, relativePaths, selected) })),

  identifySelected: () => identifyTicked(set, get, get().selectedFiles, false),
  refreshSelected: async () => {
    const { selectedTracks, identifyStatus, forgetting } = get()
    if (identifyStatus === 'identifying' || forgetting) return
    await identifyTicked(set, get, selectedTracks, true)
  },

  forgetSelected: async () => {
    const { selectedTracks, identifyStatus, forgetting } = get()
    const paths = [...selectedTracks]
    // Not while identifying, as a reply arriving afterwards would put the tracks back.
    if (paths.length === 0 || identifyStatus === 'identifying' || forgetting) return

    set({ forgetting: true, forgetError: null })
    try {
      await forgetIdentifiedTracks(paths)
    } catch (error) {
      set({
        forgetting: false,
        forgetError: error instanceof Error ? error.message : 'Something went wrong',
        problemsOpen: true,
      })
      return
    }

    const forgotten = new Set(paths)
    set((s) => {
      const identifiedTracks = s.identifiedTracks.filter((track) => !forgotten.has(track.relativePath))
      const nothingToShow =
        identifiedTracks.length === 0 && s.identifyErrors.length === 0 && s.unidentifiedFiles.length === 0
      return {
        forgetting: false,
        identifiedTracks,
        selectedTracks: withTicks(s.selectedTracks, paths, false),
        // With nothing left, step 2 goes back to explaining what to do.
        ...(nothingToShow && s.identifyStatus === 'done' ? { identifyStatus: 'idle' as const } : {}),
      }
    })
  },

  planIdentifiedTracks: async () => {
    planInProgress?.abort()
    const tracks = get().identifiedTracks
    if (tracks.length === 0) {
      set({ plannedPaths: new Map() })
      return
    }
    const controller = new AbortController()
    planInProgress = controller
    try {
      const { files } = await planNewPaths(tracks, controller.signal)
      if (controller.signal.aborted) return
      set({ plannedPaths: new Map(files.map((file) => [file.relativePath, file.newRelativePath.toLowerCase()])) })
    } catch {
      // Without a plan, tracks just aren't greyed out; the next change to the tracks tries again.
    }
  },

  setNewLibraryPath: (value) => {
    if (value === get().newLibraryPath) return
    rememberPath(LAST_NEW_LIBRARY_PATH, value)
    // The results are paths in the new library folder, so they no longer apply once it changes.
    set({
      newLibraryPath: value,
      ...noOrganiseResults,
      newLibraryStatus: value ? 'scanning' : 'idle',
      newLibraryFiles: [],
      newLibraryTruncated: false,
      newLibraryError: null,
      selectedNewFiles: new Set(),
    })
    void get().refreshNewLibrary()
  },

  refreshNewLibrary: async () => {
    const path = get().newLibraryPath
    if (!path) return
    await relist(newLibraryListing, path, async (signal) => {
      try {
        const { files, truncated } = await fetchNewLibraryFiles(path, signal)
        if (signal.aborted) return
        set((s) => ({
          newLibraryStatus: 'ready',
          newLibraryFiles: sameFiles(s.newLibraryFiles, files) ? s.newLibraryFiles : files,
          newLibraryTruncated: truncated,
          newLibraryError: null,
          selectedNewFiles: onlyListed(s.selectedNewFiles, files),
        }))
      } catch (error) {
        if (signal.aborted) return
        // A first listing that fails says why. A refresh that fails keeps the last list: the next one may work.
        if (get().newLibraryStatus === 'scanning') {
          set({ newLibraryStatus: 'error', newLibraryError: error instanceof Error ? error.message : 'Something went wrong' })
        }
      }
    })
  },

  refreshLibrary: async () => {
    const { libraryPath: path, scanStatus } = get()
    // Only once it's listed: the first listing is setLibraryPath's.
    if (!path || scanStatus !== 'ready') return
    await relist(libraryListing, path, async (signal) => {
      try {
        const { files, truncated, identified } = await fetchLibraryFiles(path, signal)
        if (signal.aborted || get().libraryPath !== path) return
        set((s) => {
          // Files the LLM identified before that weren't listed last time (added elsewhere, say) join step 2.
          const known = new Set(s.identifiedTracks.map((track) => track.relativePath))
          const added = identified.filter((track) => !known.has(track.relativePath))
          const withAdded =
            added.length > 0
              ? {
                  identifiedTracks: [...s.identifiedTracks, ...added],
                  identifyStatus: s.identifyStatus === 'idle' ? ('done' as const) : s.identifyStatus,
                }
              : s
          return {
            libraryFiles: sameFiles(s.libraryFiles, files) ? s.libraryFiles : files,
            libraryTruncated: truncated,
            selectedFiles: onlyListed(s.selectedFiles, files),
            ...onlyInLibrary({ ...s, ...withAdded }, files),
          }
        })
      } catch {
        // A refresh that fails keeps the last list: the next one may work.
      }
    })
  },

  setNewFilesSelected: (relativePaths, selected) =>
    set((s) => ({ selectedNewFiles: withTicks(s.selectedNewFiles, relativePaths, selected) })),

  deleteSelected: async () => {
    const { newLibraryPath, selectedNewFiles, deleting, organiseStatus } = get()
    const paths = [...selectedNewFiles]
    // Not while organising, as files are being written into the same folders.
    if (paths.length === 0 || !newLibraryPath || deleting || organiseStatus === 'organising') return

    set({ deleting: true, deleteErrors: [], deleteFailure: null })
    try {
      const { files } = await deleteNewLibraryFiles(newLibraryPath, paths)
      if (get().newLibraryPath !== newLibraryPath) return
      const deleted = files.filter((file) => file.error === null).map((file) => file.relativePath)
      const deletedSet = new Set(deleted.map((path) => path.toLowerCase()))
      set((s) => ({
        deleteErrors: files.filter((file) => file.error !== null),
        problemsOpen: s.problemsOpen || files.some((file) => file.error !== null),
        newLibraryFiles: s.newLibraryFiles.filter((file) => !deletedSet.has(file.relativePath.toLowerCase())),
        selectedNewFiles: withTicks(s.selectedNewFiles, deleted, false),
      }))
    } catch (error) {
      set({ deleteFailure: error instanceof Error ? error.message : 'Something went wrong', problemsOpen: true })
    } finally {
      set({ deleting: false })
    }
    void get().refreshNewLibrary()
  },

  organiseSelected: async () => {
    const { libraryPath, newLibraryPath, identifiedTracks, selectedTracks, deleting, deletingLibraryFiles } = get()
    let tracks = identifiedTracks.filter((track) => selectedTracks.has(track.relativePath))
    if (tracks.length === 0 || !newLibraryPath || deleting || deletingLibraryFiles) return

    organiseInProgress?.abort()
    const controller = new AbortController()
    organiseInProgress = controller
    set({
      organiseStatus: 'organising',
      organiseProgress: { done: 0, total: tracks.length },
      organiseErrors: [],
      organiseFailure: null,
      problemsOpen: false,
    })

    // Tracks bound for the same place as an earlier one in this run are left out, so one track never replaces
    // another (the server checks too, but only within each batch). If the places can't be worked out, the
    // server's check still covers each batch.
    const clashes = await findClashes(tracks, controller.signal)
    if (controller.signal.aborted) return
    if (clashes.length > 0) {
      const left = new Set(clashes.map((file) => file.relativePath))
      tracks = tracks.filter((track) => !left.has(track.relativePath))
      set((s) => ({
        organiseErrors: clashes,
        organiseProgress: { ...s.organiseProgress, done: clashes.length },
      }))
    }

    // One batch at a time: the files are copied one by one on the server anyway.
    for (let start = 0; start < tracks.length; start += TRACKS_PER_REQUEST) {
      const batch = tracks.slice(start, start + TRACKS_PER_REQUEST)
      try {
        const result = await organiseFiles(libraryPath, newLibraryPath, batch, controller.signal)
        if (controller.signal.aborted) return
        const done = result.files.filter((file) => file.error === null)
        const donePaths = done.map((file) => file.relativePath)
        set((s) => ({
          organiseErrors: [...s.organiseErrors, ...result.files.filter((file) => file.error !== null)],
          // Organised tracks are unticked, so pressing the button again doesn't redo them.
          selectedTracks: withTicks(s.selectedTracks, donePaths, false),
          organiseProgress: { ...s.organiseProgress, done: s.organiseProgress.done + batch.length },
        }))
        // Show the batch's files in the new library's list.
        void get().refreshNewLibrary()
      } catch (error) {
        if (controller.signal.aborted) return
        // The request itself failed, so the rest would too: stop and say why.
        set({ organiseFailure: error instanceof Error ? error.message : 'Something went wrong' })
        break
      }
    }

    if (controller.signal.aborted) return
    // Any problems are listed in a dialog, rather than left at the end of the column where they're easily missed.
    set((s) => ({
      organiseStatus: 'done',
      problemsOpen: s.problemsOpen || s.organiseErrors.length > 0 || s.organiseFailure !== null,
    }))
  },
  setProblemsOpen: (open) => set({ problemsOpen: open }),

  setColumnSizes: (sizes) => set({ columnSizes: sizes }),
}))
