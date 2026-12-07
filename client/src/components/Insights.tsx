import type { Insight, InsightType } from '../api/types'
import { games, percent, roleNames } from '../lib/format'

/** Prioridad 0–100 del InsightEngine en tres niveles para leerla de un vistazo; el número sigue en la evidencia. */
function priorityBadge(priority: number): { label: string; className: string } {
  if (priority >= 70) return { label: 'Prioridad alta', className: 'badge badge-gold' }
  if (priority >= 40) return { label: 'Prioridad media', className: 'badge badge-cyan' }
  return { label: 'Prioridad baja', className: 'badge' }
}

const typeBadge: Record<InsightType, string> = {
  Fortaleza: 'badge badge-ok', Ajuste: 'badge badge-bad', Pool: 'badge badge-cyan', Matchup: 'badge badge-cyan',
  Tendencia: 'badge badge-cyan', MuestraInsuficiente: 'badge',
}

const typeNames: Record<InsightType, string> = {
  Fortaleza: 'Fortaleza', Ajuste: 'Ajuste', Pool: 'Pool', Matchup: 'Matchup', Tendencia: 'Tendencia', MuestraInsuficiente: 'Muestra insuficiente',
}

function Evidence({ insight }: { insight: Insight }) {
  const e = insight.evidence
  return (
    <dl className="evidence">
      <dt>Segmento</dt>
      <dd>{insight.segment}{insight.role ? ` (${roleNames[insight.role]})` : ''}</dd>
      <dt>Muestra</dt>
      <dd>{games(e.games)}</dd>
      {e.metricName && (
        <>
          <dt>Métrica</dt>
          <dd>{e.metricName}</dd>
        </>
      )}
      {e.ownValue !== null && e.opponentValue !== null && (
        <>
          <dt>Vos contra tu rival</dt>
          <dd>
            {e.ownValue.toLocaleString('es-AR', { maximumFractionDigits: 2 })} contra{' '}
            {e.opponentValue.toLocaleString('es-AR', { maximumFractionDigits: 2 })}
          </dd>
        </>
      )}
      {e.percentAhead !== null && (
        <>
          <dt>Partidas superando al rival</dt>
          <dd>{percent(e.percentAhead)}</dd>
        </>
      )}
      {e.earlierWinRate !== null && e.recentWinRate !== null && (
        <>
          <dt>Winrate primeras y últimas partidas</dt>
          <dd>
            {percent(e.earlierWinRate)} → {percent(e.recentWinRate)}
          </dd>
        </>
      )}
      <dt>Prioridad</dt>
      <dd>{insight.priority} de 100</dd>
    </dl>
  )
}

/** Lista de insights con su texto y la evidencia numérica expandible (RF-16 CA2). */
export function Insights({ insights, empty }: { insights: Insight[]; empty: string }) {
  if (insights.length === 0) return <p className="muted">{empty}</p>
  return (
    <ul className="insights">
      {insights.map((insight, index) => (
        <li key={`${insight.type}-${insight.segment}-${insight.evidence.metric ?? ''}-${index}`} className={`insight insight-${insight.type}`}>
          <div className="insight-head">
            <span className={typeBadge[insight.type]}>{typeNames[insight.type]}</span>
            <span className={priorityBadge(insight.priority).className}>{priorityBadge(insight.priority).label}</span>
            <span className="badge">en {games(insight.evidence.games)}</span>
          </div>
          <p>{insight.text}</p>
          <details>
            <summary>Ver evidencia numérica</summary>
            <Evidence insight={insight} />
          </details>
        </li>
      ))}
    </ul>
  )
}
