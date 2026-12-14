import { Menu, X } from 'lucide-react'
import { Link } from 'react-router'
import { useIsNavOpen, useToggleNav } from '../../stores/uiStore'
import { BeaverLogo } from '../brand/BeaverLogo'
import { SIDEBAR_ID } from './Sidebar'
import styles from './Banner.module.css'

/** Top bar with the logo and app name. On small screens it also has the button that opens the menu. */
export function Banner() {
  const isNavOpen = useIsNavOpen()
  const toggleNav = useToggleNav()

  return (
    <header className={styles.banner}>
      <button
        type="button"
        className={styles.menuButton}
        onClick={toggleNav}
        aria-expanded={isNavOpen}
        aria-controls={SIDEBAR_ID}
        aria-label={isNavOpen ? 'Close menu' : 'Open menu'}
      >
        {isNavOpen ? <X size={20} /> : <Menu size={20} />}
      </button>

      <Link to="/" className={styles.brand}>
        <BeaverLogo size={34} />
        <span className={styles.title}>Media Beaver</span>
      </Link>
    </header>
  )
}
