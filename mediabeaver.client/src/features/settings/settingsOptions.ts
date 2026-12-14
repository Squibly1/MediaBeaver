import type { SelectOption } from '../../components/form/SelectField'
import type { ReasoningEffort } from './settingsTypes'

/** Models offered in the Model dropdown: Claude's current models, cheapest first. */
export const modelOptions: readonly SelectOption[] = [
  { value: 'claude-haiku-5-5', label: 'Claude Haiku 5.5 · fastest, lowest cost' },
  { value: 'claude-sonnet-5-5', label: 'Claude Sonnet 5.5 · balance of speed and capability' },
  { value: 'claude-opus-5-5', label: 'Claude Opus 5.5 · highly capable' },
  { value: 'claude-fable-5-2', label: 'Claude Fable 5.2 · most capable, highest cost' },
]

export const effortOptions: readonly SelectOption<ReasoningEffort>[] = [
  { value: 'Low', label: 'Low · quickest and cheapest' },
  { value: 'Medium', label: 'Medium · recommended' },
  { value: 'High', label: 'High · more thorough' },
  { value: 'Max', label: 'Max · most thorough, slowest' },
]

export const MAX_RETRIES_LIMIT = 10
