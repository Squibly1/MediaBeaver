import { create } from 'zustand'
import { ApiError } from '../../lib/apiClient'
import { fetchApiKey, fetchSettings, saveSettings } from './settingsApi'
import { MAX_RETRIES_LIMIT } from './settingsOptions'
import type { UpdateSettingsRequest, UserSettings } from './settingsTypes'

type LoadStatus = 'idle' | 'loading' | 'ready' | 'error'
type SaveStatus = 'idle' | 'saving' | 'error'
type SectionKey = keyof UserSettings

interface SettingsState {
  loadStatus: LoadStatus
  loadError: string | null
  /** Settings as last loaded from or saved to the server. */
  saved: UserSettings | null
  /** Settings as currently edited on the page. Kept when you leave the page, so edits aren't lost. */
  draft: UserSettings | null
  /** The server's default settings, for the Reset links. */
  defaults: UserSettings | null
  hasApiKey: boolean
  /** What's in the API key box. Empty, or the same as revealedApiKey, means "keep the saved key". */
  apiKeyInput: string
  /** Whether the API key box shows its text. */
  showApiKey: boolean
  /** The saved key, once fetched for showing. Null until the user first clicks Show. */
  revealedApiKey: string | null
  saveStatus: SaveStatus
  saveErrors: string[]

  load: () => Promise<void>
  updateSection: <K extends SectionKey>(section: K, changes: Partial<UserSettings[K]>) => void
  setApiKeyInput: (value: string) => void
  toggleShowApiKey: () => Promise<void>
  save: () => Promise<void>
}

const errorMessages = (error: unknown): string[] =>
  error instanceof ApiError
    ? [error.message, ...error.details]
    : [error instanceof Error ? error.message : 'Something went wrong']

/**
 * State for the Settings page. Each section component reads and updates its own slice here
 * directly, so the page doesn't pass values and callbacks down through props.
 */
export const useSettingsStore = create<SettingsState>()((set, get) => ({
  loadStatus: 'idle',
  loadError: null,
  saved: null,
  draft: null,
  defaults: null,
  hasApiKey: false,
  apiKeyInput: '',
  showApiKey: false,
  revealedApiKey: null,
  saveStatus: 'idle',
  saveErrors: [],

  load: async () => {
    // Already loaded (or loading): keep any unsaved edits.
    if (get().loadStatus === 'loading' || get().loadStatus === 'ready') return

    set({ loadStatus: 'loading', loadError: null })
    try {
      const { settings, hasApiKey, defaults } = await fetchSettings()
      set({ loadStatus: 'ready', saved: settings, draft: settings, defaults, hasApiKey })
    } catch (error) {
      set({ loadStatus: 'error', loadError: errorMessages(error)[0] })
    }
  },

  updateSection: (section, changes) => {
    const draft = get().draft
    if (!draft) return
    set({ draft: { ...draft, [section]: { ...draft[section], ...changes } }, saveStatus: 'idle', saveErrors: [] })
  },

  setApiKeyInput: (value) => set({ apiKeyInput: value, saveStatus: 'idle', saveErrors: [] }),

  toggleShowApiKey: async () => {
    const { showApiKey, apiKeyInput, revealedApiKey, hasApiKey } = get()

    if (showApiKey) {
      // Hiding: clear the box again if it only holds the saved key, so the "(saved)" placeholder returns.
      set({ showApiKey: false, apiKeyInput: apiKeyInput === revealedApiKey ? '' : apiKeyInput })
      return
    }

    set({ showApiKey: true })
    if (apiKeyInput !== '' || !hasApiKey) return

    try {
      const key = revealedApiKey ?? (await fetchApiKey()).apiKey
      // Only fill the box if the user hasn't typed or hidden it while the key was loading.
      if (get().showApiKey && get().apiKeyInput === '') set({ revealedApiKey: key, apiKeyInput: key ?? '' })
      else set({ revealedApiKey: key })
    } catch (error) {
      set({ showApiKey: false, saveStatus: 'error', saveErrors: [`Couldn't show the saved key: ${errorMessages(error)[0]}`] })
    }
  },

  save: async () => {
    const { draft, apiKeyInput, revealedApiKey } = get()
    if (!draft) return

    const typedKey = apiKeyInput.trim()
    const isNewKey = typedKey !== '' && typedKey !== revealedApiKey
    const request: UpdateSettingsRequest = { settings: draft }
    if (isNewKey) request.apiKey = typedKey

    set({ saveStatus: 'saving', saveErrors: [] })
    try {
      const { settings, hasApiKey } = await saveSettings(request)
      const savedKey = isNewKey ? typedKey : revealedApiKey
      set({
        saved: settings,
        draft: settings,
        hasApiKey,
        revealedApiKey: savedKey,
        apiKeyInput: get().showApiKey ? (savedKey ?? '') : '',
        saveStatus: 'idle',
      })
    } catch (error) {
      set({ saveStatus: 'error', saveErrors: errorMessages(error) })
    }
  },
}))

/** The draft values of one section, for the section's form fields. Only call once settings have loaded. */
export const useDraftSection = <K extends SectionKey>(section: K): UserSettings[K] =>
  useSettingsStore((state) => state.draft![section])

export const useUpdateSection = () => useSettingsStore((state) => state.updateSection)

/** The default values of one section. Only call once settings have loaded. */
export const useDefaultSection = <K extends SectionKey>(section: K): UserSettings[K] =>
  useSettingsStore((state) => state.defaults![section])

/** True when the page has edits that haven't been saved. */
export const useHasUnsavedChanges = () =>
  useSettingsStore(
    (state) =>
      (state.apiKeyInput.trim() !== '' && state.apiKeyInput.trim() !== state.revealedApiKey) ||
      JSON.stringify(state.draft) !== JSON.stringify(state.saved),
  )

const isFilled = (value: string) => value.trim() !== ''

/**
 * True when every field has a value. The API key counts as filled when a key is already saved
 * (a blank box means "keep it").
 */
export const useAllFieldsFilled = () =>
  useSettingsStore(({ draft, hasApiKey, apiKeyInput }) => {
    if (!draft) return false
    const { connection, prompt, fileSystem } = draft
    const hasKey = hasApiKey || isFilled(apiKeyInput)
    return (
      hasKey &&
      isFilled(connection.model) &&
      Number.isInteger(connection.maxRetries) &&
      connection.maxRetries >= 0 &&
      connection.maxRetries <= MAX_RETRIES_LIMIT &&
      isFilled(prompt.systemPrompt) &&
      isFilled(prompt.userPrompt) &&
      isFilled(fileSystem.musicFileExtensions) &&
      isFilled(fileSystem.newLibraryStructure) &&
      isFilled(fileSystem.multiDiscLibraryStructure)
    )
  })
