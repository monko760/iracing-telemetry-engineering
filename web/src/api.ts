import type { SessionAnalysis, SetupCompare, StoredSession, TelemetryFolder } from './types'

async function readJson<T>(response: Response): Promise<T> {
  const body = await response.json()
  if (!response.ok) {
    throw new Error(body.error ?? `Request failed (${response.status})`)
  }
  return body as T
}

export const api = {
  library: () => fetch('/api/library').then((r) => readJson<StoredSession[]>(r)),
  telemetryFolder: () => fetch('/api/telemetry-folder').then((r) => readJson<TelemetryFolder>(r)),
  importPath: (path: string) =>
    fetch('/api/sessions/import-path', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ path }),
    }).then((r) => readJson<StoredSession>(r)),
  importUpload: (file: File) => {
    const data = new FormData()
    data.append('file', file)
    return fetch('/api/sessions/import-upload', { method: 'POST', body: data }).then((r) =>
      readJson<StoredSession>(r),
    )
  },
  importDemo: (kind: 'full' | 'alternate' | 'minimal') =>
    fetch('/api/sessions/import-demo', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ kind }),
    }).then((r) => readJson<{ session: StoredSession; note: string }>(r)),
  analysis: (id: string, lap?: number | null, reference?: number | null) => {
    const params = new URLSearchParams()
    if (lap != null) params.set('lap', String(lap))
    if (reference != null) params.set('reference', String(reference))
    const query = params.toString()
    return fetch(`/api/sessions/${id}/analysis${query ? `?${query}` : ''}`).then((r) =>
      readJson<SessionAnalysis>(r),
    )
  },
  compareSetups: (left: string, right: string) =>
    fetch(`/api/setup/compare?left=${left}&right=${right}`).then((r) => readJson<SetupCompare>(r)),
  remove: (id: string) => fetch(`/api/sessions/${id}`, { method: 'DELETE' }).then((r) => readJson(r)),
}
