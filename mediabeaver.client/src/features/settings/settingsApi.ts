import { apiRequest } from '../../lib/apiClient'
import type { SettingsSnapshot, UpdateSettingsRequest } from './settingsTypes'

export const fetchSettings = () => apiRequest<SettingsSnapshot>('/api/settings')

export const saveSettings = (request: UpdateSettingsRequest) =>
  apiRequest<SettingsSnapshot>('/api/settings', { method: 'PUT', body: JSON.stringify(request) })
