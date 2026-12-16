import { create } from 'zustand'
import { forgetIdentifiedTracks, identifyFiles, type IdentifiedTrack } from './identifyApi'
import { fetchLibraryFiles, type LibraryFile } from './libraryApi'
import { organiseFiles, type OrganisedFile } from './organiseApi'

type ScanStatus = 'idle' | 'scanning' | 'ready' | 'error'
type IdentifyStatus = 'idle' | 'identifying' | 'done'
type OrganiseStatus = 'idle' | 'organising' | 'done'

/** How many folders are sent to the LLM at once. More is faster, but runs into rate limits sooner. */
const FOLDERS_AT_ONCE = 3

/** How many tracks go in each organise request, so progress shows as the files are copied. */
const TRACKS_PER_REQUEST = 20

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
  /** Step 1: the files ticked to work on, by relative path. */
  selectedFiles: ReadonlySet<string>
  /** Step 2: the identified tracks ticked to organise, by relative path. */
  selectedTracks: ReadonlySet<string>
  /** Step 2: the model to identify files with. Null means "use the model from Settings". */
  model: string | null
  /** Step 2: identifying the ticked files, one prompt per folder. */
  identifyStatus: IdentifyStatus
  /** Folders sent, and folders answered (or failed), so far. */
  identifyProgress: { done: number; total: number }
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
  /** Step 3: organising the ticked tracks into the new library. */
  organiseStatus: OrganiseStatus
  /** Tracks sent, and tracks done (or failed), so far. */
  organiseProgress: { done: number; total: number }
  /** Files put into the new library, from every run since the new library folder was chosen. */
  organisedFiles: OrganisedFile[]
  /** Files that couldn't be organised, and why. */
  organiseErrors: OrganisedFile[]
  /** Why a whole organise run failed (e.g. the server couldn't be reached), if it did. */
  organiseFailure: string | null
  /** Share of the width for each of the three columns. */
  columnSizes: number[]

  /** Sets the library folder and lists its files straight away. */
  setLibraryPath: (value: string) => void
  /** Ticks or unticks the given files. */
  setFilesSelected: (relativePaths: readonly string[], selected: boolean) => void
  /** Ticks or unticks the given identified tracks. */
  setTracksSelected: (relativePaths: readonly string[], selected: boolean) => void
  setModel: (value: string) => void
  /** Sends the ticked files to the LLM, one prompt per folder, adding to the earlier results. */
  identifySelected: () => Promise<void>
  /**
   * Forgets what the LLM identified for the ticked tracks, so they're sent to the LLM the next time
   * they're identified. They leave the Identify column, and their library files are no longer greyed out.
   */
  forgetSelected: () => Promise<void>
  setNewLibraryPath: (value: string) => void
  /**
   * Copies or moves the ticked tracks into the new library, writing their identified details into
   * their tags, adding to the earlier results. Moved files leave the library list.
   */
  organiseSelected: () => Promise<void>
  setColumnSizes: (sizes: number[]) => void
}

/** The scan in progress, so choosing another folder cancels it. */
let scanInProgress: AbortController | null = null
/** The identify run in progress, so a new run or another library folder cancels it. */
let identifyInProgress: AbortController | null = null
/** The organise run in progress, so another library folder cancels it. */
let organiseInProgress: AbortController | null = null

const noIdentifyResults = {
  identifyStatus: 'idle',
  identifyProgress: { done: 0, total: 0 },
  identifiedTracks: [],
  unidentifiedFiles: [],
  identifyErrors: [],
  forgetError: null,
  selectedTracks: new Set<string>(),
} satisfies Partial<OrganiseState>

const noOrganiseResults = {
  organiseStatus: 'idle',
  organiseProgress: { done: 0, total: 0 },
  organisedFiles: [],
  organiseErrors: [],
  organiseFailure: null,
} satisfies Partial<OrganiseState>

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

