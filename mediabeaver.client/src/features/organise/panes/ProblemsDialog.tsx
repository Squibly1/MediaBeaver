import { Button } from '../../../components/ui/Button'
import { Dialog } from '../../../components/ui/Dialog'
import { useOrganiseStore } from '../organiseStore'
import { useProblems, type Problem } from './problems'
import styles from './ProblemsDialog.module.css'

/**
 * Lists everything that went wrong in the latest identify, delete and organise, grouped by column: folders the
 * LLM couldn't identify and files it left out, files that couldn't be deleted, and files that couldn't be organised
 * (their tags couldn't be written, they'd have replaced another track, or anything else). Opens by itself when one
 * of those finishes with problems; the warning button in the columns' "Select all" rows opens it again.
 */
export function ProblemsDialog() {
  const open = useOrganiseStore((s) => s.problemsOpen)
  const setOpen = useOrganiseStore((s) => s.setProblemsOpen)
  const groups = useProblems()
  if (!open || groups.length === 0) return null

  const close = () => setOpen(false)

  return (
    <Dialog
      title="Problems"
      onClose={close}
      footer={
        <Button variant="primary" onClick={close} data-autofocus>
          Close
        </Button>
      }
    >
      <div className={styles.content}>
        {groups.map(({ column, problems }) => (
          <section key={column} className={styles.group}>
            <h3 className={styles.column}>{column}</h3>
            {problems.map((problem) => (
              <ProblemSection key={problem.key} problem={problem} />
            ))}
          </section>
        ))}
      </div>
    </Dialog>
  )
}

function ProblemSection({ problem: { title, hint, items, message } }: { problem: Problem }) {
  return (
    <div className={styles.section}>
      <h4 className={styles.title}>
        {title} {items && <span className={styles.count}>({items.length.toLocaleString()})</span>}
      </h4>
      {hint && <p className={styles.hint}>{hint}</p>}
      {message !== undefined && <p className={styles.message}>{message}</p>}
      {items && (
        <ul className={styles.files}>
          {items.map((item) => (
            <li key={item.path} className={styles.file}>
              <span className={styles.path} title={item.path}>
                {item.path}
              </span>
              {item.error && <span className={styles.error}>{item.error}</span>}
            </li>
          ))}
        </ul>
      )}
    </div>
  )
}
