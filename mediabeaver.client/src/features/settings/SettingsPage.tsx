import { useEffect, type FormEvent } from 'react'
import { PageHeader } from '../../components/ui/PageHeader'
import { Button } from '../../components/ui/Button'
import { ConnectionSection } from './sections/ConnectionSection'
import { PathsSection } from './sections/PathsSection'
import { PromptSection } from './sections/PromptSection'
import { useHasUnsavedChanges, useSettingsStore } from './settingsStore'
import styles from './SettingsPage.module.css'

export function SettingsPage() {
  const loadStatus = useSettingsStore((s) => s.loadStatus)
  const loadError = useSettingsStore((s) => s.loadError)
  const load = useSettingsStore((s) => s.load)

  useEffect(() => {
    void load()
  }, [load])

  return (
    <>
      <PageHeader title="Settings" description="Configure how Media Beaver identifies and organises your music." />
      {loadStatus === 'ready' ? (
        <SettingsForm />
      ) : loadStatus === 'error' ? (
        <div className={styles.message} role="alert">
          <p>Couldn't load settings: {loadError}</p>
          <p className={styles.muted}>Check that the backend is running, then try again.</p>
          <Button onClick={() => void load()}>Try again</Button>
        </div>
      ) : (
        <p className={styles.muted} role="status">
          Loading settings…
        </p>
      )}
    </>
  )
}

function SettingsForm() {
  const save = useSettingsStore((s) => s.save)

  const handleSubmit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault() // the browser has already checked required fields and number ranges
    void save()
  }

  return (
    <form className={styles.form} onSubmit={handleSubmit}>
      <ConnectionSection />
      <PromptSection />
      <PathsSection />
      <SaveBar />
    </form>
  )
}

/** Sticks to the bottom of the window so Save is always in reach. */
function SaveBar() {
  const hasUnsavedChanges = useHasUnsavedChanges()
  const saveStatus = useSettingsStore((s) => s.saveStatus)
  const saveErrors = useSettingsStore((s) => s.saveErrors)
  const discardChanges = useSettingsStore((s) => s.discardChanges)
  const isSaving = saveStatus === 'saving'

  return (
    <div className={styles.saveBar}>
      <div className={styles.saveStatus} role="status" aria-live="polite">
        {saveStatus === 'error' ? (
          <ul className={styles.errors}>
            {saveErrors.map((error) => (
              <li key={error}>{error}</li>
            ))}
          </ul>
        ) : saveStatus === 'saved' ? (
          <span className={styles.saved}>Settings saved.</span>
        ) : hasUnsavedChanges ? (
          <span className={styles.muted}>You have unsaved changes.</span>
        ) : null}
      </div>
      <Button onClick={discardChanges} disabled={!hasUnsavedChanges || isSaving}>
        Discard
      </Button>
      <Button type="submit" variant="primary" disabled={!hasUnsavedChanges || isSaving}>
        {isSaving ? 'Saving…' : 'Save changes'}
      </Button>
    </div>
  )
}
