import { FormSection } from '../../../components/form/FormSection'
import { TextField } from '../../../components/form/TextField'
import { useDraftSection, useUpdateSection } from '../settingsStore'

export function PathsSection() {
  const paths = useDraftSection('paths')
  const updateSection = useUpdateSection()
  const update = (changes: Partial<typeof paths>) => updateSection('paths', changes)

  return (
    <FormSection title="Paths" description="Where your music is, and where the organised copy goes.">
      <TextField
        label="Library folder"
        value={paths.libraryFolder}
        onChange={(libraryFolder) => update({ libraryFolder })}
        placeholder="D:\Music"
        mono
        spellCheck={false}
        hint="The root folder of your existing music library, as seen by the server."
      />
      <TextField
        label="New library folder"
        value={paths.newLibraryFolder}
        onChange={(newLibraryFolder) => update({ newLibraryFolder })}
        placeholder="D:\Music (organised)"
        mono
        spellCheck={false}
        hint="Where files are moved once they have been organised."
      />
      <TextField
        label="Desired structure"
        value={paths.desiredStructure}
        onChange={(desiredStructure) => update({ desiredStructure })}
        placeholder="{Band}\{Album}({year})\{TrackNumber}{Song}"
        mono
        spellCheck={false}
        hint={
          <>
            Folder and file name pattern. Placeholders: <code>{'{Band}'}</code> <code>{'{Album}'}</code>{' '}
            <code>{'{year}'}</code> <code>{'{TrackNumber}'}</code> <code>{'{Song}'}</code>. Separate folders with{' '}
            <code>\</code>.
          </>
        }
      />
    </FormSection>
  )
}
