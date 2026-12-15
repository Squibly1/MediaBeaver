import { FolderOpen, Sparkles, type LucideIcon } from 'lucide-react'
import { TextField } from '../../components/form/TextField'
import { SplitPane } from '../../components/layout/SplitPane'
import { PageHeader } from '../../components/ui/PageHeader'
import { useDiscoverStore } from './discoverStore'
import styles from './DiscoverPage.module.css'

/**
 * Fills the visible height: the heading and the two header bars stay put, and each pane
 * below them scrolls on its own.
 */
export function DiscoverPage() {
  const splitRatio = useDiscoverStore((s) => s.splitRatio)
  const setSplitRatio = useDiscoverStore((s) => s.setSplitRatio)

  return (
    <div className={styles.page}>
      <div className={styles.intro}>
        <PageHeader title="Discover" description="Identify and tag your music files." />
      </div>
      <SplitPane
        ratio={splitRatio}
        onRatioChange={setSplitRatio}
        dividerLabel="Resize the library and results panes"
        startHeader={<LibraryPathField />}
        startContent={
          <EmptyState icon={FolderOpen} title="Your library">
            The music files found in your library path will appear here.
          </EmptyState>
        }
        endHeader={<NewLibraryPathField />}
        endContent={
          <EmptyState icon={Sparkles} title="Suggested changes">
            The LLM's suggested names and tags for each file will appear here for you to review.
          </EmptyState>
        }
      />
    </div>
  )
}

function LibraryPathField() {
  const libraryPath = useDiscoverStore((s) => s.libraryPath)
  const setLibraryPath = useDiscoverStore((s) => s.setLibraryPath)

  return (
    <TextField
      label="Library path"
      value={libraryPath}
      onChange={setLibraryPath}
      placeholder="D:\Music"
      mono
      spellCheck={false}
      hint="The folder to scan for music files, as seen by the server."
    />
  )
}

function NewLibraryPathField() {
  const newLibraryPath = useDiscoverStore((s) => s.newLibraryPath)
  const setNewLibraryPath = useDiscoverStore((s) => s.setNewLibraryPath)

  return (
    <TextField
      label="New library path"
      value={newLibraryPath}
      onChange={setNewLibraryPath}
      placeholder="D:\Music (organised)"
      mono
      spellCheck={false}
      hint="Where files are moved once they've been identified and organised."
    />
  )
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
