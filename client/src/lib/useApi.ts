import { useEffect, useRef, useState } from 'react'
import { ApiError } from '../api/client'

export type Remote<T> =
  | { state: 'loading' }
  | { state: 'error'; error: ApiError }
  | { state: 'ok'; data: T }

/**
 * Pide `load` cada vez que cambian las dependencias. El resultado queda asociado a las dependencias con que se
 * pidió: mientras llega uno nuevo se informa "cargando" y una respuesta vieja nunca pisa a la actual.
 */
export function useApi<T>(load: () => Promise<T>, deps: readonly unknown[]): Remote<T> {
  const key = JSON.stringify(deps)
  const [result, setResult] = useState<{ key: string; remote: Remote<T> } | null>(null)
  const loadRef = useRef(load)

  useEffect(() => {
    loadRef.current = load
  })

  useEffect(() => {
    let current = true
    loadRef.current()
      .then((data) => {
        if (current) setResult({ key, remote: { state: 'ok', data } })
      })
      .catch((error: unknown) => {
        if (!current) return
        const apiError = error instanceof ApiError ? error : new ApiError(0, { title: 'Error inesperado', detail: String(error) })
        setResult({ key, remote: { state: 'error', error: apiError } })
      })
    return () => {
      current = false
    }
  }, [key])

  return result?.key === key ? result.remote : { state: 'loading' }
}
