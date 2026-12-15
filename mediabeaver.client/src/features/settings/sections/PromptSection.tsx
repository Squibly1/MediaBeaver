import { CheckboxField } from '../../../components/form/CheckboxField'
import { FormSection } from '../../../components/form/FormSection'
import { TextAreaField } from '../../../components/form/TextAreaField'
import { Button } from '../../../components/ui/Button'
import { useDefaultSection, useDraftSection, useUpdateSection } from '../settingsStore'

/** Must match PromptSettings.FilePathsPlaceholder on the server. */
const FILE_PATHS_PLACEHOLDER = '{FilePaths}'

export function PromptSection() {
  const prompt = useDraftSection('prompt')
  const updateSection = useUpdateSection()
  const defaults = useDefaultSection('prompt')
  const update = (changes: Partial<typeof prompt>) => updateSection('prompt', changes)

  return (
    <FormSection title="Prompt" description="What the LLM is told when it identifies your files.">
      <CheckboxField
        label="Add files that share the same directory to the same prompt."
        hint="Use this option if files that share the same directory are related (from the same album and or band for example). This option will speed up your prompts and reduce cost. "
        checked={prompt.groupFilesByFolder}
        onChange={(groupFilesByFolder) => update({ groupFilesByFolder })}
      />
      <TextAreaField
        label="System prompt"
        value={prompt.systemPrompt}
        onChange={(systemPrompt) => update({ systemPrompt })}
        rows={16}
        maxLength={20000}
        required
        hint={
          <>
            Sets the LLM's role and ground rules. Sent once, ahead of every request.{' '}
            <ResetLink
              onReset={() => update({ systemPrompt: defaults.systemPrompt })}
            />
          </>
        }
      />
      <TextAreaField
        label="User prompt"
        value={prompt.userPrompt}
        onChange={(userPrompt) => update({ userPrompt })}
        rows={3}
        maxLength={20000}
        required
        hint={
          <>
            <code>{FILE_PATHS_PLACEHOLDER}</code> is a placeholder for the file paths being processed in the prompt.{' '}
            <ResetLink
              onReset={() => update({ userPrompt: defaults.userPrompt })}
            />
          </>
        }
      />
    </FormSection>
  )
}

/** Puts a prompt back to its default text. */
function ResetLink({ onReset }: { onReset: () => void }) {
  return (
    <Button variant="link" onClick={onReset}>
      Reset prompt
    </Button>
  )
}
