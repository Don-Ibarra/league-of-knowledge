import { useState, type ReactNode } from 'react'
import { api } from '../api/client'
import type { AnalysisFilter, ChampionPool, ChampionPoolEntry, MatchupProfile, Matchups, Role, RoleReport } from '../api/types'
import { Insights } from '../components/Insights'
import { Loading } from '../components/Loading'
import { Problem } from '../components/Problem'
import { Stat, WilsonBar } from '../components/Stat'
import { Tabs } from '../components/Tabs'
import {
  classNames, games, metricValue, toneOf, number, percent, profileNames, roleNames, roles, signed, signedMetric, tierNames, winRate,
} from '../lib/format'
import { useApi, type Remote as RemoteValue } from '../lib/useApi'

type Section = 'insights' | 'rival' | 'factores' | 'pool' | 'matchups'

const sections: { key: Section; label: string }[] = [
  { key: 'insights', label: 'Insights' },
  { key: 'rival', label: 'Contra tu rival' },
  { key: 'factores', label: 'Factores de victoria' },
  { key: 'pool', label: 'Pool de campeones' },
  { key: 'matchups', label: 'Matchups' },
]

const champion = (name: string | null, id: number) => name ?? `Campeón ${id}`

export function RolScreen({ accountId, filter, version }: { accountId: string; filter: AnalysisFilter; version: number }) {
  const [role, setRole] = useState<Role>('Mid')
  const [section, setSection] = useState<Section>('insights')
  const report = useApi(() => api.getRoleReport(accountId, role, filter), [accountId, role, filter.queue, version])
  const pool = useApi(() => api.getChampionPool(accountId, role, filter), [accountId, role, filter.queue, version])
  const matchups = useApi(() => api.getMatchups(accountId, role, filter), [accountId, role, filter.queue, version])

  return (
    <section aria-labelledby="rol-titulo" className="card">
      <div className="card-head">
        <h2 id="rol-titulo">Detalle de {roleNames[role]}</h2>
        <fieldset className="segmented">
          <legend>Rol</legend>
          {roles.map((r) => (
            <label key={r}>
              <input type="radio" name="rol" checked={role === r} onChange={() => setRole(r)} />
              <span>{roleNames[r]}</span>
            </label>
          ))}
        </fieldset>
      </div>

      {report.state === 'ok' && <RoleStats report={report.data} />}

      <Tabs tabs={sections} active={section} onChange={setSection} label="Secciones del rol" sub>
        {section === 'pool' ? <Remote value={pool} what="el pool">{(p) => <PoolView pool={p} />}</Remote>
          : section === 'matchups' ? <Remote value={matchups} what="los matchups">{(m) => <MatchupsView matchups={m} />}</Remote>
          : (
            <Remote value={report} what="el reporte del rol">
              {(r) => section === 'insights' ? <Insights insights={r.insights} empty="No hay insights para este rol con estos filtros." />
                : section === 'rival' ? <RivalView report={r} />
                : <FactorsView report={r} />}
            </Remote>
          )}
      </Tabs>
    </section>
  )
}

function Remote<T>({ value, what, children }: {
  value: RemoteValue<T>
  what: string
  children: (data: T) => ReactNode
}) {
  if (value.state === 'loading') return <Loading what={what} />
  if (value.state === 'error') return <Problem error={value.error} />
  return <>{children(value.data)}</>
}

