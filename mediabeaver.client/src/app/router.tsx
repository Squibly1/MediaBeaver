import { createBrowserRouter, Navigate } from 'react-router'
import { AppShell } from '../components/layout/AppShell'
import { NotFoundPage } from '../features/not-found/NotFoundPage'
import { defaultPath, navItems } from './navigation'

/**
 * The URL decides which panel is shown, so pages can be bookmarked and the browser's
 * back button works. The server falls back to index.html, so deep links load too.
 */
export const router = createBrowserRouter([
  {
    path: '/',
    element: <AppShell />,
    children: [
      { index: true, element: <Navigate to={defaultPath} replace /> },
      ...navItems.map(({ path, page: Page }) => ({ path, element: <Page /> })),
      { path: '*', element: <NotFoundPage /> },
    ],
  },
])
