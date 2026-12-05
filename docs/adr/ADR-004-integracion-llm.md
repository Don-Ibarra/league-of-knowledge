# ADR-004 · Tecnología no estándar: integración con un LLM con tool calling

- **Estado:** Aceptado (proveedor a definir en el spike S-05)
- **Fecha:** Día 1 (2026-12-05)
- **Tipo:** Tecnología no estándar de la consigna (exactamente una).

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

Decisión de proveedor tras S-05: `_____`. Si es en la nube, el compose incluye un perfil opcional `ollama` como alternativa sin clave.

## Por qué no es cosmético
La IA está acotada por diseño a una capa de **explicación y exploración** sobre un motor verificable. Ese es el patrón (*tool-augmented generation* con fuentes determinísticas) que permite usar LLMs en productos donde los datos tienen que ser correctos.

## Consecuencias
- (+) Respuestas en lenguaje natural sin perder trazabilidad numérica.
- (+) Los tests de Application cubren el handler con un `IChatClient` falso (sin red).
- (−) Dependencia de un proveedor externo; costo por uso; latencia de segundos en `/ask`.
- (−) Superficie de ataque nueva (prompt injection), mitigada por herramientas de solo lectura y cuenta fija.
