import type { ChampionClass, ChampionTier, MatchupProfile, MetricUnit, Queue, Rank, Role, WinRate } from '../api/types'

const numero = new Intl.NumberFormat('es-AR', { maximumFractionDigits: 1 })
const fecha = new Intl.DateTimeFormat('es-AR', { day: '2-digit', month: '2-digit', year: 'numeric' })

export const roleNames: Record<Role, string> = { Top: 'Top', Jungle: 'Jungla', Mid: 'Mid', Bottom: 'Bot', Support: 'Soporte' }
export const roles: Role[] = ['Top', 'Jungle', 'Mid', 'Bottom', 'Support']

export const classNames: Record<ChampionClass, string> = {
  Fighter: 'Luchadores', Mage: 'Magos', Assassin: 'Asesinos', Tank: 'Tanques', Marksman: 'Tiradores', Support: 'Soportes',
}

export const tierNames: Record<ChampionTier, string> = {
  Fuerte: 'Fuerte', Debil: 'Débil', Neutral: 'Neutral', SinEvidencia: 'Sin evidencia',
}

export const profileNames: Record<MatchupProfile, string> = {
  Seguro: 'Seguro para elegir temprano', DependeDelMatchup: 'Depende del matchup', SinVentaja: 'Sin ventaja', SinEvidencia: 'Sin evidencia',
}

export const queueNames: Record<Queue, string> = { Solo: 'Solo/Duo', Flex: 'Flex' }

export const number = (value: number) => numero.format(value)

/** Métricas del catálogo (§6.3) que son proporciones: se muestran como porcentaje. */
export const ratioMetrics: ReadonlySet<string> = new Set(['KillParticipation', 'DamageShare'])

export const percent = (ratio: number) => `${numero.format(ratio * 100)} %`

/** Con signo explícito y menos tipográfico: "+3", "−2", "0". */
export function signed(value: number, digits = 1): string {
  const rounded = Number(value.toFixed(digits))
  if (rounded === 0) return '0'
  const text = new Intl.NumberFormat('es-AR', { maximumFractionDigits: digits }).format(Math.abs(rounded))
  return `${rounded > 0 ? '+' : '−'}${text}`
}

export const metricValue = (value: number, unit: MetricUnit) => (unit === 'Ratio' ? percent(value) : number(value))

export const signedMetric = (value: number, unit: MetricUnit) =>
  unit === 'Ratio' ? `${signed(value * 100)} pp` : signed(value)

export const games = (n: number) => (n === 1 ? '1 partida' : `${n} partidas`)

export const date = (iso: string) => fecha.format(new Date(iso))

export const winRate = (rate: WinRate) =>
  `${percent(rate.value)} (IC 95 %: ${percent(rate.wilsonLower)}–${percent(rate.wilsonUpper)})`

export const rank = (r: Rank) =>
  `${r.tier}${r.division ? ` ${r.division}` : ''} · ${r.leaguePoints} LP (${queueNames[r.queue]})`

export function duration(seconds: number): string {
  if (seconds < 60) return `${Math.max(1, Math.round(seconds))} s`
  const minutes = Math.round(seconds / 60)
  return minutes < 60 ? `${minutes} min` : `${Math.floor(minutes / 60)} h ${minutes % 60} min`
}

export type Tone = 'neutral' | 'gold' | 'cyan' | 'ok' | 'bad'

/** Tono de una cifra con signo: verde si suma, rojo si resta. El signo explícito acompaña al color. */
export const toneOf = (value: number): Tone => (value > 0 ? 'ok' : value < 0 ? 'bad' : 'neutral')
