import { useEffect, useRef, useState, type FormEvent } from 'react'
import { api, ApiError } from '../api/client'
import type { Platform, SyncMode, SyncStatusDto } from '../api/types'
import { Problem } from '../components/Problem'
import type { KnownAccount } from '../lib/accounts'
import { date, duration, number, rank } from '../lib/format'
import { useApi } from '../lib/useApi'

const POLL_MS = 2000
const platforms: Platform[] = ['LA2', 'LA1', 'NA1', 'BR1']

interface Props {
  accounts: KnownAccount[]
  selectedId: string | null
  adminKey: string
  onAdminKey: (key: string) => void
  onRemember: (account: KnownAccount) => void
  onSelect: (id: string | null) => void
  onForget: (id: string) => void
  onSynced: () => void
}

export function CuentasScreen(props: Props) {
  const { accounts, selectedId, adminKey } = props
  return (
    <div className="stack">
      <section aria-labelledby="cuentas-titulo" className="card">
        <h2 id="cuentas-titulo">Cuenta analizada</h2>
        {accounts.length === 0 ? (
          <p className="muted">Todavía no elegiste ninguna cuenta. Registrá una o abrila con su identificador.</p>
        ) : (
          <fieldset>
            <legend>Cuentas usadas en este navegador</legend>
            {accounts.map((a) => (
              <div key={a.id} className="row">
                <label>
                  <input type="radio" name="cuenta" checked={a.id === selectedId} onChange={() => props.onSelect(a.id)} />
                  {a.riotId}
                </label>
                <button type="button" className="link" onClick={() => {
                  props.onForget(a.id)
                  if (a.id === selectedId) props.onSelect(null)
                }} aria-label={`Olvidar ${a.riotId}`}>
                  Olvidar
                </button>
              </div>
            ))}
          </fieldset>
        )}
        <OpenById onOpened={(a) => {
          props.onRemember(a)
          props.onSelect(a.id)
        }} />
        {selectedId && <AccountDetails id={selectedId} />}
      </section>

      <section aria-labelledby="admin-titulo" className="card">
        <h2 id="admin-titulo">Clave de administración</h2>
        <p className="muted small">
          Registrar y sincronizar piden el header <code>X-Admin-Key</code>. La clave queda solo en la memoria de esta pestaña: se
          pierde al recargar y nunca se guarda.
        </p>
        <label htmlFor="admin-key">Clave</label>
        <input id="admin-key" type="password" autoComplete="off" value={adminKey} onChange={(e) => props.onAdminKey(e.target.value)} />
      </section>

      <Register adminKey={adminKey} onRegistered={(a) => {
        props.onRemember(a)
        props.onSelect(a.id)
      }} />

      {selectedId && <Sync key={selectedId} accountId={selectedId} adminKey={adminKey} onSynced={props.onSynced} />}
    </div>
  )
}

function AccountDetails({ id }: { id: string }) {
  const account = useApi(() => api.getAccount(id), [id])
  if (account.state === 'loading') return null
  if (account.state === 'error') return <Problem error={account.error} />
  const a = account.data
  return (
    <dl className="facts">
      <dt>Riot ID</dt>
      <dd>{a.riotId} ({a.platform})</dd>
      <dt>Última sincronización</dt>
      <dd>{a.lastSyncedAt ? date(a.lastSyncedAt) : 'Nunca'}</dd>
      <dt>Rango actual</dt>
      <dd>{a.currentRanks.length === 0 ? 'Sin rango registrado' : a.currentRanks.map(rank).join(' · ')}</dd>
    </dl>
  )
}

function OpenById({ onOpened }: { onOpened: (account: KnownAccount) => void }) {
  const [id, setId] = useState('')
  const [error, setError] = useState<ApiError | null>(null)
  const [busy, setBusy] = useState(false)

  async function submit(event: FormEvent) {
    event.preventDefault()
    setBusy(true)
    setError(null)
    try {
      const account = await api.getAccount(id.trim())
      onOpened({ id: account.id, riotId: account.riotId })
      setId('')
    } catch (e) {
      setError(e as ApiError)
    } finally {
      setBusy(false)
    }
  }

  return (
    <form onSubmit={submit} className="inline-form">
      <label htmlFor="cuenta-id">Abrir una cuenta por su identificador</label>
      <div className="row">
        <input id="cuenta-id" value={id} onChange={(e) => setId(e.target.value)} placeholder="00000000-0000-0000-0000-000000000000"
          pattern="[0-9a-fA-F-]{36}" required />
        <button type="submit" disabled={busy}>Abrir</button>
      </div>
      {error && <Problem error={error} title="No se pudo abrir la cuenta" />}
    </form>
  )
}

