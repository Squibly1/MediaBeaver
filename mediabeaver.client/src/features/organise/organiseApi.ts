import { apiRequest } from '../../lib/apiClient'
import type { IdentifiedTrack } from './identifyApi'

// Mirrors MediaBeaver.Server/Services/Organise/LibraryOrganiser.cs.

export interface OrganisedFile {
  /** The file's path from the library folder, as it was sent. */
  relativePath: string
  /** Where it went, from the new library folder; null if it failed before a place was worked out. */
  newRelativePath: string | null
  /** Why it failed; null if it worked. */
  error: string | null
}

export interface OrganiseResult {
  /** True if the files were copied (the originals kept); false if they were moved. */
  copied: boolean
  files: OrganisedFile[]
}

/**
 * Copies or moves files into the new library and writes their identified details into their tags,
 * following the File System settings.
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
