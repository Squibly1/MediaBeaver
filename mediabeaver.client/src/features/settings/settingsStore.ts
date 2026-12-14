import { create } from 'zustand'
import { ApiError } from '../../lib/apiClient'
import { fetchSettings, saveSettings } from './settingsApi'
import type { UpdateSettingsRequest, UserSettings } from './settingsTypes'

type LoadStatus = 'idle' | 'loading' | 'ready' | 'error'
type SaveStatus = 'idle' | 'saving' | 'saved' | 'error'
type SectionKey = keyof UserSettings

interface SettingsState {
  loadStatus: LoadStatus
  loadError: string | null
  /** Settings as last loaded from or saved to the server. */
  saved: UserSettings | null
  /** Settings as currently edited on the page. Kept when you leave the page, so edits aren't lost. */
  draft: UserSettings | null
  hasApiKey: boolean
  /** A new API key typed by the user. Empty means "keep the saved key". */
  apiKeyInput: string
  /** The user asked to remove the saved key on the next save. */
  removeApiKey: boolean
  saveStatus: SaveStatus
  saveErrors: string[]

  load: () => Promise<void>
  updateSection: <K extends SectionKey>(section: K, changes: Partial<UserSettings[K]>) => void
  setApiKeyInput: (value: string) => void
  setRemoveApiKey: (remove: boolean) => void
  discardChanges: () => void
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
  hasApiKey: false,
  apiKeyInput: '',
  removeApiKey: false,
  saveStatus: 'idle',
  saveErrors: [],

  load: async () => {
    // Already loaded (or loading): keep any unsaved edits.
    if (get().loadStatus === 'loading' || get().loadStatus === 'ready') return

    set({ loadStatus: 'loading', loadError: null })
    try {
      const { settings, hasApiKey } = await fetchSettings()
      set({ loadStatus: 'ready', saved: settings, draft: settings, hasApiKey })
    } catch (error) {
      set({ loadStatus: 'error', loadError: errorMessages(error)[0] })
    }
  },

  updateSection: (section, changes) => {
    const draft = get().draft
    if (!draft) return
    set({ draft: { ...draft, [section]: { ...draft[section], ...changes } }, saveStatus: 'idle', saveErrors: [] })
  },

  setApiKeyInput: (value) => set({ apiKeyInput: value, removeApiKey: false, saveStatus: 'idle', saveErrors: [] }),

  setRemoveApiKey: (remove) => set({ removeApiKey: remove, apiKeyInput: '', saveStatus: 'idle', saveErrors: [] }),

  discardChanges: () =>
    set((state) => ({ draft: state.saved, apiKeyInput: '', removeApiKey: false, saveStatus: 'idle', saveErrors: [] })),

  save: async () => {
    const { draft, apiKeyInput, removeApiKey } = get()
    if (!draft) return

    const request: UpdateSettingsRequest = { settings: draft }
    if (removeApiKey) request.apiKey = ''
    else if (apiKeyInput.trim()) request.apiKey = apiKeyInput.trim()

    set({ saveStatus: 'saving', saveErrors: [] })
    try {
      const { settings, hasApiKey } = await saveSettings(request)
      set({ saved: settings, draft: settings, hasApiKey, apiKeyInput: '', removeApiKey: false, saveStatus: 'saved' })
    } catch (error) {
      set({ saveStatus: 'error', saveErrors: errorMessages(error) })
    }
  },
}))

/** The draft values of one section, for the section's form fields. Only call once settings have loaded. */
export const useDraftSection = <K extends SectionKey>(section: K): UserSettings[K] =>
  useSettingsStore((state) => state.draft![section])

export const useUpdateSection = () => useSettingsStore((state) => state.updateSection)

/** True when the page has edits that haven't been saved. */
export const useHasUnsavedChanges = () =>
  useSettingsStore(
    (state) =>
      state.apiKeyInput.trim() !== '' ||
      state.removeApiKey ||
      JSON.stringify(state.draft) !== JSON.stringify(state.saved),
  )
