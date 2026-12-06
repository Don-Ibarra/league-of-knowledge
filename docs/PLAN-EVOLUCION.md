# Plan de evolución

Qué quedó fuera de `v1.0-rc` y cómo seguiría el producto con tres meses más y un equipo de cinco personas. La versión
entregada cubre los RF-01 a RF-16 de la spec. Lo que sigue lo dejó afuera el plazo, una restricción de la API de Riot o
la regla de una sola tecnología no estándar.

## Qué quedó fuera del alcance

| Tema | Por qué quedó afuera | Base que ya existe |
|---|---|---|
| **Historial real de LP y MMR** | League-V4 solo da el rango y los LP actuales, y el MMR no es público (ADR-007). El pasado no se puede reconstruir. | Cada sincronización guarda un `RankSnapshot`. Con snapshots frecuentes, la curva de victorias netas puede anclarse a LP reales desde la primera sincronización en adelante. |
| **Benchmarks contra especialistas de alto elo** | Exige miles de llamadas extra a Riot por campeón, se desactualiza con cada parche y responde otra pregunta (ADR-006). | El catálogo de métricas por rol (§6.3) y los payloads crudos en `jsonb` (ADR-008) permiten sumar una vara secundaria sin volver a descargar partidas. |
| **Análisis de duos y sinergia** | Para reconocer compañeros recurrentes hay que relacionar a otros jugadores entre partidas. Hoy solo se guarda el hash de su PUUID, a propósito (RNF-09). | El hash ya permite contar repeticiones sin guardar Riot IDs. Falta el consentimiento del compañero y el diseño de privacidad. |
| **Timeline espacial** (split push, rotaciones, presencia en objetivos) | Requiere procesar posiciones y eventos minuto a minuto; el análisis actual usa estadísticas a los 10 y 15 minutos. | Las timelines completas ya están guardadas en `raw_match_payloads`: se reprocesan sin llamar a Riot. |
| **Multiusuario con Riot Sign-On** | Necesita una clave de producción de Riot, aprobada para un producto público. Hoy las lecturas no tienen credencial (riesgo residual de API1 en `OWASP-CHECKLIST.md`). | Los comandos ya pasan por una política de autorización (`Admin`), que se reemplaza por usuarios autenticados. |
| **Modelo local con Ollama** | El tool calling de los modelos chicos fue menos confiable en S-05, y la imagen es pesada para la demo (ADR-004). | `IChatClient` abstrae el proveedor. Ollama se suma como otro adaptador en Infrastructure, con `AI__ENDPOINT` y un perfil del compose. |
| **Orden de pick (RF-11)** | Match-V5 no lo expone (spike S-01). | Los matchups por clase de rival cubren la pregunta "¿contra qué me conviene elegir esto?". |
| **Operación real** | El compose sirve HTTP en `localhost`. Detrás de nginx, el rate limit ve una sola IP. La cola de sincronización vive en memoria (ADR-005). | Puertos ya separados (`ISyncQueue`, `IReportCache`) y health checks `live` y `ready`. |

## Roadmap: tres meses, cinco personas

| Mes | Objetivo | Entregables |
|---|---|---|
| **1 · Producto público** | Que cualquier jugador pueda usarlo con su cuenta. | Clave de producción de Riot y Riot Sign-On. Lecturas autorizadas por usuario. TLS en el proxy de entrada y `ForwardedHeaders` para limitar por cliente real. Broker para la ingesta (RabbitMQ o Azure Service Bus detrás de `ISyncQueue`). Cache distribuido detrás de `IReportCache`. Despliegue en la nube con migraciones como paso del pipeline. Sincronización incremental programada. |
| **2 · Profundidad de análisis** | Responder las preguntas que hoy no llegan. | Historial de LP a partir de los snapshots acumulados, mostrado junto a las victorias netas. Timeline espacial: split push, rotaciones y objetivos. Duos con consentimiento. Benchmarks de especialistas como vara opcional, nunca como reemplazo del rival de línea. Perfil Ollama para usar el asistente sin clave de IA. |
| **3 · Producto y negocio** | Convertir el diagnóstico en hábito. | Objetivos con seguimiento semanal (por ejemplo, "mejorar el oro al 15 en jungla"). Resumen post-sesión. Modo equipo para Flex. Métricas de uso y de calidad del asistente sobre `ask_logs` (preguntas sin datos, herramientas más pedidas). |

## Equipo de cinco

| Rol | Foco |
|---|---|
| Backend e ingesta | Riot (clave de producción, Sign-On), broker, sincronización programada |
| Motor de análisis y datos | Timeline espacial, historial de LP, duos, nuevas métricas por reproceso de `jsonb` |
| Frontend | Cliente multiusuario, objetivos, resumen post-sesión, accesibilidad |
| IA y producto | Herramientas nuevas del asistente, perfil Ollama, evaluación de respuestas, métricas de uso |
| DevOps y QA | Nube, TLS, observabilidad, pruebas de carga, seguridad (revisión OWASP por release) |

Las prácticas siguen siendo las de ADR-003: TDD en Domain y Application, CI en cada push, pares rotativos y propiedad
colectiva.
