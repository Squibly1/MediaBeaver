import { CheckboxField } from '../../../components/form/CheckboxField'
import { FormSection } from '../../../components/form/FormSection'
import { TextField } from '../../../components/form/TextField'
import { useDraftSection, useUpdateSection } from '../settingsStore'

export function FileSystemSection() {
  const fileSystem = useDraftSection('fileSystem')
  const updateSection = useUpdateSection()
  const update = (changes: Partial<typeof fileSystem>) => updateSection('fileSystem', changes)

  return (
    <FormSection title="File System" description="Which files are music, and how they're put into your new library.">
      <TextField
        label="Music file extensions"
        value={fileSystem.musicFileExtensions}
        onChange={(musicFileExtensions) => update({ musicFileExtensions })}
        placeholder=".mp3, .flac, .m4a"
        required
        mono
        spellCheck={false}
        hint="Files with these extensions are treated as music. Separate them with commas."
      />
      <CheckboxField
        label="Only show music files"
        hint="The Organise page lists only files with the extensions above. Uncheck to list every file."
        checked={fileSystem.onlyShowMusicFiles}
        onChange={(onlyShowMusicFiles) => update({ onlyShowMusicFiles })}
      />
      <CheckboxField
        label="Copy files to new library path"
        hint="Leaves your original files where they are. Uncheck to move them instead."
        checked={fileSystem.copyFiles}
        onChange={(copyFiles) => update({ copyFiles })}
      />
      <TextField
        label="New library structure"
        value={fileSystem.newLibraryStructure}
        onChange={(newLibraryStructure) => update({ newLibraryStructure })}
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
