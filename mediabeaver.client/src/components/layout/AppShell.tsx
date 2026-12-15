import { Outlet, useMatches } from 'react-router'
import type { RouteHandle } from '../../app/navigation'
import { useCloseNav, useIsNavOpen } from '../../stores/uiStore'
import { Banner } from './Banner'
import { Sidebar } from './Sidebar'
import styles from './AppShell.module.css'

/** Page frame: banner across the top, menu on the left, and the selected page on the right. */
export function AppShell() {
  const isNavOpen = useIsNavOpen()
  const closeNav = useCloseNav()
  const fullWidth = useMatches().some((match) => (match.handle as RouteHandle | undefined)?.fullWidth)

  return (
    <div className={styles.shell}>
      <Banner />
      <div className={styles.body}>
        <Sidebar />
        {isNavOpen && (
          // Small screens only: clicking outside the open menu closes it.
          <button type="button" className={styles.backdrop} aria-label="Close menu" onClick={closeNav} />
        )}
        <main className={`${styles.content} ${fullWidth ? styles.fullWidth : ''}`}>
          <div className={fullWidth ? undefined : styles.inner}>
            <Outlet />
          </div>
        </main>
      </div>
    </div>
  )
}
