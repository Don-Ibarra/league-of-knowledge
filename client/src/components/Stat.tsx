import type { ReactNode } from 'react'
import type { WinRate } from '../api/types'
import { percent, type Tone } from '../lib/format'

/** Un número destacado con su tamaño de muestra al lado (RF-16 CA2). */
export function Stat({ label, value, sample, tone = 'neutral', children }: {
  label: string
  value: ReactNode
  sample?: string
  tone?: Tone
  children?: ReactNode
}) {
  return (
    <div className={`stat stat-${tone}`}>
      <dt>{label}</dt>
      <dd>
        <span className="stat-value">{value}</span>
        {sample && <span className="stat-sample">{sample}</span>}
        {children && <div className="stat-extra">{children}</div>}
      </dd>
    </div>
  )
}

/** Franja del intervalo de Wilson al 95 % con el winrate observado y la referencia del 50 %. Decorativa: el texto lo dice. */
export function WilsonBar({ rate }: { rate: WinRate }) {
  const pct = (x: number) => `${Math.min(100, Math.max(0, x * 100))}%`
  return (
    <div className="ci" aria-hidden="true" title={`IC 95 %: ${percent(rate.wilsonLower)}–${percent(rate.wilsonUpper)}`}>
      <span className="ci-half" />
      <span className="ci-band" style={{ left: pct(rate.wilsonLower), width: pct(rate.wilsonUpper - rate.wilsonLower) }} />
      <span className="ci-mark" style={{ left: pct(rate.value) }} />
    </div>
  )
}
