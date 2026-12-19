import { useEffect } from 'react'
import { ResizableColumns, type Column } from '../../components/layout/ResizableColumns'
import { PageHeader } from '../../components/ui/PageHeader'
import { useOrganiseStore } from './organiseStore'
import { IdentifyHeader, IdentifyResults } from './panes/IdentifyPane'
import { LibraryFileList, LibraryHeader } from './panes/LibraryPane'
import { OrganiseHeader, OrganiseResults } from './panes/OrganisePane'
import { ProblemsDialog } from './panes/ProblemsDialog'
import styles from './OrganisePage.module.css'

/**
 * The organise workflow, one column per step: 1) list the library's files, 2) identify them with
 * the LLM, 3) copy the chosen files into the new library's folder structure. Each step's pane is
 * in panes/, as a header and its content: the columns line up their headers and their content
 * separately, so the two can't be one component.
 *
 * Fills the visible height: the heading and the header bars stay put, and the columns' content
 * scrolls below them.
 */
export function OrganisePage() {
  const columnSizes = useOrganiseStore((s) => s.columnSizes)
  const setColumnSizes = useOrganiseStore((s) => s.setColumnSizes)
  const restoreLastPaths = useOrganiseStore((s) => s.restoreLastPaths)

  // Start with the folders used last time, if none are chosen yet.
  useEffect(() => restoreLastPaths(), [restoreLastPaths])

  const columns: Column[] = [
    { id: 'library', header: <LibraryHeader />, content: <LibraryFileList /> },
    { id: 'identify', header: <IdentifyHeader />, content: <IdentifyResults /> },
    { id: 'organise', header: <OrganiseHeader />, content: <OrganiseResults /> },
  ]

  return (
    <div className={styles.page}>
      <div className={styles.intro}>
        <PageHeader title="Organise" description="Identify and tag your music files." />
      </div>
      <ResizableColumns columns={columns} sizes={columnSizes} onSizesChange={setColumnSizes} />
      <ProblemsDialog />
    </div>
  )
}
