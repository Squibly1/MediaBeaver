import { create } from 'zustand'

/**
 * App-wide UI state. Any component can read or change it directly, so nothing has to be
 * passed down through props (for example, the banner's menu button and the sidebar are
 * siblings but share whether the menu is open on small screens).
 *
 * Add new slices of client-side state here, or create another store per feature.
 */
interface UiState {
  /** Whether the sidebar is shown as an overlay on narrow screens. Ignored on wide screens. */
  isNavOpen: boolean
  toggleNav: () => void
  closeNav: () => void
}

export const useUiStore = create<UiState>()((set) => ({
  isNavOpen: false,
  toggleNav: () => set((state) => ({ isNavOpen: !state.isNavOpen })),
  closeNav: () => set({ isNavOpen: false }),
}))

// Selector hooks: each component subscribes only to the piece it uses, so it re-renders only when that changes.
export const useIsNavOpen = () => useUiStore((state) => state.isNavOpen)
export const useToggleNav = () => useUiStore((state) => state.toggleNav)
export const useCloseNav = () => useUiStore((state) => state.closeNav)