function RoleStats({ report }: { report: RoleReport }) {
  const s = report.stats
  const sample = `en ${games(s.games)}`
  return (
    <>
      <dl className="stats">
        <Stat label="Victorias netas" value={signed(s.netWins, 0)} sample={sample} tone={toneOf(s.netWins)} />
        <Stat label="Winrate" value={percent(s.winRate.value)} tone="cyan"
          sample={`${sample}; IC 95 % (Wilson): ${percent(s.winRate.wilsonLower)}–${percent(s.winRate.wilsonUpper)}`}>
          <WilsonBar rate={s.winRate} />
        </Stat>
        <Stat label="Tipo de rol" value={report.kind ?? 'Sin partidas'} tone={report.kind === 'Principal' ? 'gold' : 'neutral'} sample={sample} />
      </dl>
      {!s.isSampleSufficient && (
        <p className="note">Con {games(s.games)} todavía no hay muestra suficiente: hacen falta {s.requiredGames} para sacar conclusiones.</p>
      )}
      {report.classes.length > 0 && (
        <div className="table-wrap">
          <table>
            <caption>Clases de campeón jugadas en {roleNames[report.role]}</caption>
            <thead><tr><th scope="col">Clase</th><th scope="col" className="num">Partidas</th><th scope="col" className="num">Victorias netas</th><th scope="col">Winrate</th></tr></thead>
            <tbody>
              {report.classes.map((c) => (
                <tr key={c.championClass}>
                  <th scope="row">{classNames[c.championClass]}</th>
                  <td className="num">{number(c.stats.games)}</td>
                  <td className="num">{signed(c.stats.netWins, 0)}</td>
                  <td>{winRate(c.stats.winRate)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </>
  )
}

function RivalView({ report }: { report: RoleReport }) {
  if (report.laneComparisons.length === 0) return <p className="muted">No hay partidas con un rival de línea único para comparar.</p>
  return (
    <div className="table-wrap">
      <table>
        <caption>Tus métricas contra las de tu rival de línea</caption>
        <thead>
          <tr>
            <th scope="col">Métrica</th><th scope="col">Vos</th><th scope="col">Rival</th><th scope="col">Diferencia media</th>
            <th scope="col">Mediana</th><th scope="col">Ventaja (partidas en que lo superás)</th><th scope="col">Muestra</th>
          </tr>
        </thead>
        <tbody>
          {report.laneComparisons.map((c) => (
            <tr key={c.metric}>
              <th scope="row">{c.metricName}{c.direction === 'LowerIsBetter' && <span className="muted small"> (menos es mejor)</span>}</th>
              <td>{metricValue(c.ownMean, c.unit)}</td>
              <td>{metricValue(c.opponentMean, c.unit)}</td>
              <td>{signedMetric(c.meanDiff, c.unit)}</td>
              <td>{signedMetric(c.medianDiff, c.unit)}</td>
              <td><Edge ratio={c.percentAhead} /></td>
              <td className="num">en {games(c.games)}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}

/** Ventaja contra el rival: barra centrada en 50 % de partidas superándolo, con la palabra además del color. */
function Edge({ ratio }: { ratio: number }) {
  const offset = ratio - 0.5
  const label = Math.abs(offset) < 0.05 ? 'Parejo' : offset > 0 ? 'Ventaja' : 'Desventaja'
  return (
    <span className="edge">
      <span className="diverge" aria-hidden="true">
        <span className={`diverge-fill ${offset >= 0 ? 'pos' : 'neg'}`} style={{ width: `${Math.min(50, Math.abs(offset) * 100)}%` }} />
      </span>
      <span className="small">
        <span className={label === 'Ventaja' ? 'ok' : label === 'Desventaja' ? 'bad' : 'muted'}>{label}</span>{' '}
        <span className="num">{percent(ratio)}</span>
      </span>
    </span>
  )
}

/** d de Cohen como barra divergente; desde |d| = 1,5 llena media barra. */
function EffectBar({ d }: { d: number }) {
  return (
    <span className="edge">
      <span className="diverge" aria-hidden="true">
        <span className={`diverge-fill ${d >= 0 ? 'pos' : 'neg'}`} style={{ width: `${Math.min(50, (Math.abs(d) / 1.5) * 50)}%` }} />
      </span>
      <span className="num small">{signed(d, 2)}</span>
    </span>
  )
}

const magnitudeNames = { Negligible: 'Despreciable', Small: 'Chico', Medium: 'Mediano', Large: 'Grande' } as const

function FactorsView({ report }: { report: RoleReport }) {
  const f = report.winFactors
  return (
    <>
      <p>{f.explanation}</p>
      <p className="muted small">
        {f.wins} victorias y {f.losses} derrotas (hacen falta {f.requiredWins} y {f.requiredLosses}). El tamaño de efecto es la d de
        Cohen: desde 0,5 la métrica separa claramente tus victorias de tus derrotas.
      </p>
      {f.factors.length > 0 && (
        <div className="table-wrap">
          <table>
            <caption>Qué separa tus victorias de tus derrotas</caption>
            <thead>
              <tr>
                <th scope="col">Métrica</th><th scope="col">Al ganar</th><th scope="col">Al perder</th>
                <th scope="col">d de Cohen</th><th scope="col">Efecto</th><th scope="col">Muestra</th>
              </tr>
            </thead>
            <tbody>
              {f.factors.map((x) => (
                <tr key={x.metric} className={x.isRelevant ? 'highlight' : undefined}>
                  <th scope="row">{x.metricName}{x.isLaneDiff && <span className="muted small"> (contra tu rival)</span>}</th>
                  <td>{x.isLaneDiff ? signedMetric(x.winMean, x.unit) : metricValue(x.winMean, x.unit)}</td>
                  <td>{x.isLaneDiff ? signedMetric(x.lossMean, x.unit) : metricValue(x.lossMean, x.unit)}</td>
                  <td><EffectBar d={x.effectSize} /></td>
                  <td>
                    {magnitudeNames[x.magnitude]}{' '}
                    {x.isRelevant && <span className="badge badge-gold">Relevante</span>}
                  </td>
                  <td className="num">en {games(x.wins + x.losses)} ({x.wins} G, {x.losses} P)</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </>
  )
}

function Trend({ trend }: { trend: ChampionPoolEntry['trend'] }) {
  if (!trend) return <span className="muted small">Desde 20 partidas</span>
  const up = trend.recentWinRate > trend.earlierWinRate
  const flat = Math.abs(trend.recentWinRate - trend.earlierWinRate) < 0.005
  return (
    <span className={`num small ${flat ? 'muted' : up ? 'trend-up' : 'trend-down'}`}>
      {flat ? '■ Estable' : up ? '▲ Sube' : '▼ Baja'} {percent(trend.earlierWinRate)} → {percent(trend.recentWinRate)}
    </span>
  )
}

function PoolView({ pool }: { pool: ChampionPool }) {
  if (pool.champions.length === 0) return <p className="muted">No jugaste campeones en este rol con estos filtros.</p>
  return (
    <>
      <div className="table-wrap">
        <table>
          <caption>Pool de campeones (clasificación desde {pool.requiredGames} partidas)</caption>
          <thead>
            <tr>
              <th scope="col">Campeón</th><th scope="col" className="num">Partidas</th><th scope="col" className="num">Victorias netas</th><th scope="col">Winrate</th>
              <th scope="col">Oro al 15 contra el rival</th><th scope="col">Clasificación</th><th scope="col">Tendencia</th>
            </tr>
          </thead>
          <tbody>
            {pool.champions.map((c) => (
              <tr key={c.championId}>
                <th scope="row">{champion(c.name, c.championId)}</th>
                <td className="num">{number(c.games)}</td>
                <td className="num">{signed(c.netWins, 0)}</td>
                <td>{winRate(c.winRate)}</td>
                <td>{c.goldAt15LaneDiff === null ? 'Sin datos' : `${signed(c.goldAt15LaneDiff, 0)} en ${games(c.laneDiffGames)}`}</td>
                <td><span className={`badge tier-${c.tier}`}>{tierNames[c.tier]}</span></td>
                <td><Trend trend={c.trend} /></td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <h3>Insights del pool</h3>
      <Insights insights={pool.insights} empty="Ningún campeón tiene todavía evidencia para una conclusión." />
    </>
  )
}

const profileBadge: Record<MatchupProfile, string> = {
  Seguro: 'badge badge-ok', DependeDelMatchup: 'badge badge-cyan', SinVentaja: 'badge', SinEvidencia: 'badge tier-SinEvidencia',
}

function MatchupsView({ matchups }: { matchups: Matchups }) {
  return (
    <>
      {matchups.byOpponentClass.length === 0 ? <p className="muted">No hay partidas con un rival de línea identificado.</p> : (
        <div className="table-wrap">
          <table>
            <caption>Rendimiento según la clase de tu rival de línea</caption>
            <thead>
              <tr><th scope="col">Clase rival</th><th scope="col" className="num">Partidas</th><th scope="col" className="num">Victorias netas</th><th scope="col">Winrate</th><th scope="col">Oro al 15 contra el rival</th></tr>
            </thead>
            <tbody>
              {matchups.byOpponentClass.map((c) => (
                <tr key={c.opponentClass}>
                  <th scope="row">{classNames[c.opponentClass]}</th>
                  <td className="num">{number(c.games)}</td>
                  <td className="num">{signed(c.netWins, 0)}</td>
                  <td>{winRate(c.winRate)}</td>
                  <td>{c.goldAt15LaneDiff === null ? 'Sin datos' : `${signed(c.goldAt15LaneDiff, 0)} en ${games(c.laneDiffGames)}`}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {matchups.gamesWithoutOpponentClass > 0 && (
        <p className="muted small">{games(matchups.gamesWithoutOpponentClass)} sin rival de línea único o con un rival fuera del catálogo no entran.</p>
      )}
      {matchups.champions.length > 0 && (
        <div className="table-wrap">
          <table>
            <caption>Tus campeones según la clase del rival</caption>
            <thead>
              <tr><th scope="col">Campeón</th><th scope="col" className="num">Partidas</th><th scope="col">Perfil</th><th scope="col">Winrate por clase rival</th></tr>
            </thead>
            <tbody>
              {matchups.champions.map((c) => (
                <tr key={c.championId}>
                  <th scope="row">{champion(c.name, c.championId)}</th>
                  <td className="num">{number(c.games)}</td>
                  <td><span className={profileBadge[c.profile]}>{profileNames[c.profile]}</span></td>
                  <td>
                    {c.byOpponentClass.map((m) => `${classNames[m.opponentClass]}: ${percent(m.winRate.value)} en ${games(m.games)}`).join(' · ')}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      <h3>Insights de matchups</h3>
      <Insights insights={matchups.insights} empty="Ninguna clase rival ni campeón tiene todavía muestra suficiente para una conclusión." />
    </>
  )
}
