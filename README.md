# League of Knowledge

Trabajo Práctico Final de "Metodologías y Desarrollos WEB" (UAI). Analiza el historial ranked de una cuenta de League
of Legends **por contexto** y explica, en español claro y con los números que lo respaldan, qué está funcionando y qué
falta en cada cosa que el jugador juega.

> **Video pitch (2–3 min):** https://drive.google.com/drive/folders/1qpAW5gCcFOkFUaOngAhA1tY8JycOoroy

## El problema y la propuesta

OP.GG, U.GG y Mobalytics muestran estadísticas **agregadas sobre la cuenta completa**. Para un jugador que juega varios
roles (por Flex, por autofill o porque domina más de una línea), eso mezcla jungla con soporte y mid. El número existe,
pero no significa nada ([`docs/PROBLEMA.md`](docs/PROBLEMA.md)).

League of Knowledge:

- **Separa la cuenta en segmentos:** rol, clase de campeón, rol principal o secundario, cola y período.
- **Mide cada segmento contra el rival de línea** de cada partida: mismo rol, misma partida, mismo elo.
- **Detecta qué separa tus victorias de tus derrotas** y evalúa tu pool de campeones y tus matchups por clase rival.
- **Muestra la curva de victorias netas** y los puntos donde cambió la tendencia.
- **Devuelve conclusiones** con su N y su intervalo de confianza, **sin recomendar abandonar lo que te da victorias
  netas** (regla R1).
- **Responde preguntas en lenguaje natural** con un LLM que solo puede usar números calculados por el motor (tool
  calling de solo lectura).

## Cómo levantarlo (sin claves)

Requisitos: Docker con Compose v2.24 o posterior.

1. Clonar el repositorio:

   ```sh
   git clone https://github.com/Don-Ibarra/league-of-knowledge.git
   cd league-of-knowledge
   ```

2. Levantar todo:

   ```sh
   docker compose up --build
   ```

   El compose levanta cuatro servicios:
   - `db`: PostgreSQL 17 con volumen persistente, solo en la red interna.
   - `api`: aplica las migraciones al iniciar y baja el catálogo de campeones de Data Dragon si hay internet.
   - `seed`: restaura `seed/demo.sql.gz` una sola vez, si la base no tiene cuentas.
   - `client`: nginx con la SPA y un proxy de `/api` hacia la Api.

3. Abrir el cliente en **http://localhost:8080**. La cuenta de demo (`5eed0000-0000-4000-8000-000000000001`) se abre
   sola. La Api queda en http://localhost:5080, con Swagger UI en http://localhost:5080/swagger.

**Si el puerto 8080 o el 5080 está ocupado**, cambialos con variables de entorno:

```sh
CLIENT_PORT=18080 API_PORT=15080 docker compose up --build
```

En PowerShell: `$env:CLIENT_PORT=18080; $env:API_PORT=15080; docker compose up --build`.

Para empezar de cero, con una base vacía y el seed restaurado de nuevo: `docker compose down -v`.

### Claves opcionales

Copiá `.env.example` a `.env` y completá solo lo que quieras habilitar. `.env` está en `.gitignore`: nunca se commitea.

