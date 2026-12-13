import { useEffect, useState, type FormEvent } from 'react'
import './App.css'

interface StatusResponse {
  app: string
  message: string
  serverTime: string
  runtime: string
}

interface EchoResponse {
  original: string
  reversed: string
  length: number
}

interface StatusResult {
  status: StatusResponse | null
  error: string | null
}

async function fetchStatus(): Promise<StatusResult> {
  try {
    const res = await fetch('/api/status')
    if (!res.ok) throw new Error(`HTTP ${res.status}`)
    return { status: await res.json(), error: null }
  } catch (err) {
    return {
      status: null,
      error: `Could not reach the backend (${(err as Error).message}). Is it running?`,
    }
  }
}

function App() {
  const [status, setStatus] = useState<StatusResponse | null>(null)
  const [statusError, setStatusError] = useState<string | null>(null)

  const [text, setText] = useState('')
  const [echo, setEcho] = useState<EchoResponse | null>(null)
  const [echoError, setEchoError] = useState<string | null>(null)

  function applyStatus(result: StatusResult) {
    setStatus(result.status)
    setStatusError(result.error)
  }

  async function refreshStatus() {
    applyStatus(await fetchStatus())
  }

  async function sendEcho(e: FormEvent) {
    e.preventDefault()
    setEchoError(null)
    try {
      const res = await fetch('/api/status/echo', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ text }),
      })
      if (!res.ok) throw new Error(await res.text())
      setEcho(await res.json())
    } catch (err) {
      setEcho(null)
      setEchoError((err as Error).message)
    }
  }

  // Load status once on page load; ignore the result if the component unmounts first
  useEffect(() => {
    let ignore = false
    fetchStatus().then((result) => {
      if (!ignore) applyStatus(result)
    })
    return () => {
      ignore = true
    }
  }, [])

  return (
    <main className="page">
      <h1>MediaBeaver</h1>
      <p className="subtitle">React + ASP.NET Core test page</p>

      <section className="card">
        <h2>GET /api/status</h2>
        {status && (
          <dl>
            <dt>Message</dt>
            <dd className="ok">{status.message}</dd>
            <dt>Server time</dt>
            <dd>{new Date(status.serverTime).toLocaleString()}</dd>
            <dt>Runtime</dt>
            <dd>{status.runtime}</dd>
          </dl>
        )}
        {statusError && <p className="error">{statusError}</p>}
        <button onClick={refreshStatus}>Refresh</button>
      </section>

      <section className="card">
        <h2>POST /api/status/echo</h2>
        <form onSubmit={sendEcho}>
          <input
            value={text}
            onChange={(e) => setText(e.target.value)}
            placeholder="Type something…"
          />
          <button type="submit">Send</button>
        </form>
        {echo && (
          <dl>
            <dt>Reversed</dt>
            <dd>{echo.reversed}</dd>
            <dt>Length</dt>
            <dd>{echo.length}</dd>
          </dl>
        )}
        {echoError && <p className="error">{echoError}</p>}
      </section>
    </main>
  )
}

export default App
