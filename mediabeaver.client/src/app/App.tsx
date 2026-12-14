import { RouterProvider } from 'react-router'
import { router } from './router'

/** Root component: everything below it is driven by the router. */
export function App() {
  return <RouterProvider router={router} />
}
