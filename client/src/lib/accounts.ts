import { useCallback, useState } from 'react'

export interface KnownAccount {
  id: string
  riotId: string
}

const KEY = 'lok.cuentas'
const SELECTED = 'lok.cuentaSeleccionada'

function read(): KnownAccount[] {
  try {
    const parsed: unknown = JSON.parse(localStorage.getItem(KEY) ?? '[]')
    return Array.isArray(parsed)
      ? parsed.filter((a): a is KnownAccount => typeof a?.id === 'string' && typeof a?.riotId === 'string')
      : []
  } catch {
    return []
  }
}

/**
 * Cuentas que este navegador ya usó. La API no expone un listado de cuentas (§9.1), así que se recuerdan
 * localmente solo el id y el Riot ID públicos; nunca la clave de administración.
 */
export function useKnownAccounts() {
  const [accounts, setAccounts] = useState<KnownAccount[]>(read)
  const [selectedId, setSelectedId] = useState<string | null>(() => localStorage.getItem(SELECTED))

  const remember = useCallback((account: KnownAccount) => {
    setAccounts((current) => {
      const next = [account, ...current.filter((a) => a.id !== account.id)]
      localStorage.setItem(KEY, JSON.stringify(next))
      return next
    })
  }, [])

  const select = useCallback((id: string | null) => {
    setSelectedId(id)
    if (id) localStorage.setItem(SELECTED, id)
    else localStorage.removeItem(SELECTED)
  }, [])

  const forget = useCallback((id: string) => {
    setAccounts((current) => {
      const next = current.filter((a) => a.id !== id)
      localStorage.setItem(KEY, JSON.stringify(next))
      return next
    })
  }, [])

  return { accounts, selectedId, remember, select, forget }
}
