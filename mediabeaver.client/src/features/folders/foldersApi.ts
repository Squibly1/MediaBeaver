import { apiRequest } from '../../lib/apiClient'

// Mirrors MediaBeaver.Server/Services/Folders/FolderBrowser.cs.

export type FolderKind = 'Drive' | 'Place' | 'Folder'

export interface FolderEntry {
  name: string
  path: string
  kind: FolderKind
}

export interface FolderListing {
  /** The folder listed, or null for the top level (drives and well-known folders). */
  path: string | null
  /** The folder above, or null when going up leads to the top level. */
  parent: string | null
  folders: FolderEntry[]
}

/** Lists the subfolders of a folder on the server. A blank path lists the top level. */
export const fetchFolders = (path: string) =>
  apiRequest<FolderListing>(path ? `/api/folders?path=${encodeURIComponent(path)}` : '/api/folders')
