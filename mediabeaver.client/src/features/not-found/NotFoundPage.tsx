import { SearchX } from 'lucide-react'
import { Link } from 'react-router'
import { PageHeader } from '../../components/ui/PageHeader'
import { PlaceholderPanel } from '../../components/ui/PlaceholderPanel'

export function NotFoundPage() {
  return (
    <>
      <PageHeader title="Page not found" />
      <PlaceholderPanel icon={SearchX} title="Nothing here">
        This page doesn't exist. <Link to="/">Go to the dashboard</Link>.
      </PlaceholderPanel>
    </>
  )
}
