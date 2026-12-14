import type { LucideIcon } from 'lucide-react'
import { NavLink } from 'react-router'
import { useCloseNav } from '../../stores/uiStore'
import styles from './NavItem.module.css'

interface NavItemProps {
  to: string
  label: string
  icon: LucideIcon
}

/** A menu link with an icon. It is highlighted (and marked aria-current) when its page is open. */
export function NavItem({ to, label, icon: Icon }: NavItemProps) {
  const closeNav = useCloseNav()

  return (
    <NavLink
      to={to}
      onClick={closeNav}
      className={({ isActive }) => `${styles.link} ${isActive ? styles.active : ''}`}
    >
      <Icon size={18} strokeWidth={1.75} className={styles.icon} aria-hidden="true" />
      <span>{label}</span>
    </NavLink>
  )
}