function Register({ adminKey, onRegistered }: { adminKey: string; onRegistered: (account: KnownAccount) => void }) {
  const [riotId, setRiotId] = useState('')
  const [platform, setPlatform] = useState<Platform>('LA2')
  const [error, setError] = useState<ApiError | null>(null)
  const [message, setMessage] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  async function submit(event: FormEvent) {
    event.preventDefault()
    setBusy(true)
    setError(null)
    setMessage(null)
    try {
      const account = await api.registerAccount(riotId.trim(), platform, adminKey)
      onRegistered({ id: account.id, riotId: account.riotId })
      setMessage(`Listo: ${account.riotId} quedó seleccionada. Ahora sincronizala.`)
      setRiotId('')
    } catch (e) {
      setError(e as ApiError)
    } finally {
      setBusy(false)
    }
  }

  return (
    <section aria-labelledby="registro-titulo" className="card">
      <h2 id="registro-titulo">Registrar una cuenta</h2>
      <form onSubmit={submit}>
        <label htmlFor="riot-id">Riot ID</label>
        <input id="riot-id" value={riotId} onChange={(e) => setRiotId(e.target.value)} placeholder="Nombre#TAG" required
          aria-describedby="riot-id-ayuda" />
        <p id="riot-id-ayuda" className="muted small">Con el tag, por ejemplo DON IBARRA#TAXI.</p>
        <label htmlFor="plataforma">Región</label>
        <select id="plataforma" value={platform} onChange={(e) => setPlatform(e.target.value as Platform)}>
          {platforms.map((p) => <option key={p} value={p}>{p}</option>)}
        </select>
        <button type="submit" disabled={busy || !adminKey}>Registrar</button>
        {!adminKey && <p className="muted small">Cargá la clave de administración para registrar.</p>}
      </form>
      <div aria-live="polite">{message && <p className="ok">{message}</p>}</div>
      {error && <Problem error={error} title="No se pudo registrar la cuenta" />}
    </section>
  )
}

function Sync({ accountId, adminKey, onSynced }: { accountId: string; adminKey: string; onSynced: () => void }) {
  const [mode, setMode] = useState<SyncMode>('Incremental')
  const [jobId, setJobId] = useState<string | null>(null)
  const [status, setStatus] = useState<SyncStatusDto | null>(null)
  const [error, setError] = useState<ApiError | null>(null)
  const onSyncedRef = useRef(onSynced)

  useEffect(() => {
    onSyncedRef.current = onSynced
  })

  useEffect(() => {
    if (!jobId) return
    let active = true
    let timer: number | undefined
    async function poll() {
      try {
        const current = await api.getSyncStatus(accountId, jobId!)
        if (!active) return
        setStatus(current)
        if (current.status === 'Completed' || current.status === 'Failed') {
          if (current.status === 'Completed') onSyncedRef.current()
          return
        }
      } catch (e) {
        if (!active) return
        setError(e as ApiError)
        return
      }
      timer = window.setTimeout(poll, POLL_MS)
    }
    void poll()
    return () => {
      active = false
      window.clearTimeout(timer)
    }
  }, [accountId, jobId])

  async function start(event: FormEvent) {
    event.preventDefault()
    setError(null)
    setStatus(null)
    try {
      setJobId((await api.startSync(accountId, mode, adminKey)).syncJobId)
    } catch (e) {
      const apiError = e as ApiError
      // 409: ya hay una sincronización en curso; se sigue esa en lugar de mostrar un error.
      if (apiError.status === 409 && apiError.problem.activeSyncJobId) setJobId(apiError.problem.activeSyncJobId)
      else setError(apiError)
    }
  }

  const running = status !== null && (status.status === 'Pending' || status.status === 'Running')
  const processed = status ? status.downloaded + status.failed : 0

  return (
    <section aria-labelledby="sync-titulo" className="card">
      <h2 id="sync-titulo">Sincronización</h2>
      <form onSubmit={start} className="row">
        <label htmlFor="modo">Modo</label>
        <select id="modo" value={mode} onChange={(e) => setMode(e.target.value as SyncMode)}>
          <option value="Incremental">Solo partidas nuevas</option>
          <option value="Initial">Historial completo (último año)</option>
        </select>
        <button type="submit" disabled={!adminKey || running}>Sincronizar</button>
      </form>
      {!adminKey && <p className="muted small">Cargá la clave de administración para sincronizar.</p>}
      {error && <Problem error={error} title="No se pudo sincronizar" />}
      {status && (
        <div aria-live="polite" className="sync-status">
          <label htmlFor="progreso">
            {status.status === 'Pending' && 'En cola…'}
            {status.status === 'Running' && 'Descargando partidas…'}
            {status.status === 'Completed' && 'Sincronización terminada.'}
            {status.status === 'Failed' && 'La sincronización falló.'}
          </label>
          <progress id="progreso" max={Math.max(status.discovered, 1)} value={status.status === 'Completed' ? Math.max(status.discovered, 1) : processed} />
          <dl className="facts">
            <dt>Partidas descubiertas</dt>
            <dd>{number(status.discovered)}</dd>
            <dt>Descargadas</dt>
            <dd>{number(status.downloaded)}</dd>
            <dt>Con error</dt>
            <dd>{number(status.failed)}</dd>
            <dt>Faltan</dt>
            <dd>{number(status.remaining)}</dd>
            {running && status.estimatedSecondsRemaining !== null && (
              <>
                <dt>Tiempo estimado</dt>
                <dd>{duration(status.estimatedSecondsRemaining)}</dd>
              </>
            )}
          </dl>
          {status.failureReason && <p className="alert" role="alert">{status.failureReason}</p>}
        </div>
      )}
    </section>
  )
}
