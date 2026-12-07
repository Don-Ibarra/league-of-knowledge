import { useCallback, useEffect, useState } from 'react'
import { api } from './api/client'
import type { QueueFilter } from './api/types'
import { Tabs } from './components/Tabs'
import { useKnownAccounts } from './lib/accounts'
import { ChatScreen } from './screens/ChatScreen'
import { CuentasScreen } from './screens/CuentasScreen'
import { ResumenScreen } from './screens/ResumenScreen'
import { RolScreen } from './screens/RolScreen'

type Screen = 'cuentas' | 'resumen' | 'rol' | 'chat'

const screens: { key: Screen; label: string }[] = [
  { key: 'cuentas', label: 'Cuentas y sincronización' },
  { key: 'resumen', label: 'Resumen' },
  { key: 'rol', label: 'Detalle por rol' },
  { key: 'chat', label: 'Preguntas' },
]

const queues: { key: QueueFilter; label: string }[] = [
  { key: 'All', label: 'Todas' },
  { key: 'Solo', label: 'Solo/Duo' },
  { key: 'Flex', label: 'Flex' },
]

// Cuenta de demo del seed (§10.4): se ofrece sola si el build la conoce.
const demoAccountId = import.meta.env.VITE_DEMO_ACCOUNT_ID as string | undefined

export default function App() {
  const known = useKnownAccounts()
  const { selectedId, remember, select } = known
  const [screen, setScreen] = useState<Screen>(selectedId ? 'resumen' : 'cuentas')
  const [queue, setQueue] = useState<QueueFilter>('All')
  const [adminKey, setAdminKey] = useState('')
  // Sube cuando termina una sincronización para que las pantallas vuelvan a pedir sus datos.
  const [version, setVersion] = useState(0)
  const onSynced = useCallback(() => setVersion((v) => v + 1), [])

  useEffect(() => {
    if (!demoAccountId || known.accounts.some((a) => a.id === demoAccountId)) return
    api.getAccount(demoAccountId)
      .then((account) => {
        remember({ id: account.id, riotId: account.riotId })
        if (!selectedId) {
          select(account.id)
          setScreen('resumen')
        }
      })
      .catch(() => undefined)
  }, [known.accounts, remember, select, selectedId])

  const current = known.accounts.find((a) => a.id === selectedId)
  const needsAccount = screen !== 'cuentas' && !selectedId

  return (
    <>
      <a className="skip" href="#contenido">Saltar al contenido</a>
      <header className="header">
        <div className="brand">
          <span className="brand-mark" aria-hidden="true">LK</span>
          <div>
            <h1>League of Knowledge</h1>
            <p className="brand-sub">Analítica post-partida de tus ranked</p>
          </div>
        </div>
        <p className="account-pill">
          {current ? <>Analizando <strong>{current.riotId}</strong></> : 'Elegí una cuenta para empezar'}
        </p>
      </header>
      <main id="contenido">
        <div className="toolbar">
          <fieldset className="segmented">
            <legend>Cola</legend>
            {queues.map((q) => (
              <label key={q.key}>
                <input type="radio" name="cola" checked={queue === q.key} onChange={() => setQueue(q.key)} />
                <span>{q.label}</span>
              </label>
            ))}
          </fieldset>
        </div>
        <Tabs tabs={screens} active={screen} onChange={setScreen} label="Pantallas">
          {needsAccount ? (
            <p className="note">
              Primero elegí o registrá una cuenta en <button type="button" className="link" onClick={() => setScreen('cuentas')}>Cuentas y sincronización</button>.
            </p>
          ) : screen === 'cuentas' ? (
            <CuentasScreen accounts={known.accounts} selectedId={selectedId} adminKey={adminKey} onAdminKey={setAdminKey}
              onRemember={remember} onSelect={select} onForget={known.forget} onSynced={onSynced} />
          ) : screen === 'resumen' ? (
            <ResumenScreen accountId={selectedId!} filter={{ queue }} version={version} />
          ) : screen === 'rol' ? (
            <RolScreen accountId={selectedId!} filter={{ queue }} version={version} />
          ) : (
            <ChatScreen key={selectedId} accountId={selectedId!} />
          )}
        </Tabs>
      </main>
      <footer className="footer muted small">
        Los números salen del análisis determinístico de tus partidas ranked; ningún dato identifica a otros jugadores.
      </footer>
    </>
  )
}
