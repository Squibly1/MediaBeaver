import { apiRequest } from '../../lib/apiClient'
import type { IdentifiedTrack } from './identifyApi'
import type { LibraryFile } from './libraryApi'

// Mirrors MediaBeaver.Server/Services/Organise/LibraryOrganiser.cs and Controllers/OrganiseController.cs.

export interface OrganisedFile {
  /** The file's path from the library folder, as it was sent. */
  relativePath: string
  /** Where it went, from the new library folder; null if it failed before a place was worked out. */
  newRelativePath: string | null
  /** Why it failed; null if it worked. */
  error: string | null
  /**
   * What kind of failure: its details couldn't be written into its tags (Metadata), another track in the same
   * organise goes to the same place so it was left out (Clash), or anything else (Other). Null if it worked.
   */
  errorKind: OrganiseErrorKind | null
}

export type OrganiseErrorKind = 'Metadata' | 'Clash' | 'Other'

export interface OrganiseResult {
  files: OrganisedFile[]
}

export interface NewLibraryListing {
  path: string
  /** Sorted by folder, then name, so each folder's files are together. */
  files: LibraryFile[]
  /** True when the new library has more files than the server's limit and only the first ones are listed. */
  truncated: boolean
}

export interface DeletedFile {
  /** The file's path from the new library folder, as it was sent. */
  relativePath: string
  /** Why it couldn't be deleted; null if it was. */
  error: string | null
}

/**
 * Copies files into the new library (the originals are kept) and writes their identified details into the copies'
 * tags, following the File System settings.
 */
export const organiseFiles = (
  libraryPath: string,
  newLibraryPath: string,
  tracks: IdentifiedTrack[],
  signal?: AbortSignal,
) =>
  apiRequest<OrganiseResult>('/api/organise', {
    method: 'POST',
    body: JSON.stringify({ libraryPath, newLibraryPath, tracks }),
    signal,
  })

/** Lists the files in the new library; empty if the folder doesn't exist yet. */
export const fetchNewLibraryFiles = (path: string, signal?: AbortSignal) =>
  apiRequest<NewLibraryListing>(`/api/organise/files?path=${encodeURIComponent(path)}`, { signal })

/** Deletes files from the new library, and any folders that leaves empty. */
export const deleteNewLibraryFiles = (newLibraryPath: string, relativePaths: string[]) =>
  apiRequest<{ files: DeletedFile[] }>('/api/organise/delete', {
    method: 'POST',
    body: JSON.stringify({ newLibraryPath, relativePaths }),
  })

export interface PlannedFile {
  /** The track's path from the library folder, as it was sent. */
  relativePath: string
  /** Where organising would put it, from the new library folder. */
  newRelativePath: string
}

/**
 * Where each track would go in the new library if it were organised now, following the file structure
 * settings. Nothing is touched; it tells which tracks are already in the new library.
 */
export const planNewPaths = (tracks: IdentifiedTrack[], signal?: AbortSignal) =>
  apiRequest<{ files: PlannedFile[] }>('/api/organise/plan', {
    method: 'POST',
    body: JSON.stringify({ tracks }),
    signal,
  })
