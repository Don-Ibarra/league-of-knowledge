import { useState, type FormEvent } from 'react'
import { api, ApiError } from '../api/client'
import type { AskResult } from '../api/types'
import { Problem } from '../components/Problem'

const MAX = 500

interface Exchange {
  question: string
  result?: AskResult
  error?: ApiError
}

const ejemplos = [
  '¿Cómo me va en general y en qué rol juego más?',
  '¿Qué campeones me convienen en mid?',
  '¿Contra qué clase de rival me cuesta más?',
  '¿Cuándo empecé a subir?',
]

function errorTitle(error: ApiError): string {
  if (error.status === 503) return 'El asistente no está disponible'
  if (error.status === 429) return 'Hiciste muchas preguntas seguidas'
  return 'No se pudo responder'
}

export function ChatScreen({ accountId }: { accountId: string }) {
  const [question, setQuestion] = useState('')
  const [history, setHistory] = useState<Exchange[]>([])
  const [busy, setBusy] = useState(false)

  async function ask(event: FormEvent) {
    event.preventDefault()
    const text = question.trim()
    if (!text) return
    setBusy(true)
    try {
      const result = await api.ask(accountId, text)
      setHistory((h) => [{ question: text, result }, ...h])
      setQuestion('')
    } catch (e) {
      setHistory((h) => [{ question: text, error: e as ApiError }, ...h])
    } finally {
      setBusy(false)
    }
  }

  const remaining = MAX - question.length

  return (
    <section aria-labelledby="chat-titulo" className="card">
      <h2 id="chat-titulo">Preguntale a tu cuenta</h2>
      <p className="muted small">
        Las respuestas usan solo números calculados por el análisis; debajo de cada una figura en qué datos se basó.
        Hasta 10 preguntas por minuto.
      </p>
      <form onSubmit={ask}>
        <label htmlFor="pregunta">Pregunta</label>
        <textarea id="pregunta" value={question} maxLength={MAX} rows={3} onChange={(e) => setQuestion(e.target.value)}
          aria-describedby="pregunta-contador" required />
        <p id="pregunta-contador" className={`small ${remaining < 50 ? 'warn' : 'muted'}`}>
          {question.length} de {MAX} caracteres
        </p>
        <div className="row">
          <button type="submit" disabled={busy || question.trim().length === 0}>{busy ? 'Pensando…' : 'Preguntar'}</button>
        </div>
      </form>
      <div className="row wrap">
        <span className="muted small">Ejemplos:</span>
        {ejemplos.map((e) => (
          <button key={e} type="button" className="chip" onClick={() => setQuestion(e)}>{e}</button>
        ))}
      </div>

      <div aria-live="polite" aria-busy={busy}>
        {history.map((x, i) => (
          <article key={history.length - i} className="exchange">
            <p className="question"><strong>Vos:</strong> {x.question}</p>
            {x.result && (
              <>
                <p className="answer">{x.result.answer}</p>
                <p className="muted small">{x.result.basedOn ?? 'Sin datos de la cuenta: el asistente no consultó ninguna herramienta.'}</p>
              </>
            )}
            {x.error && <Problem error={x.error} title={errorTitle(x.error)} />}
          </article>
        ))}
      </div>
    </section>
  )
}
