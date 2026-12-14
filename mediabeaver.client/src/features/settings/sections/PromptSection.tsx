import { CheckboxField } from '../../../components/form/CheckboxField'
import { FormSection } from '../../../components/form/FormSection'
import { TextAreaField } from '../../../components/form/TextAreaField'
import { useDraftSection, useUpdateSection } from '../settingsStore'

export function PromptSection() {
  const prompt = useDraftSection('prompt')
  const updateSection = useUpdateSection()
  const update = (changes: Partial<typeof prompt>) => updateSection('prompt', changes)

  return (
    <FormSection title="Prompt" description="What the LLM is told when it identifies your files.">
      <CheckboxField
        label="Files in the same parent directory are from the same artist."
        checked={prompt.sameFolderSameArtist}
        onChange={(sameFolderSameArtist) => update({ sameFolderSameArtist })}
      />
      <CheckboxField
        label="Files in the same parent directory are from the same album."
        checked={prompt.sameFolderSameAlbum}
        onChange={(sameFolderSameAlbum) => update({ sameFolderSameAlbum })}
      />
      <TextAreaField
        label="Prompt"
        value={prompt.text}
        onChange={(text) => update({ text })}
        rows={7}
        maxLength={20000}
        required
        hint="The instructions sent to the LLM along with each batch of files."
      />
    </FormSection>
  )
}
