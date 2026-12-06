import { lazy, Suspense, useState } from 'react'
import { api } from '../api/client'
import type { AnalysisFilter, BreakPoint, NetWinsGranularity } from '../api/types'
import { Insights } from '../components/Insights'
import { Loading } from '../components/Loading'
import { Problem } from '../components/Problem'
import { Stat } from '../components/Stat'
import { classNames, date, games, metricValue, number, percent, rank, ratioMetrics, roleNames, signed } from '../lib/format'
import { useApi } from '../lib/useApi'

// Recharts pesa más que el resto del cliente junto: se baja recién cuando hace falta dibujar la curva.
const NetWinsChart = lazy(() => import('../components/NetWinsChart').then((m) => ({ default: m.NetWinsChart })))

export function ResumenScreen({ accountId, filter, version }: { accountId: string; filter: AnalysisFilter; version: number }) {
  const [granularity, setGranularity] = useState<NetWinsGranularity>('Match')
  const summary = useApi(() => api.getSummary(accountId, filter), [accountId, filter.queue, version])
  const curve = useApi(() => api.getNetWins(accountId, filter, granularity), [accountId, filter.queue, granularity, version])
  const breakPoints = useApi(() => api.getBreakPoints(accountId, filter), [accountId, filter.queue, version])

  return (
    <div className="stack">
      <section aria-labelledby="resumen-titulo" className="card">
        <h2 id="resumen-titulo">Resumen</h2>
        {summary.state === 'loading' && <Loading what="el resumen" />}
        {summary.state === 'error' && <Problem error={summary.error} />}
        {summary.state === 'ok' && (() => {
          const s = summary.data
          const sample = `en ${games(s.games)}`
          return (
            <>
              <p className="muted small">
                {s.riotId}. Se excluyeron {games(s.remakesExcluded)} por remake
                {s.unclassifiable > 0 && ` y ${games(s.unclassifiable)} sin rol`}.
              </p>
              <dl className="stats">
                <Stat label="Victorias netas" value={signed(s.netWins, 0)} sample={sample} />
                <Stat label="Victorias" value={number(s.wins)} sample={sample} />
                <Stat label="Derrotas" value={number(s.losses)} sample={sample} />
                <Stat label="Winrate" value={percent(s.winRate.value)}
                  sample={`${sample}; IC 95 %: ${percent(s.winRate.wilsonLower)}–${percent(s.winRate.wilsonUpper)}`} />
                <Stat label="Rango actual" value={s.currentRanks.length === 0 ? 'Sin rango' : s.currentRanks.map(rank).join(' · ')} />
              </dl>

              <h3>Roles</h3>
              {s.roles.length === 0 ? <p className="muted">Sin partidas con rol.</p> : (
                <div className="table-wrap">
                  <table>
                    <caption>Partidas por rol {s.principalRole && `(rol principal: ${roleNames[s.principalRole]})`}</caption>
                    <thead>
                      <tr><th scope="col">Rol</th><th scope="col">Tipo</th><th scope="col">Partidas</th><th scope="col">Porcentaje</th></tr>
                    </thead>
                    <tbody>
                      {s.roles.map((r) => (
                        <tr key={r.role} className={r.kind === 'Principal' ? 'highlight' : undefined}>
                          <th scope="row">{roleNames[r.role]}</th>
                          <td>{r.kind ?? '—'}</td>
                          <td>{number(r.games)}</td>
                          <td>
                            <span className="bar" style={{ width: `${Math.round(r.share * 100)}%` }} aria-hidden="true" />
                            {percent(r.share)}
                          </td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              )}

              <h3>Lo más importante</h3>
              <Insights insights={s.topInsights} empty="Todavía no hay conclusiones con muestra suficiente." />
            </>
          )
        })()}
      </section>

      <section aria-labelledby="curva-titulo" className="card">
        <h2 id="curva-titulo">Curva de victorias netas</h2>
        <fieldset className="row">
          <legend>Granularidad</legend>
          {(['Match', 'Week'] as const).map((g) => (
            <label key={g}>
              <input type="radio" name="granularidad" checked={granularity === g} onChange={() => setGranularity(g)} />
              {g === 'Match' ? 'Por partida' : 'Por semana'}
            </label>
          ))}
        </fieldset>
        {curve.state === 'loading' && <Loading what="la curva" />}
        {curve.state === 'error' && <Problem error={curve.error} />}
        {curve.state === 'ok' && (
          <Suspense fallback={<Loading what="el gráfico" />}>
            <NetWinsChart curve={curve.data} granularity={granularity}
              breakPoints={breakPoints.state === 'ok' ? breakPoints.data.points : []} />
          </Suspense>
        )}
      </section>

      <section aria-labelledby="quiebres-titulo" className="card">
        <h2 id="quiebres-titulo">Puntos de quiebre</h2>
        {breakPoints.state === 'loading' && <Loading what="los puntos de quiebre" />}
        {breakPoints.state === 'error' && <Problem error={breakPoints.error} />}
        {breakPoints.state === 'ok' && (
          breakPoints.data.points.length === 0 ? (
            <p className="muted">
              {breakPoints.data.games < breakPoints.data.minimumGames
                ? `Hacen falta ${breakPoints.data.minimumGames} partidas para buscar puntos de quiebre; con estos filtros hay ${breakPoints.data.games}.`
                : `En ${games(breakPoints.data.games)} la curva no cambia de tendencia lo suficiente como para marcar un quiebre.`}
            </p>
          ) : (
            <ol className="break-points">
              {breakPoints.data.points.map((p) => <BreakPointItem key={p.matchId} point={p} />)}
            </ol>
          )
        )}
      </section>
    </div>
  )
}

function BreakPointItem({ point }: { point: BreakPoint }) {
  return (
    <li>
      <p>{point.explanation}</p>
      <details>
        <summary>Qué cambió alrededor del {date(point.startedAt)}</summary>
        <p className="small">
          Partida {point.gameNumber}. Se comparan {games(point.gamesCompared)} antes y {games(point.gamesCompared)} después:
          {' '}{signed(point.netPerGameBefore, 2)} → {signed(point.netPerGameAfter, 2)} victorias netas por partida.
        </p>
        <ul className="small">
          {point.roles.map((r) => <li key={r.role}>{roleNames[r.role]}: {percent(r.before)} → {percent(r.after)} de las partidas</li>)}
          {point.classes.map((c) => <li key={c.championClass}>{classNames[c.championClass]}: {percent(c.before)} → {percent(c.after)}</li>)}
          {point.championsStarted.map((c) => (
            <li key={`+${c.championId}`}>Empezaste {c.name ?? `el campeón ${c.championId}`}: {c.gamesBefore} → {c.gamesAfter} partidas</li>
          ))}
          {point.championsDropped.map((c) => (
            <li key={`-${c.championId}`}>Dejaste {c.name ?? `el campeón ${c.championId}`}: {c.gamesBefore} → {c.gamesAfter} partidas</li>
          ))}
          {point.metrics.map((m) => (
            <li key={m.metric}>{m.name}: {metricValue(m.before, ratioMetrics.has(m.metric) ? 'Ratio' : 'Number')} → {metricValue(m.after, ratioMetrics.has(m.metric) ? 'Ratio' : 'Number')}</li>
          ))}
        </ul>
      </details>
    </li>
  )
}

