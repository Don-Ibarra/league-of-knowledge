# ADR-008 · PostgreSQL con payload crudo en jsonb + tablas derivadas

- **Estado:** Aceptado
- **Fecha:** Día 1 (2026-12-05)
- **Revisión:** 2026-12-06 (`v1.0-rc`): sin cambios en la decisión.
- **Relación con la cursada y la consigna:** Flujo Cliente → API → BD exigido por la consigna; persistencia con EF Core.

## Contexto
Las partidas de Riot son inmutables y costosas de obtener (rate limit). El catálogo de métricas va a evolucionar: si mañana se agrega una métrica nueva, no se quiere volver a descargar un año de partidas.

## Decisión
- PostgreSQL + EF Core 10 (Npgsql).
- Por cada partida se guarda el **JSON crudo** de Match y Timeline en `raw_match_payloads (jsonb)` y, en la misma transacción, las **tablas derivadas** (`matches`, `participants`) con las métricas en columnas para consultar rápido.
- Recalcular métricas nuevas = reprocesar los payloads crudos, sin llamar a Riot.
- `RawMatchPayload` se relaciona 1:1 con `Match` **solo por `MatchId`** (relación unidireccional): `Match` no tiene propiedad de navegación hacia el payload. Así las consultas analíticas nunca cargan los `jsonb` pesados, ni por `Include` ni por carga diferida; el payload solo se lee explícitamente al reprocesar.
- PUUIDs de terceros se guardan hasheados (SHA-256); no se guardan Riot IDs de terceros (políticas de Riot y privacidad).

## Alternativas consideradas
- SQL Server: también permitido; PostgreSQL tiene `jsonb` nativo e imagen Docker más liviana.
- Solo JSON (documental): consultas por segmento más lentas y menos tipadas.

## Consecuencias
- (+) Reprocesamiento barato; consultas eficientes.
- (−) Más espacio en disco (aceptable: una cuenta ≈ cientos de MB como máximo).
