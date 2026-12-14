import { navItems } from '../../app/navigation'
import { useIsNavOpen } from '../../stores/uiStore'
import { NavItem } from './NavItem'
import styles from './Sidebar.module.css'

export const SIDEBAR_ID = 'app-sidebar'

/** Left-hand menu. On wide screens it is always shown; on narrow screens it slides in over the page. */
export function Sidebar() {
  const isNavOpen = useIsNavOpen()

  return (
    <aside id={SIDEBAR_ID} className={`${styles.sidebar} ${isNavOpen ? styles.open : ''}`}>
      <nav aria-label="Main">
        <ul className={styles.list}>
          {navItems.map((item) => (
            <li key={item.path}>
              <NavItem to={item.path} label={item.label} icon={item.icon} />
            </li>
          ))}
        </ul>
      </nav>
    </aside>
  )
}
