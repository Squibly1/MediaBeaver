import { useEffect, type ReactNode } from 'react'
import { FolderInput, FolderTree, ListMusic, Search, Sparkles, type LucideIcon } from 'lucide-react'
import { SelectField } from '../../components/form/SelectField'
import { ResizableColumns, type Column } from '../../components/layout/ResizableColumns'
import { IconButton } from '../../components/ui/IconButton'
import { PageHeader } from '../../components/ui/PageHeader'
import { StepHeading } from '../../components/ui/StepHeading'
import { FolderPathField } from '../folders/FolderPathField'
import { modelOptions } from '../settings/settingsOptions'
import { useSettingsStore } from '../settings/settingsStore'
import { useOrganiseStore } from './organiseStore'
import styles from './OrganisePage.module.css'

/**
 * The organise workflow, one column per step: 1) list the library's files, 2) identify them with
 * the LLM, 3) move the chosen files into the new library's folder structure.
 *
 * Fills the visible height: the heading and the header bars stay put, and the columns' content
 * scrolls below them.
 */
export function OrganisePage() {
  const columnSizes = useOrganiseStore((s) => s.columnSizes)
  const setColumnSizes = useOrganiseStore((s) => s.setColumnSizes)

  const columns: Column[] = [
    {
      id: 'library',
      header: <LibraryHeader />,
      content: (
        <EmptyState icon={ListMusic} title="Library contents">
          The music files found in your library path will appear here.
        </EmptyState>
      ),
    },
    {
      id: 'identify',
      header: <IdentifyHeader />,
      content: (
        <EmptyState icon={Sparkles} title="Media info">
          What the LLM identifies about each file, such as the band, album and title, will appear here.
        </EmptyState>
      ),
    },
    {
      id: 'move',
      header: <MoveHeader />,
      content: (
        <EmptyState icon={FolderTree} title="New library">
          The folders and files in your new library will appear here once they've been moved.
        </EmptyState>
      ),
    },
  ]

  return (
    <div className={styles.page}>
      <div className={styles.intro}>
        <PageHeader title="Organise" description="Identify and tag your music files." />
      </div>
      <ResizableColumns columns={columns} sizes={columnSizes} onSizesChange={setColumnSizes} />
    </div>
  )
}

function LibraryHeader() {
  const libraryPath = useOrganiseStore((s) => s.libraryPath)
  const setLibraryPath = useOrganiseStore((s) => s.setLibraryPath)

  return (
    <>
      <StepHeading step={1} title="List library contents" />
      <FolderPathField
        label="Library path"
        hideLabel
        value={libraryPath}
        onChange={setLibraryPath}
        placeholder="C:\My\Library\path"
      />
    </>
  )
}

/** The model starts as the one chosen in Settings, until it's changed here. */
function IdentifyHeader() {
  const model = useOrganiseStore((s) => s.model)
  const setModel = useOrganiseStore((s) => s.setModel)
  const loadSettings = useSettingsStore((s) => s.load)
  const settingsModel = useSettingsStore((s) => s.saved?.connection.model)

  useEffect(() => {
    void loadSettings()
  }, [loadSettings])

  return (
    <>
      <StepHeading step={2} title="Identify" />
      <ControlRow>
        <SelectField
          label="Model"
          hideLabel
          value={model ?? settingsModel ?? modelOptions[0].value}
          options={modelOptions}
          onChange={setModel}
        />
        <IconButton label="Identify the files" icon={<Search size={18} aria-hidden />} />
      </ControlRow>
    </>
  )
}

function MoveHeader() {
  const newLibraryPath = useOrganiseStore((s) => s.newLibraryPath)
  const setNewLibraryPath = useOrganiseStore((s) => s.setNewLibraryPath)

  return (
    <>
      <StepHeading step={3} title="Move" />
      <ControlRow>
        <FolderPathField
          label="New library path"
          hideLabel
          value={newLibraryPath}
          onChange={setNewLibraryPath}
          placeholder="C:\My\NewLibrary\path"
        />
        <IconButton label="Move the selected files" icon={<FolderInput size={18} aria-hidden />} />
      </ControlRow>
    </>
  )
}

/** A field that takes the free width, with buttons on its right. */
function ControlRow({ children }: { children: ReactNode }) {
  return <div className={styles.controlRow}>{children}</div>
}

function EmptyState({ icon: Icon, title, children }: { icon: LucideIcon; title: string; children: string }) {
  return (
    <div className={styles.empty}>
      <span className={styles.emptyIcon}>
        <Icon size={20} aria-hidden />
      </span>
      <p className={styles.emptyTitle}>{title}</p>
      <p className={styles.emptyText}>{children}</p>
    </div>
  )
}
