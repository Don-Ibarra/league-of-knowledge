import { Area, CartesianGrid, ComposedChart, Line, ReferenceDot, ReferenceLine, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts'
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

// Colores del tema oscuro (index.css): la curva en dorado y los quiebres en cian, ambos AA sobre el fondo del gráfico.
const colors = { line: '#e3b955', marker: '#5ccfe6', grid: '#2a3442', axis: '#9fabba' }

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
  const markers = breakPoints.flatMap((p, i) => {
    const x = breakX(p, curve, granularity)
    const row = x === null ? undefined : data.find((r) => r.x === x)
    return row ? [{ key: p.matchId, index: i + 1, x: row.x, y: row.cumulative }] : []
  })

  return (
    <figure className="chart">
      <div className="chart-area" aria-hidden="true">
        <ResponsiveContainer width="100%" height={320}>
          <ComposedChart data={data} margin={{ top: 24, right: 20, bottom: 8, left: 0 }}>
            <defs>
              <linearGradient id="curva-relleno" x1="0" y1="0" x2="0" y2="1">
                <stop offset="0%" stopColor={colors.line} stopOpacity={0.28} />
                <stop offset="100%" stopColor={colors.line} stopOpacity={0} />
              </linearGradient>
            </defs>
            <CartesianGrid stroke={colors.grid} strokeDasharray="3 3" vertical={false} />
            <XAxis dataKey="x" tick={{ fill: colors.axis, fontSize: 12 }} stroke={colors.grid}
              tickFormatter={(x: string) => (granularity === 'Week' ? date(x).slice(0, 5) : x)} minTickGap={24} />
            <YAxis tick={{ fill: colors.axis, fontSize: 12 }} stroke={colors.grid} allowDecimals={false} width={40} />
            <ReferenceLine y={0} stroke={colors.axis} />
            {markers.map((m) => (
              <ReferenceLine key={`l-${m.key}`} x={m.x} stroke={colors.marker} strokeDasharray="4 3" />
            ))}
            <Tooltip
              contentStyle={{ background: '#1c2430', border: '1px solid #3b4757', borderRadius: 8, color: '#e6ebf1' }}
              labelStyle={{ color: '#9fabba' }}
              itemStyle={{ color: '#e6ebf1' }}
              labelFormatter={(_, payload) => (payload?.[0]?.payload as Row | undefined)?.label ?? ''}
              formatter={(value, _name, item) => [`${signed(Number(value), 0)} (${(item.payload as Row).detail})`, 'Victorias netas']}
            />
            <Area type="monotone" dataKey="cumulative" stroke="none" fill="url(#curva-relleno)" isAnimationActive={false}
              tooltipType="none" />
            <Line type="monotone" dataKey="cumulative" stroke={colors.line} strokeWidth={2.25}
              dot={granularity === 'Week' || data.length <= 60 ? { r: 2.5, fill: colors.line } : false}
              activeDot={{ r: 5, fill: colors.line, stroke: '#0a0d12', strokeWidth: 2 }} isAnimationActive={false} />
            {markers.map((m) => (
              <ReferenceDot key={`d-${m.key}`} x={m.x} y={m.y} r={9} fill={colors.marker} stroke="#0a0d12" strokeWidth={2}
                label={{ value: String(m.index), fill: '#0a0d12', fontSize: 11, fontWeight: 800 }} />
            ))}
          </ComposedChart>
        </ResponsiveContainer>
      </div>
      <p className="legend" aria-hidden="true">
        <span><span className="legend-line" />Victorias netas acumuladas</span>
        {markers.length > 0 && <span><span className="legend-line dashed" />Punto de quiebre (número = tarjeta de abajo)</span>}
      </p>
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
                <th scope="col" className="num">Acumulado</th>
              </tr>
            </thead>
            <tbody>
              {data.map((row) => (
                <tr key={row.x}>
                  <th scope="row">{row.label}</th>
                  <td>{row.detail}</td>
                  <td className="num">{signed(row.cumulative, 0)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </details>
    </figure>
  )
}
