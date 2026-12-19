import type { OrganiseErrorKind } from '../organiseApi'
import { useOrganiseStore } from '../organiseStore'

/** One kind of problem: a list of the paths it hit (each with why), or just a message for an operation that stopped. */
export interface Problem {
  key: string
  title: string
  hint?: string
  items?: readonly { path: string; error?: string | null }[]
  message?: string
}

/** The Organise page's problems, by column (as in the page, left to right), each with its problems. */
export type ProblemColumn = 'List library contents' | 'Identify files' | 'Organise files'

export function useProblems(): { column: ProblemColumn; problems: Problem[] }[] {
  const libraryDeleteErrors = useOrganiseStore((s) => s.libraryDeleteErrors)
  const libraryDeleteFailure = useOrganiseStore((s) => s.libraryDeleteFailure)
  const identifyErrors = useOrganiseStore((s) => s.identifyErrors)
  const unidentified = useOrganiseStore((s) => s.unidentifiedFiles)
  const forgetError = useOrganiseStore((s) => s.forgetError)
  const organiseErrors = useOrganiseStore((s) => s.organiseErrors)
  const organiseFailure = useOrganiseStore((s) => s.organiseFailure)
  const deleteErrors = useOrganiseStore((s) => s.deleteErrors)
  const deleteFailure = useOrganiseStore((s) => s.deleteFailure)

  const organisedOfKind = (kind: OrganiseErrorKind) =>
    organiseErrors
      .filter((file) => (file.errorKind ?? 'Other') === kind)
      .map((file) => ({ path: file.relativePath, error: file.error }))
  const deleted = (files: readonly { relativePath: string; error: string | null }[]) =>
    files.map((file) => ({ path: file.relativePath, error: file.error }))

  const groups: { column: ProblemColumn; problems: (Problem | false)[] }[] = [
    {
      column: 'List library contents',
      problems: [
        libraryDeleteFailure !== null && { key: 'library-delete-failure', title: 'Deleting from the library stopped', message: libraryDeleteFailure },
        libraryDeleteErrors.length > 0 && {
          key: 'library-delete',
          title: "Couldn't delete these files from the library",
          items: deleted(libraryDeleteErrors),
        },
      ],
    },
    {
      column: 'Identify files',
      problems: [
        identifyErrors.length > 0 && {
          key: 'identify',
          title: "Couldn't identify these folders",
          hint: 'Tick their files in step 1 and identify them again.',
          items: identifyErrors.map((error) => ({ path: error.folder, error: error.message })),
        },
        unidentified.length > 0 && {
          key: 'unidentified',
          title: "Left out of the LLM's reply",
          hint: 'The LLM didn’t return these files. Tick them in step 1 and identify them again.',
          items: unidentified.map((path) => ({ path })),
        },
        forgetError !== null && {
          key: 'forget',
          title: "Couldn't delete what the LLM identified",
          message: forgetError,
        },
      ],
    },
    {
      column: 'Organise files',
      problems: [
        organiseFailure !== null && {
          key: 'organise-failure',
          title: 'Organising stopped',
          message: `${organiseFailure} The tracks after this weren’t sent, and stay ticked to try again.`,
        },
        {
          key: 'metadata',
          title: "Couldn't write the details into these files",
          hint: 'Nothing was put in the new library for them, and the originals are untouched.',
          items: organisedOfKind('Metadata'),
        },
        {
          key: 'clash',
          title: 'Left out so they don’t replace another track',
          hint: 'Each would have gone to the same place as a track organised before it in the same run. Identify one of them again to tell them apart.',
          items: organisedOfKind('Clash'),
        },
        {
          key: 'organise-other',
          title: "Couldn't organise these files",
          items: organisedOfKind('Other'),
        },
        deleteFailure !== null && { key: 'delete-failure', title: 'Deleting from the new library stopped', message: deleteFailure },
        deleteErrors.length > 0 && {
          key: 'delete',
          title: "Couldn't delete these files from the new library",
          items: deleted(deleteErrors),
        },
      ],
    },
  ]

  return groups
    .map(({ column, problems }) => ({
      column,
      problems: problems.filter(
        (problem): problem is Problem => problem !== false && (problem.message !== undefined || (problem.items?.length ?? 0) > 0),
      ),
    }))
    .filter(({ problems }) => problems.length > 0)
}

/** Whether a column (by its heading, as in the dialog) has any problems, for its warning button. */
export function useColumnHasProblems(column: ProblemColumn) {
  return useProblems().some((group) => group.column === column)
}
