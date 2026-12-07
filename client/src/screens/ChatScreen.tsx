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
  if (error.status === 503) return 'El asistente de IA no está disponible en este momento. El resto del análisis funciona igual.'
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
      setHistory((h) => [...h, { question: text, result }])
      setQuestion('')
    } catch (e) {
      setHistory((h) => [...h, { question: text, error: e as ApiError }])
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

      <div className="chat-log" aria-live="polite" aria-busy={busy}>
        {history.length === 0 && (
          <div className="chat-empty muted">
            <p>Todavía no hiciste preguntas. Escribí una abajo o elegí un ejemplo.</p>
          </div>
        )}
        {history.map((x, i) => (
          <article key={i} className="exchange" aria-label={`Pregunta ${i + 1}`}>
            <div className="bubble bubble-user">
              <span className="bubble-who">Vos</span>
              <p className="answer">{x.question}</p>
            </div>
            {x.result && (
              <div className="bubble bubble-bot">
                <span className="bubble-who">League of Knowledge</span>
                <p className="answer">{x.result.answer}</p>
                <BasedOn result={x.result} />
              </div>
            )}
            {x.error && <Problem error={x.error} title={errorTitle(x.error)} />}
          </article>
        ))}
        {busy && <p className="muted small" role="status">Consultando tus datos…</p>}
      </div>

      <form onSubmit={ask} className="composer">
        <label htmlFor="pregunta">Tu pregunta</label>
        <textarea id="pregunta" value={question} maxLength={MAX} rows={3} onChange={(e) => setQuestion(e.target.value)}
          aria-describedby="pregunta-contador" placeholder="Por ejemplo: ¿con qué campeones me va mejor en mid?" required />
        <div className="composer-foot">
          <p id="pregunta-contador" className={`small num ${remaining < 50 ? 'warn' : 'muted'}`}>
            {question.length} / {MAX} caracteres
          </p>
          <button type="submit" disabled={busy || question.trim().length === 0}>{busy ? 'Pensando…' : 'Preguntar'}</button>
        </div>
      </form>
      <div className="suggestions" role="group" aria-label="Preguntas de ejemplo">
        {ejemplos.map((e) => (
          <button key={e} type="button" className="chip" onClick={() => setQuestion(e)}>{e}</button>
        ))}
      </div>
    </section>
  )
}

/** "basado en: …" del backend, como badges: una por herramienta consultada (RF-14 CA4). */
function BasedOn({ result }: { result: AskResult }) {
  if (!result.basedOn) {
    return <p className="muted small based-on">Sin datos de la cuenta: el asistente no consultó ninguna herramienta.</p>
  }
  const labels = result.basedOn.replace(/^basado en:\s*/i, '').split(', ').filter((l) => l.length > 0)
  return (
    <div className="based-on small">
      <span className="muted">Basado en:</span>
      {labels.map((l) => <span key={l} className="badge badge-cyan badge-tool">{l}</span>)}
    </div>
  )
}
