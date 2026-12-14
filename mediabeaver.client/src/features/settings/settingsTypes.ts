// Mirrors the server's settings records (MediaBeaver.Server/Services/Settings/UserSettings.cs).

export type ReasoningEffort = 'Low' | 'Medium' | 'High' | 'Max'

export interface ConnectionSettings {
  model: string
  effort: ReasoningEffort
  maxRetries: number
}

export interface PromptSettings {
  sameFolderSameArtist: boolean
  sameFolderSameAlbum: boolean
  text: string
}

export interface PathSettings {
  libraryFolder: string
  newLibraryFolder: string
  desiredStructure: string
}

export interface UserSettings {
  connection: ConnectionSettings
  prompt: PromptSettings
  paths: PathSettings
}

/** GET/PUT api/settings reply. The API key itself is never sent to the browser. */
export interface SettingsSnapshot {
  settings: UserSettings
  hasApiKey: boolean
}

/** PUT api/settings body. Leave apiKey out to keep the saved key, send "" to remove it. */
export interface UpdateSettingsRequest {
  settings: UserSettings
  apiKey?: string
}
