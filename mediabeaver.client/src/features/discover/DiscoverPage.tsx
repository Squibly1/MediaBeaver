import { Microscope } from 'lucide-react'
import { PageHeader } from '../../components/ui/PageHeader'
import { PlaceholderPanel } from '../../components/ui/PlaceholderPanel'

export function DiscoverPage() {
  return (
    <>
      <PageHeader title="Discover" description="Identify and tag your music files." />
      <PlaceholderPanel icon={Microscope} title="Discover coming soon">
        This is where you'll scan your library, let the LLM identify each track, and review the suggested tags
        before they're written to your files.
      </PlaceholderPanel>
    </>
  )
}
