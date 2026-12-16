// Mirrors the server's settings records (MediaBeaver.Server/Services/Settings/UserSettings.cs).

export type ReasoningEffort = 'Low' | 'Medium' | 'High' | 'Max'

export interface ConnectionSettings {
  model: string
  effort: ReasoningEffort
  maxRetries: number
}

export interface PromptSettings {
  systemPrompt: string
  userPrompt: string
}

export interface FileSystemSettings {
  /** Extensions of the files treated as music, separated by commas. */
  musicFileExtensions: string
  /** True to list only music files on the Organise page; false to list every file. */
  onlyShowMusicFiles: boolean
  /** True to copy files into the new library and leave the originals; false to move them. */
  copyFiles: boolean
  clearMetadataTags: boolean
  /** "Single disc file structure": the pattern for tracks on a single-disc album. */
  newLibraryStructure: string
  /** "Multi disc file structure": the pattern for tracks on an album with more than one disc. */
  multiDiscLibraryStructure: string
}

export interface UserSettings {
  connection: ConnectionSettings
  prompt: PromptSettings
  fileSystem: FileSystemSettings
}

/** GET/PUT api/settings reply. The API key itself is never sent to the browser. */
export interface SettingsSnapshot {
  settings: UserSettings
  hasApiKey: boolean
  /** The default settings, for resetting fields. */
  defaults: UserSettings
}

/** PUT api/settings body. Leave apiKey out to keep the saved key, or send a new one. */
export interface UpdateSettingsRequest {
  settings: UserSettings
  apiKey?: string
}