/** State for the Organise page. Kept when you leave the page, so your choices and layout are still there when you return. */
export const useOrganiseStore = create<OrganiseState>()((set, get) => ({
  libraryPath: '',
  scanStatus: 'idle',
  libraryFiles: [],
  libraryTruncated: false,
  scanError: null,
  selectedFiles: new Set(),
  model: null,
  ...noIdentifyResults,
  forgetting: false,
  newLibraryPath: '',
  ...noOrganiseResults,
  columnSizes: [1 / 3, 1 / 3, 1 / 3],

  setLibraryPath: (value) => {
    scanInProgress?.abort()
    identifyInProgress?.abort()
    organiseInProgress?.abort()
    set({
      libraryPath: value,
      scanStatus: 'scanning',
      libraryFiles: [],
      libraryTruncated: false,
      scanError: null,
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
  setTracksSelected: (relativePaths, selected) =>
    set((state) => ({ selectedTracks: withTicks(state.selectedTracks, relativePaths, selected) })),
  setModel: (value) => set({ model: value }),

  identifySelected: async () => {
    const { libraryPath, libraryFiles, selectedFiles, model } = get()
    const folders = selectedByFolder(libraryFiles, selectedFiles)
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
    const queue = [...folders]
    const work = async () => {
      for (let next = queue.shift(); next; next = queue.shift()) {
        const [folder, paths] = next
        try {
          const result = await identifyFiles(libraryPath, paths, model, controller.signal)
          if (controller.signal.aborted) return
          // A file identified again replaces its earlier result rather than appearing twice.
          const returned = new Set(result.tracks.map((track) => track.relativePath))
          set((s) => ({
            identifiedTracks: [...s.identifiedTracks.filter((track) => !returned.has(track.relativePath)), ...result.tracks],
            unidentifiedFiles: [...s.unidentifiedFiles, ...result.unidentified],
          }))
        } catch (error) {
          if (controller.signal.aborted) return
          const message = error instanceof Error ? error.message : 'Something went wrong'
          set((s) => ({ identifyErrors: [...s.identifyErrors, { folder, message }] }))
        }
        set((s) => ({ identifyProgress: { ...s.identifyProgress, done: s.identifyProgress.done + 1 } }))
      }
    }
    await Promise.all(Array.from({ length: Math.min(FOLDERS_AT_ONCE, folders.length) }, work))

    if (!controller.signal.aborted) set({ identifyStatus: 'done' })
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
      set({ forgetting: false, forgetError: error instanceof Error ? error.message : 'Something went wrong' })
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

  // The results are paths in the new library folder, so they no longer apply once it changes.
  setNewLibraryPath: (value) =>
    set((s) => (value === s.newLibraryPath ? {} : { newLibraryPath: value, ...noOrganiseResults })),

  organiseSelected: async () => {
    const { libraryPath, newLibraryPath, identifiedTracks, selectedTracks } = get()
    const tracks = identifiedTracks.filter((track) => selectedTracks.has(track.relativePath))
    if (tracks.length === 0 || !newLibraryPath) return

    organiseInProgress?.abort()
    const controller = new AbortController()
    organiseInProgress = controller
    const sent = new Set(tracks.map((track) => track.relativePath))
    set((s) => ({
      organiseStatus: 'organising',
      organiseProgress: { done: 0, total: tracks.length },
      organiseErrors: s.organiseErrors.filter((file) => !sent.has(file.relativePath)),
      organiseFailure: null,
    }))

    // One batch at a time: the files are copied one by one on the server anyway.
    for (let start = 0; start < tracks.length; start += TRACKS_PER_REQUEST) {
      const batch = tracks.slice(start, start + TRACKS_PER_REQUEST)
      try {
        const result = await organiseFiles(libraryPath, newLibraryPath, batch, controller.signal)
        if (controller.signal.aborted) return
        const done = result.files.filter((file) => file.error === null)
        const donePaths = done.map((file) => file.relativePath)
        const doneSet = new Set(donePaths)
        set((s) => ({
          organisedFiles: [...s.organisedFiles.filter((file) => !doneSet.has(file.relativePath)), ...done],
          organiseErrors: [...s.organiseErrors, ...result.files.filter((file) => file.error !== null)],
          // Organised tracks are unticked, so pressing the button again doesn't redo them.
          selectedTracks: withTicks(s.selectedTracks, donePaths, false),
          // Moved files aren't in the library folder any more.
          ...(result.copied
            ? {}
            : {
                libraryFiles: s.libraryFiles.filter((file) => !doneSet.has(file.relativePath)),
                selectedFiles: withTicks(s.selectedFiles, donePaths, false),
              }),
          organiseProgress: { ...s.organiseProgress, done: s.organiseProgress.done + batch.length },
        }))
      } catch (error) {
        if (controller.signal.aborted) return
        // The request itself failed, so the rest would too: stop and say why.
        set({ organiseFailure: error instanceof Error ? error.message : 'Something went wrong' })
        break
      }
    }

    if (!controller.signal.aborted) set({ organiseStatus: 'done' })
  },

  setColumnSizes: (sizes) => set({ columnSizes: sizes }),
}))
