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

/** Identifies one folder's files: the server sends them to the LLM in a single prompt. */
export const identifyFiles = (
  libraryPath: string,
  relativePaths: string[],
  model: string | null,
  signal?: AbortSignal,
) =>
  apiRequest<IdentifyResult>('/api/identify', {
    method: 'POST',
    body: JSON.stringify({ libraryPath, relativePaths, model }),
    signal,
  })
