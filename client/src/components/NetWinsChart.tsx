import { CartesianGrid, Line, LineChart, ReferenceLine, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts'
import type { BreakPoint, NetWinsCurve, NetWinsGranularity } from '../api/types'
import { date, games, signed } from '../lib/format'

interface Row {
  x: string
  label: string
  cumulative: number
  detail: string
}

function rows(curve: NetWinsCurve, granularity: NetWinsGranularity): Row[] {
  return granularity === 'Match'
    ? curve.points.map((p, i) => ({
        x: String(i + 1),
        label: `Partida ${i + 1} (${date(p.startedAt)})`,
        cumulative: p.cumulative,
        detail: p.win ? 'Victoria' : 'Derrota',
      }))
    : curve.weekly.map((w) => ({
        x: w.weekStart,
        label: `Semana del ${date(w.weekStart)}`,
        cumulative: w.cumulativeAtEnd,
        detail: `${games(w.games)}: ${w.wins} ganadas, ${w.losses} perdidas (${signed(w.netWins, 0)})`,
      }))
}

/** Dónde cae cada punto de quiebre en el eje x: la partida por su id, o la semana que la contiene. */
function breakX(point: BreakPoint, curve: NetWinsCurve, granularity: NetWinsGranularity): string | null {
  if (granularity === 'Match') {
    const index = curve.points.findIndex((p) => p.matchId === point.matchId)
    return index < 0 ? null : String(index + 1)
  }
  const at = new Date(point.startedAt).getTime()
  const week = [...curve.weekly].reverse().find((w) => new Date(w.weekStart).getTime() <= at)
  return week?.weekStart ?? null
}

/**
 * Curva de victorias netas con los puntos de quiebre marcados. Los colores no son la única señal: cada
 * marcador lleva número y la misma información está en la tabla de abajo (RF-16 CA3).
 */
export function NetWinsChart({ curve, granularity, breakPoints }: {
  curve: NetWinsCurve
  granularity: NetWinsGranularity
  breakPoints: BreakPoint[]
}) {
  const data = rows(curve, granularity)
  if (data.length === 0) return <p className="muted">No hay partidas para dibujar la curva con estos filtros.</p>

  return (
    <figure className="chart">
      <div className="chart-area" aria-hidden="true">
        <ResponsiveContainer width="100%" height={300}>
          <LineChart data={data} margin={{ top: 16, right: 16, bottom: 8, left: 0 }}>
            <CartesianGrid stroke="#d0d7de" strokeDasharray="3 3" />
            <XAxis dataKey="x" tick={{ fill: '#3d4451', fontSize: 12 }}
              tickFormatter={(x: string) => (granularity === 'Week' ? date(x).slice(0, 5) : x)} minTickGap={24} />
            <YAxis tick={{ fill: '#3d4451', fontSize: 12 }} allowDecimals={false} />
            <ReferenceLine y={0} stroke="#3d4451" />
            {breakPoints.map((p, i) => {
              const x = breakX(p, curve, granularity)
              return x === null ? null : (
                <ReferenceLine key={p.matchId} x={x} stroke="#9a3412" strokeDasharray="4 2"
                  label={{ value: `Quiebre ${i + 1}`, position: 'insideTopLeft', fill: '#9a3412', fontSize: 12 }} />
              )
            })}
            <Tooltip
              labelFormatter={(_, payload) => (payload?.[0]?.payload as Row | undefined)?.label ?? ''}
              formatter={(value, _name, item) => [`${signed(Number(value), 0)} (${(item.payload as Row).detail})`, 'Victorias netas']}
            />
            <Line type="monotone" dataKey="cumulative" stroke="#1d4ed8" strokeWidth={2}
              dot={granularity === 'Week' || data.length <= 60} isAnimationActive={false} />
          </LineChart>
        </ResponsiveContainer>
      </div>
      <figcaption>
        Victorias netas acumuladas {granularity === 'Match' ? 'partida a partida' : 'por semana'}: termina en{' '}
        <strong>{signed(curve.total, 0)}</strong> en {games(curve.points.length)}.
        {breakPoints.length > 0 && ` Las líneas punteadas marcan ${breakPoints.length === 1 ? 'el punto' : `los ${breakPoints.length} puntos`} de quiebre.`}
      </figcaption>
      <details>
        <summary>Ver los datos en una tabla</summary>
        <div className="table-wrap">
          <table>
            <caption>Victorias netas acumuladas {granularity === 'Match' ? 'por partida' : 'por semana'}</caption>
            <thead>
              <tr>
                <th scope="col">{granularity === 'Match' ? 'Partida' : 'Semana'}</th>
                <th scope="col">Resultado</th>
                <th scope="col">Acumulado</th>
              </tr>
            </thead>
            <tbody>
              {data.map((row) => (
                <tr key={row.x}>
                  <th scope="row">{row.label}</th>
                  <td>{row.detail}</td>
                  <td>{signed(row.cumulative, 0)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </details>
    </figure>
  )
}
