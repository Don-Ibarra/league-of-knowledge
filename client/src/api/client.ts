import type {
  Account, AccountSummary, AnalysisFilter, AskResult, BreakPoints, ChampionPool, Matchups, NetWinsCurve,
  NetWinsGranularity, Platform, ProblemDetails, Role, RoleReport, StartSyncResult, SyncMode, SyncStatusDto,
} from './types'

const BASE = '/api/v1'

/** Error de la API con su ProblemDetails (RFC 9457) ya leído; los errores de red llegan con status 0. */
export class ApiError extends Error {
  readonly status: number
  readonly problem: ProblemDetails

  constructor(status: number, problem: ProblemDetails) {
    super(problem.detail ?? problem.title ?? `Error ${status}`)
    this.name = 'ApiError'
    this.status = status
    this.problem = problem
  }
}

async function request<T>(path: string, init: RequestInit = {}): Promise<T> {
  let response: Response
  try {
    response = await fetch(`${BASE}${path}`, {
      ...init,
      headers: { Accept: 'application/json, application/problem+json', 'Accept-Language': 'es-AR', ...init.headers },
    })
  } catch {
    throw new ApiError(0, { title: 'Sin conexión', detail: 'No se pudo contactar a la API. Revisá que esté levantada.' })
  }

  if (!response.ok) {
    const isProblem = response.headers.get('content-type')?.includes('json') ?? false
    const problem: ProblemDetails = isProblem
      ? ((await response.json()) as ProblemDetails)
      : { status: response.status, title: response.statusText || `Error ${response.status}` }
    throw new ApiError(response.status, problem)
  }

  return (await response.json()) as T
}

function json(method: string, body: unknown, adminKey?: string): RequestInit {
  return {
    method,
    body: body === undefined ? undefined : JSON.stringify(body),
    headers: {
      ...(body === undefined ? {} : { 'Content-Type': 'application/json' }),
      ...(adminKey ? { 'X-Admin-Key': adminKey } : {}),
    },
  }
}

function query(filter: AnalysisFilter, extra: Record<string, string | undefined> = {}): string {
  const params = new URLSearchParams({ queue: filter.queue.toLowerCase() })
  for (const [key, value] of Object.entries(extra)) {
    if (value !== undefined) params.set(key, value)
  }
  return `?${params.toString()}`
}

const account = (id: string) => `/accounts/${encodeURIComponent(id)}`

export const api = {
  getAccount: (id: string) => request<Account>(account(id)),
  registerAccount: (riotId: string, platform: Platform, adminKey: string) =>
    request<Account>('/accounts', json('POST', { riotId, platform }, adminKey)),
  startSync: (id: string, mode: SyncMode, adminKey: string) =>
    request<StartSyncResult>(`${account(id)}/sync?mode=${mode.toLowerCase()}`, json('POST', undefined, adminKey)),
  getSyncStatus: (id: string, jobId: string) => request<SyncStatusDto>(`${account(id)}/sync/${encodeURIComponent(jobId)}`),
  getSummary: (id: string, filter: AnalysisFilter) => request<AccountSummary>(`${account(id)}/summary${query(filter)}`),
  getNetWins: (id: string, filter: AnalysisFilter, granularity: NetWinsGranularity) =>
    request<NetWinsCurve>(`${account(id)}/net-wins${query(filter, { granularity: granularity.toLowerCase() })}`),
  getBreakPoints: (id: string, filter: AnalysisFilter) => request<BreakPoints>(`${account(id)}/break-points${query(filter)}`),
  getRoleReport: (id: string, role: Role, filter: AnalysisFilter) =>
    request<RoleReport>(`${account(id)}/roles/${role.toLowerCase()}/report${query(filter)}`),
  getChampionPool: (id: string, role: Role, filter: AnalysisFilter) =>
    request<ChampionPool>(`${account(id)}/roles/${role.toLowerCase()}/champions${query(filter)}`),
  getMatchups: (id: string, role: Role, filter: AnalysisFilter) =>
    request<Matchups>(`${account(id)}/roles/${role.toLowerCase()}/matchups${query(filter)}`),
  ask: (id: string, question: string) => request<AskResult>(`${account(id)}/ask`, json('POST', { question })),
}
