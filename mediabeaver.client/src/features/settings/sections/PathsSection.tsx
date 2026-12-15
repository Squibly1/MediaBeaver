import { FormSection } from '../../../components/form/FormSection'
import { TextField } from '../../../components/form/TextField'
import { useDraftSection, useUpdateSection } from '../settingsStore'

export function PathsSection() {
  const paths = useDraftSection('paths')
  const updateSection = useUpdateSection()
  const update = (changes: Partial<typeof paths>) => updateSection('paths', changes)

  return (
    <FormSection title="Paths" description="Where your music is, and how organised files are laid out.">
      <TextField
        label="Default library folder"
        value={paths.defaultLibraryFolder}
        onChange={(defaultLibraryFolder) => update({ defaultLibraryFolder })}
        placeholder="D:\Music"
        required
        mono
        spellCheck={false}
        hint="The root folder of your existing music library, as seen by the server."
      />
      <TextField
        label="Desired structure"
        value={paths.desiredStructure}
        onChange={(desiredStructure) => update({ desiredStructure })}
        placeholder="{Band}\{Album}({Year})\{TrackNumber}{Title}"
        required
        mono
        spellCheck={false}
        hint={
          <>
            Folder and file name pattern. Placeholders: <code>{'{Band}'}</code> <code>{'{Album}'}</code>{' '}
            <code>{'{Year}'}</code> <code>{'{TrackNumber}'}</code> <code>{'{Title}'}</code>. Separate folders with{' '}
            <code>\</code>.
          </>
        }
      />
    </FormSection>
  )
}