| Variable | Habilita | Sin ella |
|---|---|---|
| `ADMIN__APIKEY` | Registrar cuentas y sincronizar (header `X-Admin-Key`; el cliente la pide en la pantalla de cuentas) | Esas acciones responden `401` o `403`. La demo funciona igual. |
| `RIOT__APIKEY` (y `RIOT__PLATFORM`, `RIOT__REGIONALROUTE`) | Sincronizar partidas reales desde la API de Riot (clave personal del [portal de desarrolladores](https://developer.riotgames.com)) | Solo están los datos del seed |
| `AI__PROVIDER=Gemini`, `AI__APIKEY`, `AI__MODEL=gemini-3.5-flash-lite` | La pantalla de preguntas (`POST /ask`) con Google Gemini | `/ask` responde `503`; el resto funciona |

Después de editar `.env`: `docker compose up -d` (la Api se recrea con las variables nuevas).

### Desarrollo local

La base del compose no publica puertos, así que en desarrollo se usa un PostgreSQL 17 propio:

```sh
docker run -d --name lok-db -p 5432:5432 -e POSTGRES_PASSWORD=lok postgres:17-alpine
export ConnectionStrings__LeagueOfKnowledge="Host=localhost;Database=lok;Username=postgres;Password=lok"
dotnet run --project src/LeagueOfKnowledge.Api         # http://localhost:5080; en Development migra y baja el catálogo
cd client && npm install && npm run dev                # Vite reenvía /api a la Api
```

Verificación completa, igual que CI:

```sh
dotnet build -c Release
dotnet test -c Release                                 # los tests de integración levantan PostgreSQL con Testcontainers
cd client && npm ci && npm run build
docker compose build
```

## Arquitectura

Clean Architecture con CQRS sobre MediatR ([ADR-001](docs/adr/ADR-001-clean-architecture-cqrs.md)). Las dependencias
apuntan hacia el dominio; Application define puertos que Infrastructure implementa. Las reglas se verifican con tests de
arquitectura (NetArchTest).

```mermaid
flowchart TB
    subgraph Cliente["client/ · React + Vite + TypeScript"]
        SPA["SPA: cuentas, resumen, detalle por rol, preguntas"]
    end

    subgraph Api["LeagueOfKnowledge.Api · Presentación"]
        CTRL["Controllers delgados<br/>ProblemDetails · rate limiting · X-Admin-Key"]
    end

    subgraph App["LeagueOfKnowledge.Application · Casos de uso"]
        CQ["Commands / Queries (MediatR)<br/>validación con FluentValidation"]
        PORTS["Puertos: IRiotGateway, IMatchRepository,<br/>ISyncQueue, IAskAssistant, IReportCache..."]
    end

    subgraph Dom["LeagueOfKnowledge.Domain · Núcleo"]
        ENG["Motor de contexto puro: Segmenter, rival de línea,<br/>Wilson, victorias netas, InsightEngine (R1–R4)"]
    end

    subgraph Infra["LeagueOfKnowledge.Infrastructure · Adaptadores"]
        EF["EF Core + PostgreSQL 17"]
        RIOT["Riot API + Data Dragon<br/>rate limiter y reintentos"]
        WORK["SyncWorker<br/>BackgroundService + Channel"]
        AI["AskAssistant<br/>Google.GenAI vía IChatClient"]
    end

    SPA -->|"HTTP /api/v1 (JSON)"| CTRL
    CTRL -->|"ISender"| CQ
    CQ --> ENG
    CQ --> PORTS
    Infra -.->|"implementa"| PORTS
    Infra --> ENG
    EF --> DB[("PostgreSQL")]
    RIOT --> RG[["Riot Games API"]]
    AI --> LLM[["Gemini"]]
```

![Diagrama de arquitectura](docs/Riot%20Analytics.png)

Flujo de una sincronización:
1. `POST /sync` crea un `SyncJob` y lo encola. La respuesta es `202` con `Location`.
2. `SyncWorker` descarga las partidas respetando el rate limit de Riot y guarda el payload crudo en `jsonb` junto con
   las tablas derivadas.
3. Al terminar invalida el cache de reportes.
4. Las queries de análisis cargan las partidas y corren el motor de Domain.

## Endpoints `/api/v1`

Contrato completo en OpenAPI 3.1 (`/openapi/v1.json`, Swagger UI en `/swagger`). Errores siempre como
`application/problem+json` en es-AR (`Accept-Language: en` para inglés). Filtros comunes: `queue=solo|flex|all`, `from`,
`to`.

| Método | Ruta | Qué hace | Auth |
|---|---|---|---|
| POST | `/accounts` | Registra una cuenta por Riot ID y región | Admin |
| GET | `/accounts/{accountId}` | Datos de la cuenta y rango actual | — |
| POST | `/accounts/{accountId}/sync?mode=initial\|incremental` | Encola una sincronización (`202`; `409` si ya hay una activa) | Admin |
| GET | `/accounts/{accountId}/sync/{jobId}` | Progreso: descubiertas, descargadas, ETA | — |
| GET | `/accounts/{accountId}/summary` | Victorias netas, winrate con Wilson, roles y top 3 insights | — |
| GET | `/accounts/{accountId}/roles` | Segmentos por rol y clase | — |
| GET | `/accounts/{accountId}/roles/{role}/report` | Insights, comparación contra el rival de línea y factores de victoria | — |
| GET | `/accounts/{accountId}/roles/{role}/champions` | Pool de campeones con clasificación y tendencia | — |
| GET | `/accounts/{accountId}/roles/{role}/matchups` | Rendimiento por clase del rival | — |
| GET | `/accounts/{accountId}/net-wins` | Curva de victorias netas (`granularity=match\|week`) | — |
| GET | `/accounts/{accountId}/break-points` | Puntos de quiebre de la tendencia y qué cambió | — |
| POST | `/accounts/{accountId}/ask` | Pregunta en lenguaje natural (hasta 500 caracteres; 10 por minuto) | — |
| POST | `/champions/sync` | Recarga el catálogo de Data Dragon | Admin |
| GET | `/health/live`, `/health/ready` | Health checks | — |

## Prácticas XP y TDD

- **TDD** (rojo, verde, refactor) en Domain y Application, con nombres de test en español y en lenguaje de dominio
  (`R1_nunca_sugiere_abandonar_un_segmento_con_victorias_netas_positivas`). Fixtures reales de Riot anonimizadas y
  builders para casos sintéticos.
- **466 tests:** Domain 257, Application 102, Arquitectura 15 e Integración 92. Integración corre con
  WebApplicationFactory, PostgreSQL real (Testcontainers) y Riot simulado (WireMock).
- **CI con GitHub Actions** en cada push y PR:
  - build con warnings como errores en Domain y Application;
  - tests con cobertura;
  - build del cliente;
  - `docker compose build`.
- **Commits chicos y atómicos** referenciando su issue. Backlog en GitHub Issues, dos sprints de una semana y tags por
  tramo (`v0.1-arquitectura`, `v0.2-slice`, `v0.3-feature-freeze`, `v1.0-rc`).
- **Pair programming rotativo y propiedad colectiva** ([ADR-003](docs/adr/ADR-003-practicas-xp.md)).

## Documentación

| Documento | Contenido |
|---|---|
| [`docs/PROBLEMA.md`](docs/PROBLEMA.md) | El problema, a quién afecta y por qué las soluciones actuales no alcanzan |
| [`docs/SPEC-IMPLEMENTACION.md`](docs/SPEC-IMPLEMENTACION.md) | Especificación: requerimientos, modelo de dominio, contrato HTTP, infraestructura y testing |
| [`docs/adr/`](docs/adr/) | ADR-001 a ADR-009: arquitectura, contrato HTTP, XP, LLM, ingesta, rival de línea, victorias netas, persistencia y cliente |
| [`docs/OWASP-CHECKLIST.md`](docs/OWASP-CHECKLIST.md) | OWASP API Security Top 10 (2023) y prompt injection: control y test de cada riesgo |
| [`docs/PLAN-EVOLUCION.md`](docs/PLAN-EVOLUCION.md) | Qué quedó fuera y roadmap de tres meses con cinco personas |
| [`docs/XFACTOR.md`](docs/XFACTOR.md) | Comparación técnica con OP.GG, U.GG y Mobalytics |
| [`docs/spikes.md`](docs/spikes.md) | Resultados de los spikes del día 1 contra Riot y Gemini |
| [`docs/BACKLOG.md`](docs/BACKLOG.md) | Backlog y planificación por sprint |
| [`seed/README.md`](seed/README.md) | Cómo se arma y se regenera el seed de demo |

## Stack

.NET 10 · ASP.NET Core · EF Core 10 + Npgsql · PostgreSQL 17 · MediatR 12.4.1 · FluentValidation · Serilog ·
Microsoft.Extensions.AI + Google.GenAI 2.3.0 · xUnit · FluentAssertions 7.2.0 · NSubstitute · NetArchTest ·
Testcontainers · WireMock.Net · React 19 · Vite 8 · TypeScript 7 · Recharts 3 · nginx · Docker Compose · GitHub Actions.

Proyecto educativo con clave personal de Riot Games. League of Knowledge no está respaldado por Riot Games ni refleja
sus opiniones.
