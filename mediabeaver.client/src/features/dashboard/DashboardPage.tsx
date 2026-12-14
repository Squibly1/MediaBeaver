import { House } from 'lucide-react'
import { PageHeader } from '../../components/ui/PageHeader'
import { PlaceholderPanel } from '../../components/ui/PlaceholderPanel'

export function DashboardPage() {
  return (
    <>
      <PageHeader title="Dashboard" description="An overview of your music library." />
      <PlaceholderPanel icon={House} title="Dashboard coming soon">
        This is where you'll see a summary of your library: how many tracks have been identified, what needs
        review, and recent activity.
      </PlaceholderPanel>
    </>
  )
}
