import type { ReactNode } from 'react'

/** Un número destacado con su tamaño de muestra al lado (RF-16 CA2). */
export function Stat({ label, value, sample }: { label: string; value: ReactNode; sample?: string }) {
  return (
    <div className="stat">
      <dt>{label}</dt>
      <dd>
        <span className="stat-value">{value}</span>
        {sample && <span className="stat-sample">{sample}</span>}
      </dd>
    </div>
  )
}
