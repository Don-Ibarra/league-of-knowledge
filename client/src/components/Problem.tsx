import type { ApiError } from '../api/client'

/** Un ProblemDetails (RFC 9457) para el usuario: título, detalle y errores de validación por campo. */
export function Problem({ error, title }: { error: ApiError; title?: string }) {
  const { problem } = error
  const fieldErrors = Object.entries(problem.errors ?? {})
  return (
    <div className="alert" role="alert">
      <p className="alert-title">{title ?? problem.title ?? 'Algo salió mal'}</p>
      {problem.detail && <p>{problem.detail}</p>}
      {fieldErrors.length > 0 && (
        <ul>
          {fieldErrors.flatMap(([field, messages]) => messages.map((message) => <li key={`${field}-${message}`}>{message}</li>))}
        </ul>
      )}
      {problem.traceId && <p className="muted small">Código de seguimiento: {problem.traceId}</p>}
    </div>
  )
}
