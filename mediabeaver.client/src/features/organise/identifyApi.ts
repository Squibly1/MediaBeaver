import { apiRequest } from '../../lib/apiClient'

// Mirrors MediaBeaver.Server/Services/Identify/TrackIdentifier.cs.

export interface IdentifiedTrack {
  /** The file's path from the library folder, as it was sent. */
  relativePath: string
  title: string
  artist: string
  album: string
  albumArtist: string
  trackNumber: string
  /** Blank if the LLM didn't know. */
  trackTotal: string
  discNumber: string
  /** Blank if the LLM didn't know. */
  discTotal: string
  /** A year or a full date, as the LLM gave it. */
  year: string
  genre: string
  /** True for a various-artists compilation. */
  compilation: boolean
  /** 0 to 1: how likely every field is right. */
  confidence: number
}

export interface IdentifyResult {
  /** The model that identified the files. */
  model: string
  tracks: IdentifiedTrack[]
  /** Files the LLM left out of its reply. */
  unidentified: string[]
}

/**
 * Identifies one folder's files: the server sends them to the LLM in a single prompt, with the model chosen in Settings. With `refresh`, files it
 * identified before are sent again too, rather than answered from what the server remembers.
 */
export const identifyFiles = (
  libraryPath: string,
  relativePaths: string[],
  refresh: boolean,
  signal?: AbortSignal,
) =>
  apiRequest<IdentifyResult>('/api/identify', {
    method: 'POST',
    body: JSON.stringify({ libraryPath, relativePaths, refresh }),
    signal,
  })

/**
 * Forgets what the LLM identified for the files, so the next time they're identified they're sent to
 * the LLM again rather than answered from what was remembered.
 */
export const forgetIdentifiedTracks = (relativePaths: string[]) =>
  apiRequest<{ forgotten: number }>('/api/identify/forget', {
    method: 'POST',
    body: JSON.stringify({ relativePaths }),
  })
