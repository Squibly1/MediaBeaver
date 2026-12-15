import { create } from 'zustand'

interface DiscoverState {
  /** The folder to scan. */
  libraryPath: string
  /** Where organised files go. */
  newLibraryPath: string
  /** Share of the width given to the left pane, from 0 to 1. */
  splitRatio: number

  setLibraryPath: (value: string) => void
  setNewLibraryPath: (value: string) => void
  setSplitRatio: (ratio: number) => void
}

/** State for the Discover page. Kept when you leave the page, so your paths and layout are still there when you return. */
export const useDiscoverStore = create<DiscoverState>()((set) => ({
  libraryPath: '',
  newLibraryPath: '',
  splitRatio: 0.5,

  setLibraryPath: (value) => set({ libraryPath: value }),
  setNewLibraryPath: (value) => set({ newLibraryPath: value }),
  setSplitRatio: (ratio) => set({ splitRatio: ratio }),
}))
