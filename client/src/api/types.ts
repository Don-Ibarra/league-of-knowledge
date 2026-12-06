// Tipos del contrato /api/v1 (ADR-002). Espejan los DTOs de Application tal como los serializa la API:
// camelCase y enums como texto. Si cambia un DTO, este archivo cambia en el mismo commit.

export type Platform = 'LA1' | 'LA2' | 'NA1' | 'BR1'
export type Role = 'Top' | 'Jungle' | 'Mid' | 'Bottom' | 'Support'
export type RoleKind = 'Principal' | 'Secundario'
export type Queue = 'Solo' | 'Flex'
export type QueueFilter = 'All' | 'Solo' | 'Flex'
export type Tier =
  | 'Iron' | 'Bronze' | 'Silver' | 'Gold' | 'Platinum' | 'Emerald' | 'Diamond' | 'Master' | 'Grandmaster' | 'Challenger'
export type Division = 'I' | 'II' | 'III' | 'IV'
export type ChampionClass = 'Fighter' | 'Mage' | 'Assassin' | 'Tank' | 'Marksman' | 'Support'
export type SyncMode = 'Initial' | 'Incremental'
export type SyncStatus = 'Pending' | 'Running' | 'Completed' | 'Failed'
export type InsightType = 'Fortaleza' | 'Ajuste' | 'Pool' | 'Matchup' | 'Tendencia' | 'MuestraInsuficiente'
export type MetricDirection = 'HigherIsBetter' | 'LowerIsBetter'
export type MetricUnit = 'Number' | 'Ratio'
export type EffectMagnitude = 'Negligible' | 'Small' | 'Medium' | 'Large'
export type ChampionTier = 'Fuerte' | 'Debil' | 'Neutral' | 'SinEvidencia'
export type MatchupProfile = 'Seguro' | 'DependeDelMatchup' | 'SinVentaja' | 'SinEvidencia'
export type NetWinsGranularity = 'Match' | 'Week'
/** Nombre de métrica del catálogo (§6.3), por ejemplo `GoldAt15`. */
export type MetricId = string

/** RFC 9457. `errors` llega en los 400 de validación; `activeSyncJobId` en el 409 de sincronización. */
export interface ProblemDetails {
  type?: string
  title?: string
  status?: number
  detail?: string
  instance?: string
  traceId?: string
  errors?: Record<string, string[]>
  activeSyncJobId?: string
}

export interface WinRate {
  value: number
  wilsonLower: number
  wilsonUpper: number
}

export interface SegmentStats {
  games: number
  wins: number
  losses: number
  netWins: number
  winRate: WinRate
  isSampleSufficient: boolean
  requiredGames: number
}

export interface Rank {
  queue: Queue
  tier: Tier
  division: Division | null
  leaguePoints: number
  wins: number
  losses: number
  takenAt: string
}

export interface Account {
  id: string
  riotId: string
  platform: Platform
  registeredAt: string
  lastSyncedAt: string | null
  currentRanks: Rank[]
}

export interface StartSyncResult {
  accountId: string
  syncJobId: string
}

export interface SyncStatusDto {
  syncJobId: string
  accountId: string
  mode: SyncMode
  status: SyncStatus
  discovered: number
  downloaded: number
  failed: number
  remaining: number
  estimatedSecondsRemaining: number | null
  failureReason: string | null
  createdAt: string
  startedAt: string | null
  finishedAt: string | null
}

export interface InsightEvidence {
  games: number
  metric: MetricId | null
  metricName: string | null
  ownValue: number | null
  opponentValue: number | null
  percentAhead: number | null
  earlierWinRate: number | null
  recentWinRate: number | null
}

export interface Insight {
  type: InsightType
  priority: number
  segment: string
  role: Role | null
  championClass: ChampionClass | null
  championId: number | null
  championName: string | null
  opponentClass: ChampionClass | null
  suggestsAbandoning: boolean
  text: string
  evidence: InsightEvidence
}

export interface RoleShare {
  role: Role
  kind: RoleKind | null
  games: number
  share: number
}

