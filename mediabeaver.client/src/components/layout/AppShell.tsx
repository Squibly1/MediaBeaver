import { Outlet } from 'react-router'
import { useCloseNav, useIsNavOpen } from '../../stores/uiStore'
import { Banner } from './Banner'
import { Sidebar } from './Sidebar'
import styles from './AppShell.module.css'

/** Page frame: banner across the top, menu on the left, and the selected page on the right. */
export function AppShell() {
  const isNavOpen = useIsNavOpen()
  const closeNav = useCloseNav()

  return (
    <div className={styles.shell}>
      <Banner />
      <div className={styles.body}>
        <Sidebar />
        {isNavOpen && (
          // Small screens only: clicking outside the open menu closes it.
          <button type="button" className={styles.backdrop} aria-label="Close menu" onClick={closeNav} />
        )}
        <main className={styles.content}>
          <div className={styles.inner}>
            <Outlet />
          </div>
        </main>
      </div>
    </div>
  )
}
