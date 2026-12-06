# ADR-004 · Tecnología no estándar: integración con un LLM con tool calling

- **Estado:** Aceptado
- **Fecha:** Día 1 (2026-12-05)
- **Revisión:** 2026-12-06 (`v1.0-rc`): implementación final con `Google.GenAI` 2.3.0 y `gemini-3.5-flash-lite`.
- **Relación con la cursada y la consigna:** Tecnología no estándar de la consigna (exactamente una).

## Contexto
El objetivo del producto es que un jugador sin experiencia entienda sus datos. Las devoluciones por plantillas (RF-12) cubren lo esperable, pero cada jugador tiene preguntas propias ("¿me conviene seguir con Brand en soporte?", "¿por qué en flex me va peor?"). Un modelo de lenguaje puede responderlas en lenguaje natural.

El riesgo conocido de los LLM es que **inventan números** con total seguridad. En un producto cuyo valor es la precisión del análisis, eso es inaceptable.

## Decisión
1. Integrar un LLM mediante **`Microsoft.Extensions.AI`** (`IChatClient`), abstracción oficial de .NET que permite cambiar de proveedor sin tocar Application.
2. El LLM **no calcula ni decide**: solo tiene acceso a **herramientas de solo lectura** que llaman a las Queries de Application (spec §9.2). Toda cifra de la respuesta proviene de una herramienta.
3. El `accountId` lo fija el servidor; el modelo no puede consultar otras cuentas.
4. El system prompt impone: citar el N, respetar la regla R1 (no recomendar abandonar lo que funciona), decir "no tengo ese dato" cuando corresponda, no hablar de otros jugadores.
5. Límites: 500 caracteres por pregunta, máx. 5 llamadas a herramientas, tope de tokens, rate limiting por cliente.
6. Degradación elegante: sin proveedor configurado → `503` en `/ask`; el resto del sistema funciona.
7. La respuesta incluye las herramientas usadas, visibles para el usuario ("basado en: reporte de jungla, pool de campeones").

## Alternativas consideradas
| Alternativa | Trade-off |
|---|---|
| LLM que recibe todas las partidas en el prompt | Simple, pero caro, lento, con límite de contexto y con números inventados. Descartado. |
| LLM que redacta todas las devoluciones | Lenguaje más rico, pero el contenido deja de ser determinístico y testeable. Descartado: las devoluciones son plantillas. |
| Sin IA, solo plantillas | Cumple el análisis, pero no responde preguntas abiertas y no cumple la innovación técnica. |
| Proveedor en la nube (ej. OpenAI, Anthropic, Gemini) | Mejor calidad de tool calling; requiere clave y tiene costo por uso. |
| Modelo local con Ollama en Docker Compose | Sin clave ni costo, reproducible; imagen pesada y tool calling menos confiable en modelos chicos. |

### Proveedor validado en S-05 (ver `docs/spikes.md`)
- **Proveedor:** Google Gemini (API de Google AI Studio, nube).
- **Modelo:** `gemini-3.5-flash-lite`. Respondió en 2–4 s con una llamada a tool y en ~1 s cuando no hacía falta, citando bien los números de la tool. `gemini-3.5-flash` acertó igual pero tardó entre 17 y 65 s, demasiado para `/ask`. `gemini-2.5-flash` ya no está disponible para claves nuevas (`404`).
- **Descartado:** el endpoint compatible con OpenAI de Gemini (`/v1beta/openai/`) con `Microsoft.Extensions.AI.OpenAI`. La primera llamada a la tool funciona, pero la segunda vuelta falla con `400`: *"Function call is missing a thought_signature"*. Los modelos Gemini 3 exigen que se devuelva esa firma y el SDK de OpenAI para .NET la descarta.

### Implementación final (`v1.0-rc`)
- **Paquetes:** **`Google.GenAI` 2.3.0** (SDK oficial de Google, Apache-2.0) con su adaptador `client.AsIChatClient(modelo)`, sobre `Microsoft.Extensions.AI` 10.11.1. Solo Infrastructure los referencia; Application conoce `IAskAssistant`.
- **Pipeline:** `ChatClientBuilder(...).UseFunctionInvocation()` con `MaximumIterationsPerRequest = 5` y `MaxOutputTokens = 800` (`AI:MaxOutputTokens`). `ChatClientProvider` arma el cliente solo si `AI__PROVIDER=Gemini` y hay clave y modelo; si hay un `IChatClient` registrado en DI lo prefiere, que es como los tests inyectan un cliente guionado sin red.
- **Herramientas:** las 7 de spec §9.2, en `Infrastructure/Ai/AskAssistant.cs`, cada una envuelve una query de Application con la cuenta fijada por el servidor. Una `ToolSession` cuenta las llamadas: pasada la quinta, la herramienta no se ejecuta y el modelo recibe un aviso. "Basado en" se arma con las herramientas efectivamente ejecutadas.
- **Prompt:** fijo en `Infrastructure/Ai/Prompts/AskSystemPrompt.cs`; la pregunta va como mensaje `user` (mitigación de prompt injection, `docs/OWASP-CHECKLIST.md`).
- **Registro:** `ask_logs` guarda pregunta, herramientas usadas y latencia; nunca la respuesta ni la clave.
- **Configuración:** `AI__PROVIDER=Gemini`, `AI__MODEL=gemini-3.5-flash-lite`, `AI__APIKEY` en `.env`. `AI__ENDPOINT` no se usa con el SDK nativo.
- **Verificación en vivo (`v0.3`):** contra Gemini real respondió con N y voseo, filtró por cola cuando se le pidió Flex y rechazó una pregunta ajena a la cuenta sugiriendo una válida. La clave no apareció en los logs.
- **Sin clave:** `/ask` responde `503` y el resto del sistema funciona (lo cubre un test de integración). El modelo local con Ollama no se implementó: queda en `docs/PLAN-EVOLUCION.md`.

## Por qué no es cosmético
La IA está acotada por diseño a una capa de **explicación y exploración** sobre un motor verificable. Ese es el patrón (*tool-augmented generation* con fuentes determinísticas) que permite usar LLMs en productos donde los datos tienen que ser correctos.

## Consecuencias
- (+) Respuestas en lenguaje natural sin perder trazabilidad numérica.
- (+) Los tests de Application cubren el handler con un `IChatClient` falso (sin red).
- (−) Dependencia de un proveedor externo; costo por uso; latencia de segundos en `/ask`.
- (−) Superficie de ataque nueva (prompt injection), mitigada por herramientas de solo lectura y cuenta fija.
- (−) En S-05 (`gemini-3.5-flash` por el endpoint OpenAI) el modelo pidió una tool que no le habíamos dado (`get_champion_stats`). `FunctionInvokingChatClient` no la ejecuta porque no está registrada. Aun así, el handler de `/ask` tiene que informar en "basado en" solo las tools que realmente se ejecutaron, nunca los nombres que propone el modelo, y el caso se cubre con un test.
- (−) Los nombres de modelo de Gemini cambian rápido: el modelo queda en configuración (`AI__MODEL`), nunca en el código.
