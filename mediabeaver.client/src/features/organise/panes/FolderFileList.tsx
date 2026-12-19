import { useMemo } from 'react'
import {
  File as PlainFile, // renamed so it doesn't hide the browser's File type
  FileMusic,
  Folder,
} from 'lucide-react'
import { TruncatedText } from '../../../components/ui/TruncatedText'
import type { LibraryFile } from '../libraryApi'
import { RowCheckbox } from './paneParts'
import styles from './panes.module.css'

/** Splits the files into one group per folder. The server sorts by folder, so each folder's files arrive together. */
function groupByFolder(files: readonly LibraryFile[]) {
  const groups: { folder: string; files: LibraryFile[] }[] = []
  for (const file of files) {
    const last = groups.at(-1)
    if (last?.folder === file.folder) last.files.push(file)
    else groups.push({ folder: file.folder, files: [file] })
  }
  return groups
}

/**
 * A row for each folder, with the files in it indented below. Tick files, or a whole folder.
 * @param isGreyedOut Files to grey out (e.g. library files already identified); a folder is greyed out when all its files are.
 */
export function FolderFileList({
  files,
  selected,
  onChange,
  isGreyedOut = () => false,
  label,
}: {
  files: readonly LibraryFile[]
  selected: ReadonlySet<string>
  onChange: (relativePaths: readonly string[], selected: boolean) => void
  isGreyedOut?: (relativePath: string) => boolean
  label: string
}) {
  const folders = useMemo(() => groupByFolder(files), [files])

  return (
    <ul className={styles.rows} aria-label={label}>
      {folders.map(({ folder, files: folderFiles }) => {
        const paths = folderFiles.map((file) => file.relativePath)
        const selectedCount = paths.filter((path) => selected.has(path)).length
        const allGreyedOut = paths.every(isGreyedOut)
        return (
          <li key={folder}>
            <label className={`${styles.row} ${allGreyedOut ? styles.processed : ''}`}>
              <RowCheckbox
                checked={selectedCount === paths.length}
                indeterminate={selectedCount > 0 && selectedCount < paths.length}
                onChange={(tick) => onChange(paths, tick)}
              />
              <Folder size={16} className={styles.rowIcon} aria-hidden />
              <TruncatedText className={styles.rowText}>{folder}</TruncatedText>
            </label>
            <ul className={styles.rows}>
              {folderFiles.map((file) => {
                const FileIcon = file.isMusic ? FileMusic : PlainFile
                return (
                  <li key={file.relativePath}>
                    <label
                      className={`${styles.row} ${styles.fileRow} ${isGreyedOut(file.relativePath) ? styles.processed : ''}`}
                    >
                      <RowCheckbox
                        checked={selected.has(file.relativePath)}
                        onChange={(tick) => onChange([file.relativePath], tick)}
                      />
                      <FileIcon
                        size={16}
                        className={`${styles.rowIcon} ${file.isMusic ? styles.musicIcon : ''}`}
                        aria-label={file.isMusic ? 'Music file' : 'Other file'}
                      />
                      <TruncatedText className={styles.rowText}>{file.name}</TruncatedText>
                    </label>
                  </li>
                )
              })}
            </ul>
          </li>
        )
      })}
    </ul>
  )
}
