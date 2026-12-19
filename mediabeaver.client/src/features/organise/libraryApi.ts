import { apiRequest } from '../../lib/apiClient'
import type { IdentifiedTrack } from './identifyApi'
import type { DeletedFile } from './organiseApi'

// Mirrors MediaBeaver.Server/Services/Library/LibraryScanner.cs and Controllers/LibraryController.cs.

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
  /** What the LLM identified before for any of the files, so they needn't be sent again. */
  identified: IdentifiedTrack[]
}

/** Lists every file in a library folder and its subfolders. */
export const fetchLibraryFiles = (path: string, signal?: AbortSignal) =>
  apiRequest<LibraryListing>(`/api/library/files?path=${encodeURIComponent(path)}`, { signal })

/**
 * Deletes files from the library, and any folders that leaves empty. What the LLM identified for them stays
 * remembered, so if they come back they needn't be sent again.
 */
export const deleteLibraryFiles = (libraryPath: string, relativePaths: string[]) =>
  apiRequest<{ files: DeletedFile[] }>('/api/library/delete', {
    method: 'POST',
    body: JSON.stringify({ libraryPath, relativePaths }),
  })
