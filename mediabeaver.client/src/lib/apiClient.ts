/** An error from the backend, with any per-field validation messages it returned. */
export class ApiError extends Error {
  readonly status: number
  readonly details: string[]

  constructor(message: string, status: number, details: string[] = []) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.details = details
  }
}

/** The shape of ASP.NET Core's error responses (RFC 7807 problem details). */
interface ProblemDetails {
  title?: string
  detail?: string
  errors?: Record<string, string[]>
}

/**
 * Calls the backend and returns the JSON reply. Paths start with /api; in development Vite
 * forwards them to the .NET server. Throws ApiError for any non-2xx reply.
 */
export async function apiRequest<T>(path: string, init: RequestInit = {}): Promise<T> {
  const headers = new Headers(init.headers)
  headers.set('Accept', 'application/json')
  if (init.body !== undefined) headers.set('Content-Type', 'application/json')

  const response = await fetch(path, { ...init, headers })

  if (!response.ok) {
    const problem = (await response.json().catch(() => ({}))) as ProblemDetails
    const details = Object.values(problem.errors ?? {}).flat()
    throw new ApiError(problem.title ?? problem.detail ?? `Request failed (${response.status})`, response.status, details)
  }

  if (!response.headers.get('Content-Type')?.includes('json')) {
    throw new ApiError(
      `The server sent an unexpected reply for ${path}. It may be an older build: restart the backend.`,
      response.status,
    )
  }

  return (await response.json()) as T
}
