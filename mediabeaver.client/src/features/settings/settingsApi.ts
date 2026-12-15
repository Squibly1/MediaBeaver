import { apiRequest } from '../../lib/apiClient'
import type { SettingsSnapshot, UpdateSettingsRequest } from './settingsTypes'

export const fetchSettings = () => apiRequest<SettingsSnapshot>('/api/settings')

export const saveSettings = (request: UpdateSettingsRequest) =>
  apiRequest<SettingsSnapshot>('/api/settings', { method: 'PUT', body: JSON.stringify(request) })

/** The saved API key, decrypted. Only fetched when the user clicks Show. */
export const fetchApiKey = () => apiRequest<{ apiKey: string | null }>('/api/settings/api-key')
