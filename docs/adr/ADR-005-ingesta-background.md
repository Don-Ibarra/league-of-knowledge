# ADR-005 · Ingesta en segundo plano con BackgroundService + Channel

- **Estado:** Aceptado

## Contexto
Descargar un año de partidas ranked (~600 partidas + timelines ≈ 1.200 llamadas) con una clave personal de Riot (20 req/s, 100 req/2 min) lleva ~25 minutos. No puede ocurrir dentro de un request HTTP.

## Decisión
- `StartSyncCommand` crea un `SyncJob` y lo encola en `ISyncQueue`, implementado con `Channel<Guid>` acotado.
- `SyncWorker : BackgroundService` consume la cola y ejecuta `ProcessSyncJobCommand` (la lógica vive en Application).
- Reanudación: al iniciar, los jobs `Pending`/`Running` se re-encolan; las partidas ya persistidas se saltean (idempotencia por `MatchId`).
- Rate limiting propio con `System.Threading.RateLimiting` (dos ventanas) + respeto de `Retry-After`.

## Por qué no Hangfire / Quartz
La consigna pide **exactamente una** tecnología no estándar, y Hangfire figura en su lista de ejemplos. La tecnología no estándar elegida es la IA (ADR-004). `BackgroundService` es parte del hosting estándar de .NET y alcanza para un único worker y una única cola: no hace falta dashboard, cron ni persistencia de jobs fuera de nuestra propia tabla `sync_jobs`.

## Consecuencias
- (+) Sin dependencias extra; estado del job en el dominio y testeable.
- (−) La cola en memoria no escala a varias instancias. Plan de evolución: reemplazar `ISyncQueue` por un broker (RabbitMQ/Azure Service Bus) sin tocar Application.
