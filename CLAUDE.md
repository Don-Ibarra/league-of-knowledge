# CLAUDE.md — Instrucciones para trabajar en League of Knowledge

## Contexto
Trabajo Práctico Final de "Metodologías y Desarrollos WEB" (UAI). Proyecto grupal (máx. 3 personas), evaluado en mesa de examen con demo en vivo y preguntas técnicas. Lo que se evalúa: originalidad (25 %), complejidad técnica (25 %), aplicación real (20 %), calidad de código (15 %) y presentación (15 %).

**Fuente única de verdad:** `docs/SPEC-IMPLEMENTACION.md` + `docs/adr/`. Leelos antes de cualquier tarea. Si una tarea contradice la spec, frená y preguntá; no improvises cambios de alcance.

## Stack (no negociable)
- C# / .NET 10, ASP.NET Core Web API, Clean Architecture (Domain, Application, Infrastructure, Api, Tests).
- EF Core 10 + PostgreSQL (Npgsql).
- MediatR (CQRS), FluentValidation, Serilog.
- xUnit para todos los tests.
- OpenAPI 3.1 + Swagger UI.
- GitHub Actions; Docker Compose.
- **Única tecnología no estándar:** LLM vía `Microsoft.Extensions.AI` (ADR-004). No agregar Hangfire, Quartz, SignalR, gRPC, Blazor WASM, brokers ni otra tecnología de la lista "no estándar" de la consigna.

## Reglas de arquitectura
- `Domain` no referencia ningún proyecto ni paquete de infraestructura.
- `Application` solo referencia `Domain`. Define puertos (interfaces); no usa `HttpClient`, `DbContext` ni SDKs externos.
- `Infrastructure` implementa los puertos.
- `Api` tiene controllers delgados: reciben DTO → mandan Command/Query con `ISender` → devuelven DTO. **Nunca** `DbContext` en un controller. **Nunca** entidades de dominio en respuestas.
- Toda cifra que ve el usuario sale del motor determinístico de Domain. El LLM nunca calcula números.
- Errores siempre como ProblemDetails, localizados (es-AR por defecto).
- Secretos solo por variables de entorno (`.env`, nunca commiteado). Nunca loguear la API key de Riot ni la de IA.

## Forma de trabajo
1. **TDD:** para Domain y Application, escribir primero el test que falla, después la implementación mínima, después refactor. Nombres de test en lenguaje de dominio y en español (`Calcula_victorias_netas_excluyendo_remakes`).
2. Pasos chicos: una historia del backlog por vez (`docs/BACKLOG.md`), con su issue de GitHub.
3. Antes de dar algo por terminado, cumplir la Definition of Done (spec §14): tests en verde, test de arquitectura en verde, endpoint en OpenAPI con ejemplos y errores, CI verde.
4. Commits en español, en imperativo, referenciando el issue: `feat(analysis): calcula LaneDiff por métrica (#12)`.
5. Si algo de la API de Riot no coincide con lo que dice la spec (campo faltante, endpoint distinto), registrarlo en el resultado del spike correspondiente y proponer el ajuste; no inventar campos.
6. No agregar features fuera de la spec. Lo que surja va a `docs/PLAN-EVOLUCION.md`.

## Comandos
```bash
dotnet build
dotnet test
dotnet tool restore   # dotnet-ef local, versión fijada en dotnet-tools.json
dotnet ef migrations add <Nombre> -p src/LeagueOfKnowledge.Infrastructure -s src/LeagueOfKnowledge.Infrastructure -o Persistence/Migrations
docker compose up --build
```

## Orden de construcción sugerido
1. Esqueleto de solución + test de arquitectura + CI (día 1).
2. Spikes S-01 a S-05 (spec §12) con un proyecto de consola descartable en `spikes/`; anotar resultados en `docs/spikes.md`.
3. Domain: value objects → `Match`/`ParticipantPerformance` → `LaneOpponentResolver` → `Segmenter` → `WilsonInterval` → `LaneComparison` → `NetWinsCurve` → `InsightEngine` (reglas R1–R4).
4. Persistencia + `RiotGateway` + ingesta (RF-01 a RF-03).
5. Queries de análisis + endpoints (RF-06, RF-07, RF-08, RF-12).
6. Seed de demo.
7. RF-14 (IA) y RF-13 (puntos de quiebre). Congelamiento de alcance.
8. Hardening OWASP, compose final, test de integración, documentación.
