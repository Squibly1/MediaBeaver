// Mirrors the server's settings records (MediaBeaver.Server/Services/Settings/UserSettings.cs).

export type ReasoningEffort = 'Low' | 'Medium' | 'High' | 'Max'

export interface ConnectionSettings {
  model: string
  effort: ReasoningEffort
  maxRetries: number
}

export interface PromptSettings {
  groupFilesByFolder: boolean
  systemPrompt: string
  userPrompt: string
}

export interface PathSettings {
  defaultLibraryFolder: string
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
  /** The default settings, for resetting fields. */
  defaults: UserSettings
}

/** PUT api/settings body. Leave apiKey out to keep the saved key, or send a new one. */
export interface UpdateSettingsRequest {
  settings: UserSettings
  apiKey?: string
}
