import { FormSection } from '../../../components/form/FormSection'
import { NumberField } from '../../../components/form/NumberField'
import { SelectField } from '../../../components/form/SelectField'
import { TextField } from '../../../components/form/TextField'
import { Button } from '../../../components/ui/Button'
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

/** The key is write-only: the page shows whether one is saved, but never the key itself. */
function ApiKeyField() {
  const hasApiKey = useSettingsStore((s) => s.hasApiKey)
  const apiKeyInput = useSettingsStore((s) => s.apiKeyInput)
  const removeApiKey = useSettingsStore((s) => s.removeApiKey)
  const setApiKeyInput = useSettingsStore((s) => s.setApiKeyInput)
  const setRemoveApiKey = useSettingsStore((s) => s.setRemoveApiKey)

  const hint = removeApiKey ? (
    <>
      The saved key will be removed when you save.{' '}
      <Button variant="link" onClick={() => setRemoveApiKey(false)}>
        Undo
      </Button>
    </>
  ) : hasApiKey ? (
    <>
      A key is saved (stored encrypted). Leave blank to keep it.{' '}
      <Button variant="link" onClick={() => setRemoveApiKey(true)}>
        Remove saved key
      </Button>
    </>
  ) : (
    'Create a key at platform.claude.com. It is stored encrypted on the server.'
  )

  return (
    <TextField
      label="API key"
      type="password"
      value={apiKeyInput}
      onChange={setApiKeyInput}
      placeholder={hasApiKey && !removeApiKey ? '••••••••••••  (saved)' : 'sk-ant-...'}
      autoComplete="new-password"
      spellCheck={false}
      hint={hint}
      half
    />
  )
}
