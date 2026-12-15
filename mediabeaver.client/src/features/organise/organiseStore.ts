import { create } from 'zustand'

interface OrganiseState {
  /** Step 1: the folder to scan. */
  libraryPath: string
  /** Step 2: the model to identify files with. Null means "use the model from Settings". */
  model: string | null
  /** Step 3: where organised files go. */
  newLibraryPath: string
  /** Share of the width for each of the three columns. */
  columnSizes: number[]

  setLibraryPath: (value: string) => void
  setModel: (value: string) => void
  setNewLibraryPath: (value: string) => void
  setColumnSizes: (sizes: number[]) => void
}

/** State for the Organise page. Kept when you leave the page, so your choices and layout are still there when you return. */
export const useOrganiseStore = create<OrganiseState>()((set) => ({
  libraryPath: '',
  model: null,
  newLibraryPath: '',
  columnSizes: [1 / 3, 1 / 3, 1 / 3],

  setLibraryPath: (value) => set({ libraryPath: value }),
  setModel: (value) => set({ model: value }),
  setNewLibraryPath: (value) => set({ newLibraryPath: value }),
  setColumnSizes: (sizes) => set({ columnSizes: sizes }),
}))
