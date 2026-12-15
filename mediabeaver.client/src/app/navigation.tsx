import type { ComponentType } from 'react'
import { FolderTree, House, Settings, type LucideIcon } from 'lucide-react'
import { DashboardPage } from '../features/dashboard/DashboardPage'
import { OrganisePage } from '../features/organise/OrganisePage'
import { SettingsPage } from '../features/settings/SettingsPage'

/** One entry in the left-hand menu, and the page it opens. */
export interface NavItemConfig {
  /** URL path segment, e.g. "dashboard" serves /dashboard. */
  path: string
  label: string
  icon: LucideIcon
  page: ComponentType
  /** The page fills the whole content area, edge to edge, and handles its own spacing. */
  fullWidth?: boolean
}

/**
 * The single source of truth for the main menu: the sidebar renders these items
 * and the router builds a route for each one. To add a page, add an entry here.
 */
export const navItems: readonly NavItemConfig[] = [
  { path: 'dashboard', label: 'Dashboard', icon: House, page: DashboardPage },
  { path: 'settings', label: 'Settings', icon: Settings, page: SettingsPage },
  { path: 'organise', label: 'Organise', icon: FolderTree, page: OrganisePage, fullWidth: true },
]

export const defaultPath = navItems[0].path

/** Extra route data the app shell reads for the current page (via react-router's useMatches). */
export interface RouteHandle {
  fullWidth?: boolean
}
