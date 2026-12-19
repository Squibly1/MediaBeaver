import { useEffect } from 'react'

/** How often a column's folder is listed again while the page is open, to pick up changes made outside the app. */
const REFRESH_INTERVAL_MS = 5000

/**
 * Keeps a column's file list up to date while the page is open: refreshes it straight away (coming back to the
 * page catches up), then every few seconds while the browser tab is visible, and whenever the window gets focus.
 * @param folder The folder listed; nothing is refreshed while it's blank. A new folder restarts the timer.
 */
export function usePeriodicRefresh(folder: string, refresh: () => Promise<void>) {
  useEffect(() => {
    if (!folder) return
    const refreshIfVisible = () => {
      if (document.visibilityState === 'visible') void refresh()
    }
    refreshIfVisible()
    const timer = window.setInterval(refreshIfVisible, REFRESH_INTERVAL_MS)
    window.addEventListener('focus', refreshIfVisible)
    return () => {
      window.clearInterval(timer)
      window.removeEventListener('focus', refreshIfVisible)
    }
  }, [folder, refresh])
}
