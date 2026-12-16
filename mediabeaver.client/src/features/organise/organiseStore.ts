import { create } from 'zustand'
import { identifyFiles, type IdentifiedTrack } from './identifyApi'
import { fetchLibraryFiles, type LibraryFile } from './libraryApi'

type ScanStatus = 'idle' | 'scanning' | 'ready' | 'error'
type IdentifyStatus = 'idle' | 'identifying' | 'done'

/** How many folders are sent to the LLM at once. More is faster, but runs into rate limits sooner. */
const FOLDERS_AT_ONCE = 3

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
  /** Step 2: the model to identify files with. Null means "use the model from Settings". */
  model: string | null
  /** Step 2: identifying the ticked files, one prompt per folder. */
  identifyStatus: IdentifyStatus
  /** Folders sent, and folders answered (or failed), so far. */
  identifyProgress: { done: number; total: number }
  /** What the LLM identified, from every run since the library folder was chosen. */
  identifiedTracks: IdentifiedTrack[]
  /** Files the LLM left out of its replies, by relative path. */
  unidentifiedFiles: string[]
  /** Folders whose prompt failed, and why. */
  identifyErrors: IdentifyError[]
  /** Step 3: where organised files go. */
  newLibraryPath: string
  /** Share of the width for each of the three columns. */
  columnSizes: number[]

  /** Sets the library folder and lists its files straight away. */
  setLibraryPath: (value: string) => void
  /** Ticks or unticks the given files. */
  setFilesSelected: (relativePaths: readonly string[], selected: boolean) => void
  setModel: (value: string) => void
  /** Sends the ticked files to the LLM, one prompt per folder, adding to the earlier results. */
  identifySelected: () => Promise<void>
  setNewLibraryPath: (value: string) => void
  setColumnSizes: (sizes: number[]) => void
}

/** The scan in progress, so choosing another folder cancels it. */
let scanInProgress: AbortController | null = null
/** The identify run in progress, so a new run or another library folder cancels it. */
let identifyInProgress: AbortController | null = null

const noIdentifyResults = {
  identifyStatus: 'idle',
  identifyProgress: { done: 0, total: 0 },
  identifiedTracks: [],
  unidentifiedFiles: [],
  identifyErrors: [],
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
  newLibraryPath: '',
  columnSizes: [1 / 3, 1 / 3, 1 / 3],

  setLibraryPath: (value) => {
    scanInProgress?.abort()
    identifyInProgress?.abort()
    set({
      libraryPath: value,
      scanStatus: 'scanning',
      libraryFiles: [],
      libraryTruncated: false,
      scanError: null,
      selectedFiles: new Set(),
      ...noIdentifyResults,
    })

    const controller = new AbortController()
    scanInProgress = controller
    fetchLibraryFiles(value, controller.signal).then(
      ({ files, truncated }) => {
        if (controller.signal.aborted) return
        set({ scanStatus: 'ready', libraryFiles: files, libraryTruncated: truncated })
      },
      (error: unknown) => {
        if (controller.signal.aborted) return // replaced by a newer scan
        set({ scanStatus: 'error', scanError: error instanceof Error ? error.message : 'Something went wrong' })
      },
    )
  },
  setFilesSelected: (relativePaths, selected) =>
    set((state) => {
      const next = new Set(state.selectedFiles)
      for (const path of relativePaths) {
        if (selected) next.add(path)
        else next.delete(path)
      }
      return { selectedFiles: next }
    }),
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

  setNewLibraryPath: (value) => set({ newLibraryPath: value }),
  setColumnSizes: (sizes) => set({ columnSizes: sizes }),
}))