export interface AccountSummary {
  accountId: string
  riotId: string
  games: number
  wins: number
  losses: number
  netWins: number
  winRate: WinRate
  remakesExcluded: number
  unclassifiable: number
  currentRanks: Rank[]
  roles: RoleShare[]
  principalRole: Role | null
  topInsights: Insight[]
}

export interface NetWinsPoint {
  matchId: string
  startedAt: string
  win: boolean
  cumulative: number
}

export interface NetWinsWeek {
  weekStart: string
  games: number
  wins: number
  losses: number
  netWins: number
  cumulativeAtEnd: number
}

export interface NetWinsCurve {
  accountId: string
  role: Role | null
  granularity: NetWinsGranularity | null
  total: number
  points: NetWinsPoint[]
  weekly: NetWinsWeek[]
}

export interface BreakPoint {
  gameNumber: number
  matchId: string
  startedAt: string
  slopeBefore: number
  slopeAfter: number
  gamesCompared: number
  netPerGameBefore: number
  netPerGameAfter: number
  roles: { role: Role; before: number; after: number }[]
  classes: { championClass: ChampionClass; before: number; after: number }[]
  championsStarted: { championId: number; name: string | null; gamesBefore: number; gamesAfter: number }[]
  championsDropped: { championId: number; name: string | null; gamesBefore: number; gamesAfter: number }[]
  metrics: { metric: MetricId; name: string; before: number; after: number }[]
  explanation: string
}

export interface BreakPoints {
  accountId: string
  games: number
  minimumGames: number
  points: BreakPoint[]
}

export interface ClassSegment {
  championClass: ChampionClass
  stats: SegmentStats
}

export interface LaneComparison {
  metric: MetricId
  metricName: string
  direction: MetricDirection
  unit: MetricUnit
  weight: number
  requiresTimeline: boolean
  games: number
  meanDiff: number
  medianDiff: number
  percentAhead: number
  ownMean: number
  opponentMean: number
}

export interface WinFactor {
  metric: MetricId
  metricName: string
  direction: MetricDirection
  unit: MetricUnit
  isLaneDiff: boolean
  wins: number
  losses: number
  winMean: number
  lossMean: number
  effectSize: number
  magnitude: EffectMagnitude
  isRelevant: boolean
}

export interface WinFactors {
  wins: number
  losses: number
  requiredWins: number
  requiredLosses: number
  isSampleSufficient: boolean
  factors: WinFactor[]
  explanation: string
}

export interface RoleReport {
  accountId: string
  role: Role
  kind: RoleKind | null
  stats: SegmentStats
  classes: ClassSegment[]
  laneComparisons: LaneComparison[]
  winFactors: WinFactors
  insights: Insight[]
}

export interface ChampionPoolEntry {
  championId: number
  name: string | null
  games: number
  wins: number
  losses: number
  netWins: number
  winRate: WinRate
  goldAt15LaneDiff: number | null
  laneDiffGames: number
  tier: ChampionTier
  trend: { earlierWinRate: number; recentWinRate: number; change: number } | null
}

export interface ChampionPool {
  accountId: string
  role: Role
  requiredGames: number
  champions: ChampionPoolEntry[]
  insights: Insight[]
}

export interface ClassMatchup {
  opponentClass: ChampionClass
  games: number
  wins: number
  losses: number
  netWins: number
  winRate: WinRate
  goldAt15LaneDiff: number | null
  laneDiffGames: number
}

export interface ChampionMatchups {
  championId: number
  name: string | null
  games: number
  wins: number
  losses: number
  netWins: number
  winRate: WinRate
  profile: MatchupProfile
  byOpponentClass: ClassMatchup[]
}

export interface Matchups {
  accountId: string
  role: Role
  gamesWithoutOpponentClass: number
  byOpponentClass: ClassMatchup[]
  champions: ChampionMatchups[]
  insights: Insight[]
}

export interface AskResult {
  answer: string
  toolsUsed: string[]
  basedOn: string | null
}

export interface AnalysisFilter {
  queue: QueueFilter
}
