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
        label="Show music files only"
        hint="When you choose a library folder on the Organise page, only files with the music file extensions above are listed. Uncheck to list every file, such as cover images and playlists."
        checked={fileSystem.onlyShowMusicFiles}
        onChange={(onlyShowMusicFiles) => update({ onlyShowMusicFiles })}
      />
      <CheckboxField
        label="Copy files"
        hint="Organising copies each file into the new library and leaves the original untouched. Uncheck to move files instead, which removes them from your library folder once they're safely in the new one."
        checked={fileSystem.copyFiles}
        onChange={(copyFiles) => update({ copyFiles })}
      />
      <CheckboxField
        label="Delete existing metadata tags"
        hint="Before writing the identified details, organising deletes every tag already in the file, including genre, comments and embedded cover art. Uncheck to keep the other tags and replace only the identified fields."
        checked={fileSystem.clearMetadataTags}
        onChange={(clearMetadataTags) => update({ clearMetadataTags })}
      />
      <TextField
        label="Single disc file structure"
        value={fileSystem.newLibraryStructure}
        onChange={(newLibraryStructure) => update({ newLibraryStructure })}
        placeholder="{Artist}\{Album} ({Year})\{TrackNumber} {Title}"
        required
        mono
        spellCheck={false}
        hint={
          <>
            The folders and file name each track gets in the new library, for albums with one disc. Placeholders:{' '}
            <code>{'{Band}'}</code> (the album artist, or the artist) <code>{'{Artist}'}</code>{' '}
            <code>{'{Album}'}</code> <code>{'{Year}'}</code> <code>{'{TrackNumber}'}</code>{' '}
            <code>{'{DiscNumber}'}</code> <code>{'{Title}'}</code>. Separate folders with <code>\</code>. Files keep
            their extension.
          </>
        }
      />
      <TextField
        label="Multi disc file structure"
        value={fileSystem.multiDiscLibraryStructure}
        onChange={(multiDiscLibraryStructure) => update({ multiDiscLibraryStructure })}
        placeholder="{Artist}\{Album} ({Year})\Disk {DiscNumber}\{TrackNumber} {Title}"
        required
        mono
        spellCheck={false}
        hint={
          <>
            Used instead for albums with more than one disc. Same placeholders as above. Include{' '}
            <code>{'{DiscNumber}'}</code> so tracks with the same number on different discs don't clash, as a{' '}
            <code>{'Disc {DiscNumber}'}</code> folder or a prefix like <code>{'{DiscNumber}-{TrackNumber}'}</code>.
          </>
        }
      />
    </FormSection>
  )
}
