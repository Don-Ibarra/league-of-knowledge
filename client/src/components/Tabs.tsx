import { useId, useRef, type KeyboardEvent, type ReactNode } from 'react'

export interface Tab<K extends string> {
  key: K
  label: string
}

/** Pestañas accesibles (patrón WAI-ARIA): flechas, Inicio y Fin mueven el foco y activan la pestaña. */
export function Tabs<K extends string>({
  tabs, active, onChange, label, children, sub = false,
}: { tabs: Tab<K>[]; active: K; onChange: (key: K) => void; label: string; children: ReactNode; sub?: boolean }) {
  const id = useId()
  const refs = useRef<(HTMLButtonElement | null)[]>([])

  function onKeyDown(event: KeyboardEvent, index: number) {
    const last = tabs.length - 1
    const targets: Record<string, number> = { ArrowRight: index === last ? 0 : index + 1, ArrowLeft: index === 0 ? last : index - 1, Home: 0, End: last }
    const next = targets[event.key]
    const tab = next === undefined ? undefined : tabs[next]
    if (next === undefined || !tab) return
    event.preventDefault()
    refs.current[next]?.focus()
    onChange(tab.key)
  }

  return (
    <div className="tabs">
      <div role="tablist" aria-label={label} className={sub ? 'tablist sub' : 'tablist'}>
        {tabs.map((tab, index) => (
          <button
            key={tab.key}
            ref={(element) => {
              refs.current[index] = element
            }}
            role="tab"
            id={`${id}-tab-${tab.key}`}
            aria-selected={tab.key === active}
            aria-controls={`${id}-panel`}
            tabIndex={tab.key === active ? 0 : -1}
            onClick={() => onChange(tab.key)}
            onKeyDown={(event) => onKeyDown(event, index)}
          >
            {tab.label}
          </button>
        ))}
      </div>
      <div role="tabpanel" id={`${id}-panel`} aria-labelledby={`${id}-tab-${active}`} tabIndex={0} className="tabpanel">
        {children}
      </div>
    </div>
  )
}
