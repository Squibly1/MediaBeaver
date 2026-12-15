import styles from './StepHeading.module.css'

interface StepHeadingProps {
  step: number
  title: string
}

/** A numbered step in a workflow: the number in a circle, then the step's name. */
export function StepHeading({ step, title }: StepHeadingProps) {
  return (
    <h2 className={styles.heading}>
      <span className={styles.badge} aria-hidden>
        {step}
      </span>
      <span>
        <span className={styles.srOnly}>Step {step}: </span>
        {title}
      </span>
    </h2>
  )
}
