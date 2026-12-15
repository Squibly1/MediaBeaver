import { Eye, EyeOff } from 'lucide-react'
import { FormSection } from '../../../components/form/FormSection'
import { NumberField } from '../../../components/form/NumberField'
import { SelectField } from '../../../components/form/SelectField'
import { TextField } from '../../../components/form/TextField'
import formStyles from '../../../components/form/form.module.css'
import { effortOptions, MAX_RETRIES_LIMIT, modelOptions } from '../settingsOptions'
import { useDraftSection, useSettingsStore, useUpdateSection } from '../settingsStore'

export function ConnectionSection() {
  const connection = useDraftSection('connection')
  const updateSection = useUpdateSection()
  const update = (changes: Partial<typeof connection>) => updateSection('connection', changes)

  return (
    <FormSection title="Connection settings" description="Which LLM identifies your music, and how.">
      <SelectField
        label="Model"
        value={connection.model}
        options={modelOptions}
        onChange={(model) => update({ model })}
        hint="Haiku is plenty for most libraries. Larger models cost more per file."
        half
      />
      <ApiKeyField />
      <SelectField
        label="Effort"
        value={connection.effort}
        options={effortOptions}
        onChange={(effort) => update({ effort })}
        hint="How hard the model thinks about each request. Higher effort uses more tokens."
        half
      />
      <NumberField
        label="Retries"
        value={connection.maxRetries}
        onChange={(maxRetries) => update({ maxRetries })}
        min={0}
        max={MAX_RETRIES_LIMIT}
        required
        hint={`How many times to retry a failed request (0–${MAX_RETRIES_LIMIT}).`}
        half
      />
    </FormSection>
  )
}

/** The saved key isn't loaded with the page. It's fetched from the server only when the user clicks Show. */
function ApiKeyField() {
  const hasApiKey = useSettingsStore((s) => s.hasApiKey)
  const apiKeyInput = useSettingsStore((s) => s.apiKeyInput)
  const setApiKeyInput = useSettingsStore((s) => s.setApiKeyInput)
  const showKey = useSettingsStore((s) => s.showApiKey)
  const toggleShowApiKey = useSettingsStore((s) => s.toggleShowApiKey)

  const hint = hasApiKey
    ? 'A key is saved (stored encrypted). Leave blank to keep it, or type a new one to replace it.'
    : 'Create a key at platform.claude.com. It is stored encrypted on the server.'

  return (
    <TextField
      label="API key"
      type={showKey ? 'text' : 'password'}
      value={apiKeyInput}
      onChange={setApiKeyInput}
      placeholder={hasApiKey ? '••••••••••••  (saved)' : 'sk-ant-...'}
      required={!hasApiKey}
      autoComplete="new-password"
      spellCheck={false}
      hint={hint}
      half
      endAdornment={
        <button
          type="button"
          className={formStyles.iconButton}
          onClick={() => void toggleShowApiKey()}
          aria-label={showKey ? 'Hide API key' : 'Show API key'}
          aria-pressed={showKey}
          title={showKey ? 'Hide key' : 'Show key'}
        >
          {showKey ? <EyeOff size={18} aria-hidden /> : <Eye size={18} aria-hidden />}
        </button>
      }
    />
  )
}
