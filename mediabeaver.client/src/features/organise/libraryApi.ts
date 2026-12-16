import { apiRequest } from '../../lib/apiClient'

// Mirrors MediaBeaver.Server/Services/Library/LibraryScanner.cs.

export interface LibraryFile {
  /** The file's path from the library folder, e.g. ACDC\Back In Black\Hells Bells.mp3. */
  relativePath: string
  /** The folder it's in, from the library folder, e.g. \ACDC\Back In Black (just \ for the library folder itself). */
  folder: string
  /** The file name, e.g. Hells Bells.mp3. */
  name: string
  /** Its extension is one of the music file extensions from Settings. */
  isMusic: boolean
}

export interface LibraryListing {
  path: string
  /** Sorted by folder, then name, so each folder's files are together. */
  files: LibraryFile[]
  /** True when the library has more files than the server's limit and only the first ones are listed. */
  truncated: boolean
}

/** Lists every file in a library folder and its subfolders. */
export const fetchLibraryFiles = (path: string, signal?: AbortSignal) =>
  apiRequest<LibraryListing>(`/api/library/files?path=${encodeURIComponent(path)}`, { signal })
