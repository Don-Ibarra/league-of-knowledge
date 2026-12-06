# League of Knowledge — Especificación de implementación

> **Fuente única de verdad** del proyecto. Todo el código se genera y valida contra este documento y los ADRs de `docs/adr/`. Si algo del código contradice este documento, se corrige el código o se actualiza el documento con un ADR nuevo, nunca en silencio.
>
> El nombre del proyecto es **League of Knowledge**. Los proyectos y namespaces usan el prefijo `LeagueOfKnowledge.*`.

| Campo | Valor |
|---|---|
| Materia | T123-41 · Metodologías y Desarrollos WEB · UAI |
| Entrega | Trabajo Práctico Final ("Construí algo que todavía no existe") |
| Integrantes | Máx. 3 — completar |
| Stack obligatorio | .NET 10 (LTS) · ASP.NET Core Web API · Clean Architecture · EF Core · xUnit · GitHub Actions · OpenAPI/Swagger · Docker Compose |
| Tecnología no estándar (exactamente una) | Integración con un modelo de IA (LLM con *tool calling*) — ver ADR-004 |
| Feature sorpresa | "Puntos de quiebre": detecta cuándo cambió la tendencia de la cuenta y qué cambió en ese momento (RF-13) |

---

## 1. Visión

### 1.1 Problema (resumen; versión completa en `docs/PROBLEMA.md`)
Las herramientas de estadísticas de League of Legends (OP.GG, U.GG, Mobalytics) muestran números agregados de toda la cuenta. Un jugador que juega varios roles (por cola flex, porque le cambian el rol o porque domina más de una línea) ve sus estadísticas de jungla mezcladas con las de mid, soporte y ADC. Resultado: métricas que no significan nada ("pocos 1v1", "poca participación") y ninguna respuesta a las preguntas que importan:

- ¿En qué rol / con qué tipo de campeón estoy ganando y en cuál no?
- Dentro de cada rol, ¿qué hago bien y qué me falta?
- ¿Qué cambió cuando empecé a subir (o a bajar)?

### 1.2 Propuesta
Una aplicación web que ingiere **el historial completo de una cuenta** y lo analiza **por contexto**: separa la cuenta en segmentos (rol, clase de campeón, rol principal vs. secundario, cola, período), mide cada segmento con **su propia vara** (el **rival de línea** de cada partida: mismo rol, misma partida, mismo elo) y devuelve **conclusiones en lenguaje claro**, con los números que las respaldan y cuántas partidas las sostienen.

Principio rector: **respetar la estrategia del jugador**. Si una estrategia (ej.: ADC magos + mid + soporte de iniciación) le da victorias netas positivas, el sistema no recomienda abandonarla; recomienda ajustes dentro de ella.

### 1.3 Pitch (30 segundos)
"Mobalytics te dice que hacés pocos 1v1. Pero jugaste 140 partidas de jungla y 200 entre mid, ADC y soporte: ese número no significa nada. League of Knowledge separa tu cuenta por lo que realmente jugás, te compara en cada contexto contra tu rival directo y te dice, en criollo: jungla la venís jugando bien pero llegás atrás de oro al 15; en botlane tus magos funcionan, seguí; y empezaste a subir en agosto, cuando dejaste de jugar tiradores."

### 1.4 Usuario objetivo
Jugador de ranked (Hierro a Diamante) que juega más de un rol o un pool variado, que quiere mejorar y no tiene la experiencia para interpretar estadísticas crudas.

---

## 2. Alcance (vertical slice de 2 semanas)

### 2.1 Dentro del alcance
1. Registrar **una cuenta** a analizar (Riot ID + región) — análisis profundo de un jugador, no un buscador de jugadores.
2. Ingesta en segundo plano del **historial ranked** (Solo/Duo 420 y Flex 440) de los últimos 365 días, con progreso, reanudable e idempotente.
3. Sincronización incremental (solo partidas nuevas).
4. Motor de contexto determinístico: segmentación, métricas por rol, comparación con el rival de línea, factores personales de victoria, pool de campeones, matchups por clase, curva de victorias netas, puntos de quiebre.
5. Reporte de devolución por segmento (texto generado por plantillas, sin IA).
6. Preguntas en lenguaje natural sobre la cuenta (LLM con *tool calling* sobre las queries del sistema).
7. Cliente web que consume la API (Cliente → API → BD).
8. Seed de datos de demo para que el proyecto funcione **sin clave de Riot** (ver §10.4).

### 2.2 Fuera del alcance (→ `docs/PLAN-EVOLUCION.md`)
- Historial real de LP y MMR (la API no lo provee retroactivamente; ver ADR-007).
- Benchmarks contra especialistas / jugadores de alto elo.
- Búsqueda pública de cualquier jugador, multiusuario, login con Riot Sign-On (requiere clave de producción).
- Análisis de duos / sinergia con compañeros recurrentes.
- Colas no ranked, otros juegos (TFT, VALORANT).
- Análisis de timeline avanzado (posición en mapa, detección de split push).

---

## 3. Glosario (lenguaje ubicuo)

| Término | Definición |
|---|---|
| **Cuenta analizada** (`TrackedAccount`) | La cuenta cuyo historial se ingiere y analiza. Identificada por PUUID. |
| **Partida** (`Match`) | Partida ranked terminada. Inmutable una vez descargada. |
| **Rol** (`Role`) | `Top`, `Jungle`, `Mid`, `Bottom`, `Support`. Se toma de `teamPosition` de Match-V5. |
| **Clase de campeón** (`ChampionClass`) | Tag primario de Data Dragon: `Fighter`, `Mage`, `Assassin`, `Tank`, `Marksman`, `Support`. |
| **Rival de línea** (`LaneOpponent`) | Participante del equipo contrario con el mismo `teamPosition`. Es la vara de comparación principal. |
| **Diferencia vs. rival** (`LaneDiff`) | Métrica propia − métrica del rival de línea, en la misma partida. |
| **Segmento** (`Segment`) | Subconjunto de partidas definido por una combinación de dimensiones (rol, clase, cola, rol principal/secundario, período). |
| **Rol principal** | Rol con más partidas en la ventana analizada. Los demás son **secundarios**. |
| **Victorias netas** (`NetWins`) | Victorias − derrotas acumuladas. Proxy de progreso de rango (ADR-007). |
| **Factor de victoria** (`WinFactor`) | Métrica cuya diferencia entre *tus* victorias y *tus* derrotas en un segmento es grande (tamaño de efecto). |
| **Insight** | Conclusión del motor: tipo, segmento, evidencia numérica, N de partidas y texto en lenguaje claro. |
| **Punto de quiebre** (`BreakPoint`) | Momento en que la pendiente de la curva de victorias netas cambia de forma significativa, con la explicación de qué cambió en la composición de partidas. |
| **Muestra suficiente** | Umbral mínimo de partidas para afirmar algo sobre un segmento (§6.6). |

---

## 4. Requerimientos funcionales

Formato: cada RF tiene criterios de aceptación (CA) verificables. Los RF marcados **[core]** forman el vertical slice mínimo que nunca se sacrifica.

### RF-01 · Registrar cuenta analizada **[core]**
El sistema permite registrar una cuenta por Riot ID (`gameName#tagLine`) y región de plataforma.
- CA1: Resuelve el PUUID vía Account-V1 (`/riot/account/v1/accounts/by-riot-id/{gameName}/{tagLine}`, ruteo regional `americas`).
- CA2: Si la cuenta ya existe (mismo PUUID), devuelve la existente (idempotente, `200`), si es nueva `201` con `Location`.
- CA3: Riot ID inválido → `400` ProblemDetails con errores de validación (FluentValidation). Cuenta inexistente en Riot → `404` ProblemDetails.
- CA4: Región válida solo de un enum cerrado (`LA1`, `LA2`, `NA1`, `BR1`, …). Nunca se construye un host a partir de input libre (OWASP API7 SSRF).
- CA5: Endpoint protegido (requiere clave de administración, §8.2).

### RF-02 · Sincronización inicial del historial **[core]**
Encola un trabajo de sincronización que descarga el historial ranked de los últimos 365 días.
- CA1: El comando responde `202 Accepted` con el `syncJobId` y `Location` al recurso de estado. No bloquea el request.
- CA2: Paginado de IDs con `count=100`, filtrando `queue=420` y `queue=440`, con `startTime` = hoy − 365 días.
- CA3: Para cada partida no persistida: descarga Match-V5 y Timeline-V5. Si la timeline no existe (404) la partida se guarda igual, marcada `HasTimeline = false`.
- CA4: Respeta los límites de la clave (20 req/s y 100 req/2 min por región) con un limitador propio y además honra `Retry-After` ante `429`.
- CA5: Idempotente y reanudable: si el proceso se corta, al reiniciar continúa con las partidas faltantes sin duplicar.
- CA6: Solo puede haber un trabajo activo por cuenta (OWASP API6). Un segundo pedido devuelve `409` con el trabajo en curso.
- CA7: Al terminar, actualiza el rango actual (RF-04) e invalida reportes cacheados.

### RF-03 · Estado de sincronización **[core]**
- CA1: `GET` devuelve estado (`Pending`, `Running`, `Completed`, `Failed`), partidas descubiertas, descargadas, con error, y estimación de tiempo restante.
- CA2: Estado `Failed` incluye un motivo legible (sin stack traces).

### RF-04 · Rango actual
- CA1: Obtiene tier/división/LP actuales de Solo/Duo y Flex vía League-V4 (`/lol/league/v4/entries/by-puuid/{puuid}`, host de plataforma).
- CA2: Guarda un `RankSnapshot` con fecha en cada sincronización (base para el plan de evolución; no se usa para inferir historial).

### RF-05 · Sincronización incremental
- CA1: Descarga solo partidas posteriores a la última persistida.
- CA2: Mismo endpoint que RF-02 con `mode=incremental`; si no hay historial previo, se comporta como inicial.

### RF-06 · Resumen de la cuenta **[core]**
- CA1: Devuelve: partidas analizadas, victorias, derrotas, victorias netas, winrate con intervalo de Wilson 95 %, rango actual, distribución de partidas por rol (cantidad y %), rol principal, y los 3 insights de mayor prioridad (RF-12).
- CA2: Filtros opcionales: cola (`solo`, `flex`, `all`) y período (`from`, `to`).

### RF-07 · Segmentación por contexto **[core]**
- CA1: Calcula estadísticas por **rol**; dentro de cada rol, por **clase de campeón**; además por **cola** y por **rol principal vs. secundario**.
- CA2: Cada segmento expone N, victorias, derrotas, victorias netas, winrate + Wilson, y si alcanza muestra suficiente (§6.6).
- CA3: Partidas con `teamPosition` vacío o inválido (remakes, datos incompletos) se excluyen y se informan como "no clasificables".
- CA4: Remakes (`gameEndedInEarlySurrender = true` o duración < 300 s) se excluyen de todo cálculo.

### RF-08 · Comparación contra el rival de línea **[core]**
- CA1: Para cada partida, identifica al rival de línea (mismo `teamPosition`, equipo contrario). Si no hay exactamente uno, la partida no participa de las comparaciones de línea.
- CA2: Para cada métrica del catálogo del rol (§6.3) calcula el `LaneDiff` por partida y, por segmento: diferencia media, mediana y **% de partidas en que superás al rival**.
- CA3: Las métricas a minuto 10/15 (oro, CS, XP) salen de la timeline; si la partida no tiene timeline, esas métricas quedan nulas y no se imputan.

### RF-09 · Factores personales de victoria
- CA1: Para cada segmento con muestra suficiente (≥ 8 victorias y ≥ 8 derrotas), calcula para cada métrica del catálogo el tamaño de efecto (d de Cohen) entre victorias y derrotas.
- CA2: Devuelve las métricas ordenadas por |d|, marcando como relevantes las de |d| ≥ 0,5.
- CA3: Interpretación en texto: "En mid, cuando ganás llegás al 15 con +450 de oro sobre tu rival; cuando perdés, con −380. Es lo que más separa tus victorias de tus derrotas."
- CA4 (implementación): las métricas de timeline se comparan como diferencia contra el rival de línea (`LaneDiff`); el resto, por valor propio. Cada métrica necesita a su vez 8 valores en victorias y 8 en derrotas (un dato faltante no se imputa); si no hay varianza, la métrica no se informa. Se expone dentro de `GetRoleReportQuery` (`winFactors`).

### RF-10 · Pool de campeones por segmento
- CA1: Por rol: campeones jugados con N, winrate + Wilson, victorias netas, `LaneDiff` de oro@15 medio.
- CA2: Clasifica cada campeón en `Fuerte` (límite inferior de Wilson > 50 %), `Débil` (límite superior < 50 %), `Sin evidencia` (N < 10 o intervalo que cruza 50 % con N ≥ 10 → `Neutral`).
- CA3: Tendencia: winrate de las últimas 10 partidas con ese campeón vs. las primeras 10 (solo si N ≥ 20).
- CA4 (implementación): con N < 10 el campeón queda `SinEvidencia` aunque el intervalo no cruce 50 %. Insights: `Pool` solo para `Fuerte` y `Débil` (el débil puede sugerir pausarlo: tiene victorias netas negativas, así que R1 se cumple); `Tendencia` cuando el winrate cambia al menos **20 puntos** entre las primeras y las últimas 10, y nunca sugiere abandonar. El `LaneDiff` medio es el de oro@15.

### RF-11 · Matchups por clase
- CA1: Por rol, rendimiento (winrate, `LaneDiff` medio) agrupado por **clase del campeón rival de línea**.
- CA2: Identifica campeones propios que rinden bien contra cualquier clase ("seguros para elegir temprano") vs. los que dependen del matchup.
- CA4 (implementación): la clase del rival se resuelve con `ChampionClassCatalog` para su rol; las partidas sin rival único o con un rival fuera del catálogo no entran y se informan aparte. El `LaneDiff` medio es el de oro@15. Un campeón propio se evalúa con N ≥ 10 y al menos dos clases rivales con **3 partidas o más**: `Seguro` si gana la mitad o más contra todas ellas, `DependeDelMatchup` si gana contra unas y no contra otras, `SinVentaja` si pierde contra todas; si no, `SinEvidencia`. Insights `Matchup`: por clase rival con muestra de subsegmento (15) y un intervalo de Wilson que no cruce 50 %, y por campeón `Seguro` o `DependeDelMatchup`. Ninguno sugiere abandonar (R1).
- CA3: **Cerrado por el spike S-01** (`docs/spikes.md`): Match-V5 solo expone `pickTurn` en `teams[].bans[]` (turno de ban). No hay orden de selección de campeones, así que **CA2 es la versión final** y no se implementa "pickeás primero con X".

### RF-12 · Reporte de devolución por segmento **[core]**
- CA1: Genera una lista de `Insight` por segmento, de tipos: `Fortaleza`, `Ajuste`, `Pool`, `Matchup`, `Tendencia`, `MuestraInsuficiente`.
- CA2: Cada insight incluye: segmento, tipo, prioridad (0–100), evidencia (métrica, valor propio, valor rival, N) y texto generado por **plantillas** en español rioplatense. No usa IA.
- CA3: Reglas de negocio obligatorias (testeadas):
  - **R1 – Respetar la estrategia:** nunca se genera una recomendación de abandonar un rol/clase/campeón cuyo segmento tenga victorias netas > 0 y muestra suficiente.
  - **R2 – Muestra:** ningún insight `Fortaleza`/`Ajuste`/`Pool` sobre un segmento sin muestra suficiente; en su lugar, `MuestraInsuficiente`.
  - **R3 – Priorización:** prioridad = f(|tamaño de efecto| o |LaneDiff normalizado|, peso del segmento en la cuenta, recencia). Máximo 3 `Ajuste` por rol para no abrumar.
    - Fórmula: `prioridad = round(100 × (0,60 × efecto + 0,25 × peso + 0,15 × recencia))`, acotada a 0–100.
    - `efecto` (0–1): para un segmento, `|winrate − 0,5| × 2`; para una métrica, `min(|LaneDiff relativo| × peso de la métrica, 1)`, donde el `LaneDiff` relativo es la diferencia media sobre la media del rival, con el signo según el sentido de la métrica.
    - `peso`: partidas del segmento / partidas válidas de la cuenta. `recencia`: proporción de partidas del segmento jugadas en los últimos 30 días.
    - Un insight de métrica solo se genera si el `LaneDiff` relativo es de al menos **10 %** y el % de partidas superando al rival va en el mismo sentido.
    - Ante igual prioridad, el orden es determinista (más partidas primero, después tipo, rol, clase y métrica).
  - **R4 – Sin culpas ajenas:** el sistema no atribuye derrotas a compañeros ni muestra Riot IDs de otros jugadores.
- CA4: Reporte cacheado por cuenta; se invalida al terminar una sincronización.

### RF-13 · Puntos de quiebre (feature sorpresa)
- CA1: Calcula la curva de victorias netas en el tiempo (por partida y agregada por semana).
- CA2: Detecta hasta 3 puntos de quiebre: momentos donde la pendiente de la curva (ventana móvil de 20 partidas) cambia de signo o de magnitud más allá de un umbral configurable. Los puntos detectados por `BreakPointDetector` deben estar separados entre sí por una **distancia mínima configurable** (por defecto **25 partidas**), para que una sola racha no consuma los 3 cupos con puntos casi consecutivos. Umbrales por defecto (configurables en `BreakPointSettings`): la pendiente se mide en victorias netas por partida (de −1 a +1) sobre las 20 partidas previas y las 20 siguientes; una partida es candidata si la pendiente cambia al menos **0,6**, o al menos **0,3** si además cambia de signo. Entre candidatas se eligen primero los cambios más grandes.
- CA3: Para cada punto, compara las 30 partidas previas con las 30 posteriores: cambio en distribución de roles, clases y campeones, y en las métricas clave. Devuelve una explicación: "Desde el 12/08 tu curva pasó de −0,2 a +0,4 victorias netas por partida. En ese período pasaste de 45 % a 10 % de partidas de jungla y empezaste a jugar Brand y Zyra en soporte."
- CA4: Lenguaje de correlación, nunca de causalidad ("coincide con", no "porque").

### RF-14 · Preguntas en lenguaje natural (tecnología no estándar) **[core]**
- CA1: `POST` con una pregunta en texto (máx. 500 caracteres) sobre la cuenta analizada.
- CA2: El LLM responde usando **herramientas** que mapean a queries de Application (§9.2). El LLM no calcula estadísticas: solo puede citar números devueltos por las herramientas.
- CA3: Si la pregunta está fuera del dominio de la cuenta (o pide algo que el sistema no tiene), responde que no puede y sugiere qué sí puede responder.
- CA4: La respuesta incluye la lista de herramientas invocadas (trazabilidad, se muestra en el cliente como "basado en: …").
- CA5: Límite de uso: máx. 10 preguntas por minuto por cliente y máx. 5 llamadas a herramientas por pregunta (OWASP API4).
- CA6: Si el proveedor de IA no está configurado o falla, el endpoint devuelve `503` ProblemDetails y el resto del sistema sigue funcionando.

### RF-15 · Catálogo de campeones
- CA1: Al iniciar (y bajo demanda) descarga de Data Dragon la versión vigente y la lista de campeones (id, nombre, tags, imagen).
- CA2: La clase de un campeón es su primer tag. Debe existir un override configurable (tabla `ChampionClassOverride`) para corregir casos puntuales.
- CA3: El override puede ser **general** (sin rol) o **por rol**: un híbrido como Brand es soporte cuando se juega en soporte y sigue siendo mago en mid. Precedencia: override del rol → override general → primer tag. La migración inicial siembra Lux, Morgana, Seraphine, Zyra, Brand y Pantheon como `Support` en soporte.

### RF-16 · Cliente web **[core]**
- CA1: Pantallas: (1) registrar cuenta y ver progreso de sincronización; (2) resumen de la cuenta + curva de victorias netas con puntos de quiebre; (3) detalle por rol (insights, comparación vs. rival, pool, matchups); (4) chat de preguntas.
- CA2: Cada número mostrado lleva su N ("en 42 partidas") y cada insight su evidencia expandible.
- CA3: Accesible: contraste AA, navegable por teclado, gráficos con alternativa textual (tabla).

---

## 5. Requerimientos no funcionales

| ID | Categoría | Requerimiento |
|---|---|---|
| RNF-01 | Performance | Endpoints de lectura del reporte < 300 ms p95 con reporte cacheado; < 2 s recalculado con 1.000 partidas. |
| RNF-02 | Performance | Ingesta inicial de ~600 partidas + timelines en ≤ 30 min con clave personal (limitado por Riot, no por el sistema). |
| RNF-03 | Escalabilidad | Ingesta desacoplada del request (cola en memoria + worker). Diseño preparado para reemplazar la cola por un broker (plan de evolución). Partidas inmutables → cache permanente. |
| RNF-04 | Seguridad | Checklist OWASP API Security Top 10 (2023) aplicado (§8). Secretos solo por variables de entorno. |
| RNF-05 | Contrato HTTP | OpenAPI 3.1, errores como ProblemDetails (RFC 9457), versionado `/api/v1`, localización de mensajes es-AR / en (ADR-002). |
| RNF-06 | Observabilidad | Logging estructurado (Serilog, JSON), correlation id por request, logs de cada llamada a Riot y al LLM (sin la API key ni el contenido completo del prompt). Health checks `/health/live` y `/health/ready` (DB). |
| RNF-07 | Calidad | Tests unitarios de Domain y Application con cobertura real de casos de uso; ≥ 1 test de integración del flujo crítico (§11). CI en cada push. |
| RNF-08 | Portabilidad | `docker compose up` levanta todo sin pasos manuales, con datos de demo (§10.4). |
| RNF-09 | Cumplimiento Riot | Uso con clave personal (proyecto escolar, no público). No exponer Riot IDs históricos ni desanonimizar jugadores. Solo análisis post-partida. |
| RNF-10 | Determinismo | Toda cifra que ve el usuario sale del motor determinístico. El LLM nunca es fuente de números. |

---

## 6. Modelo de dominio

### 6.1 Agregados y entidades

```
TrackedAccount (Aggregate Root)
  Id: Guid
  Puuid: Puuid (VO)
  RiotId: RiotId (VO: GameName, TagLine)
  Platform: Platform (enum: LA1, LA2, NA1, BR1, …)
  RegisteredAt: DateTimeOffset
  LastSyncedAt: DateTimeOffset?
  RankSnapshots: List<RankSnapshot>

SyncJob (Aggregate Root)
  Id: Guid
  AccountId: Guid
  Mode: SyncMode (Initial | Incremental)
  Status: SyncStatus (Pending → Running → Completed | Failed)   // máquina de estados en el dominio
  Discovered, Downloaded, Failed: int
  StartedAt, FinishedAt: DateTimeOffset?
  FailureReason: string?
  Métodos: Start(), RegisterDiscovered(n), RegisterDownloaded(), RegisterFailure(), Complete(), Fail(reason)
  Invariantes: no se puede Complete() si no está Running; contadores no negativos.

Match (Aggregate Root, inmutable)
  MatchId: MatchId (VO, ej. "LA2_1234567890")
  Queue: Queue (Solo=420 | Flex=440)
  Patch: PatchVersion (VO, de gameVersion "15.23.xxx" → 15.23)
  StartedAt: DateTimeOffset
  Duration: TimeSpan
  IsRemake: bool
  HasTimeline: bool
  Participants: IReadOnlyList<ParticipantPerformance> (10)

ParticipantPerformance (Entity dentro de Match)
  ParticipantId: int (1..10)
  PuuidHash: string            // SHA-256 del PUUID; el PUUID crudo solo se guarda para la cuenta analizada
  TeamId: TeamSide (Blue | Red)
  Role: Role?
  ChampionId: int
  Win: bool
  Stats: PerformanceStats (VO con las métricas de §6.3)
  Timeline: LaneTimelineStats? (VO: Gold@10, Gold@15, Cs@10, Cs@15, Xp@10, Xp@15)

Champion (catálogo)
  Id: int, Key: string, Name: string, Tags: string[], ImageUrl
  Class: ChampionClass (primer tag u override)
```

`RawMatchPayload` (Infrastructure, no dominio): JSON crudo de Match y Timeline en `jsonb`, para poder recalcular métricas nuevas sin volver a pedir a Riot. Relación 1:1 **unidireccional por `MatchId`**: `Match` no tiene propiedad de navegación hacia `RawMatchPayload`, para que las consultas analíticas nunca carguen los payloads `jsonb` pesados (ADR-008).

### 6.2 Value objects relevantes
`Puuid`, `RiotId` (`GameName` de 3–16 caracteres que **admite espacios internos**, ej. `DON IBARRA#TAXI`; `TagLine` de 3–5 caracteres sin espacios; ninguno contiene `#`. En la URL de Account-V1 los espacios se codifican; Riot resuelve sin distinguir mayúsculas), `MatchId`, `PatchVersion`, `Role`, `Queue`, `ChampionClass`, `Segment` (combinación de dimensiones, igualdad estructural), `WinRate` (victorias, partidas, `Value`, `WilsonLower`, `WilsonUpper`), `MetricValue`, `EffectSize`.

### 6.3 Catálogo de métricas por rol
Fuente: `info.participants[]` de Match-V5, su objeto `challenges` y las `participantFrames` de la timeline (`frameInterval` = 60 s, así que el minuto N es `frames[N]`).

**Verificado en los spikes S-02 y S-03** (`docs/spikes.md`, 100 partidas a lo largo de 365 días):
- `challenges.killParticipation` y `challenges.teamDamagePercentage` están presentes en el **100 %** de los participantes de partidas válidas (930/930). Los fallbacks de la tabla se mantienen por defensa, con su test.
- Todos los campos base de esta sección (`visionScore`, `neutralMinionsKilled`, `damageDealtToObjectives`, `timeCCingOthers`, etc.) están en el 100 % de los participantes.
- `teamPosition` es **confiable en Flex**: 0/880 vacíos o distintos de `individualPosition`. Los vacíos aparecen **solo en remakes**, por eso el filtro de remakes (RF-07 CA4) se aplica **antes** de clasificar por rol (RF-07 CA3).
- Hay Timeline-V5 para el 100 % de las partidas, incluidas las de hace 364 días, con frame del minuto 15 en todas las de 16 min o más.

Métricas comunes (todos los roles):

| Métrica | Cálculo |
|---|---|
| `KillParticipation` | `challenges.killParticipation` (fallback: (K+A)/kills del equipo) |
| `DeathsPerMin` | `deaths / minutos` |
| `DamageShare` | `challenges.teamDamagePercentage` (fallback: daño a campeones / daño del equipo) |
| `GoldPerMin` | `goldEarned / minutos` |
| `VisionPerMin` | `visionScore / minutos` |
| `GoldDiff@15` | timeline: oro propio − oro rival de línea al minuto 15 (ver nota de métricas de timeline) |

Métricas específicas:

| Rol | Métricas |
|---|---|
| Top | `CsDiff@10`, `XpDiff@15`, `SoloKills`, `TurretPlatesTaken`, `DamageToBuildings` |
| Jungle | `JungleCsPerMin` (`neutralMinionsKilled`/min), `ObjectiveDamage` (`damageDealtToObjectives`), `EpicMonsterKills` (`dragonKills + baronKills`), `ControlWardsPlaced`, `XpDiff@15` |
| Mid | `CsDiff@10`, `CsPerMin`, `SoloKills`, `DamagePerMin` |
| Bottom | `CsPerMin`, `CsDiff@10`, `DamagePerGold` (daño a campeones / oro), `DamageShare` (peso doble) |
| Support | `VisionPerMin` (peso doble), `ControlWardsPlaced`, `WardsKilled`, `TimeCCingOthers`/min, `AssistsPerMin` |

El catálogo vive en **Domain** como datos (`MetricCatalog`), no como `if` dispersos. Cada métrica declara: id, nombre visible, sentido (`HigherIsBetter`/`LowerIsBetter`), si requiere timeline, y roles donde aplica.

Definiciones cerradas al implementar Domain:
- **Métricas de timeline:** el catálogo y la tabla `participants` guardan el **valor propio** de cada participante (`GoldAt15`, `CsAt10`, `XpAt15`, …). Las métricas `…Diff@N` de las tablas son la diferencia contra el rival de línea, que calcula `LaneComparison` por partida (`LaneDiff`). Así el mismo dato sirve para comparar contra el rival y para los factores de victoria.
- **`EpicMonsterKills`** = `dragonKills + baronKills` del participante (los que aseguró él). "Participadas" pediría `challenges.dragonTakedowns`/`baronTakedowns`, que no se verificaron en los spikes; queda en el plan de evolución.

### 6.4 Servicios de dominio (puros, sin I/O — núcleo del TDD)

| Servicio | Responsabilidad |
|---|---|
| `LaneOpponentResolver` | Dada una partida y un participante, devuelve el rival de línea o `null`. |
| `RoleProfiler` | Determina rol principal / secundarios en una ventana. |
| `Segmenter` | Agrupa partidas en segmentos por dimensiones. |
| `WilsonInterval` | Intervalo de confianza 95 % para proporciones. |
| `LaneComparison` | `LaneDiff` por métrica y agregados por segmento. |
| `WinFactorAnalyzer` | d de Cohen por métrica entre victorias y derrotas de un segmento. |
| `ChampionPoolAnalyzer` | Clasificación Fuerte / Débil / Neutral / Sin evidencia y tendencia. |
| `MatchupAnalyzer` | Rendimiento por clase del rival de línea. |
| `NetWinsCurve` | Serie acumulada y agregada por semana. |
| `BreakPointDetector` | Detección de cambios de pendiente + diff de composición antes/después. |
| `InsightEngine` | Aplica reglas R1–R4 y genera `Insight`s priorizados. |
| `InsightTextRenderer` | Plantillas es-AR para cada tipo de insight (en Application si se localiza). |

### 6.5 Reglas e invariantes clave (cada una con su test)
1. Una partida remake no entra en ningún cálculo.
2. Una partida sin rival de línea único no entra en comparaciones de línea, pero sí en winrate del segmento.
3. Métricas de timeline nulas no se imputan con ceros.
4. R1–R4 del RF-12.
5. `SyncJob` respeta su máquina de estados.
6. `NetWins` total = victorias − derrotas de las partidas válidas (propiedad verificable).

### 6.6 Muestra suficiente (configurable, valores por defecto)
| Afirmación | Mínimo |
|---|---|
| Estadística de segmento (rol) | 15 partidas |
| Subsegmento (clase dentro del rol) | 15 partidas |
| Campeón en el pool | 10 partidas |
| Factores de victoria | 8 victorias y 8 derrotas |
| Tendencia de campeón | 20 partidas |
| Punto de quiebre | 30 partidas a cada lado |

---

## 7. Arquitectura

### 7.1 Clean Architecture (ADR-001)

```mermaid
flowchart TB
    subgraph Presentation["LeagueOfKnowledge.Api (Presentation)"]
        C[Controllers delgados] --> M[MediatR ISender]
        MW[Middleware: ProblemDetails, rate limiting, auth, correlation id]
    end
    subgraph Application["LeagueOfKnowledge.Application"]
        CMD[Commands + Handlers]
        QRY[Queries + Handlers]
        VAL[FluentValidation + Pipeline behaviors]
        PORTS[Puertos: IRiotGateway, IMatchRepository, ISyncQueue, IChampionCatalog, IAskAssistant, IClock]
    end
    subgraph Domain["LeagueOfKnowledge.Domain"]
        ENT[Entidades y VOs]
        SRV[Servicios de dominio: motor de contexto]
    end
    subgraph Infrastructure["LeagueOfKnowledge.Infrastructure"]
        EF[EF Core + Npgsql: DbContext, repositorios, migraciones]
        RIOT[RiotGateway: HttpClient + rate limiter + resiliencia]
        DD[DataDragonClient]
        BG[SyncWorker: BackgroundService + Channel]
        AI[AskAssistant: Microsoft.Extensions.AI IChatClient + tools]
    end
    Client[Cliente web SPA] -->|HTTP/JSON| C
    M --> CMD & QRY
    CMD & QRY --> PORTS
    CMD & QRY --> SRV
    SRV --> ENT
    EF & RIOT & DD & BG & AI -.implementan.-> PORTS
    EF --> DB[(PostgreSQL)]
    RIOT --> RiotAPI[Riot Games API]
    DD --> DDragon[Data Dragon CDN]
    AI --> LLM[Proveedor LLM]
```

**Regla de dependencias:** `Domain` no referencia nada. `Application` → `Domain`. `Infrastructure` → `Application` + `Domain`. `Api` → `Application` + `Infrastructure` (solo para composición en `Program.cs`). **Prohibido**: `DbContext` en controllers, entidades de dominio en respuestas HTTP, `HttpClient` en Application. Se verifica con un test de arquitectura (NetArchTest o equivalente).

### 7.2 Estructura de la solución

```
LeagueOfKnowledge.sln
├── src/
│   ├── LeagueOfKnowledge.Domain/
│   │   ├── Accounts/        (TrackedAccount, RankSnapshot, RiotId, Puuid)
│   │   ├── Matches/         (Match, ParticipantPerformance, PerformanceStats, LaneTimelineStats)
│   │   ├── Sync/            (SyncJob, SyncStatus)
│   │   ├── Champions/       (Champion, ChampionClass)
│   │   ├── Analysis/        (MetricCatalog, Segmenter, LaneComparison, WinFactorAnalyzer, …)
│   │   ├── Insights/        (Insight, InsightType, InsightEngine, reglas)
│   │   └── Common/          (Result, DomainException, WilsonInterval)
│   ├── LeagueOfKnowledge.Application/
│   │   ├── Abstractions/    (puertos)
│   │   ├── Accounts/        (RegisterAccount, GetAccountSummary)
│   │   ├── Sync/            (StartSync, GetSyncStatus, ProcessSyncJob)
│   │   ├── Analysis/        (GetRoleReport, GetChampionPool, GetMatchups, GetNetWinsCurve, GetBreakPoints)
│   │   ├── Ask/             (AskQuestion)
│   │   ├── Behaviors/       (ValidationBehavior, LoggingBehavior)
│   │   └── DependencyInjection.cs
│   ├── LeagueOfKnowledge.Infrastructure/
│   │   ├── Persistence/     (LeagueOfKnowledgeDbContext, Configurations, Repositories, Migrations)
│   │   ├── Riot/            (RiotGateway, RiotRateLimiter, DTOs de Riot, mapeo a dominio)
│   │   ├── DataDragon/
│   │   ├── Sync/            (SyncQueue con Channel<T>, SyncWorker : BackgroundService)
│   │   ├── Ai/              (AskAssistant, definición de tools, prompts)
│   │   └── DependencyInjection.cs
│   └── LeagueOfKnowledge.Api/
│       ├── Controllers/
│       ├── Contracts/       (DTOs de request/response)
│       ├── Middleware/
│       ├── Localization/    (recursos es-AR / en)
│       └── Program.cs
├── client/                  (SPA — ver ADR-009)
├── tests/
│   ├── LeagueOfKnowledge.Domain.Tests/
│   ├── LeagueOfKnowledge.Application.Tests/
│   ├── LeagueOfKnowledge.Architecture.Tests/
│   └── LeagueOfKnowledge.Api.IntegrationTests/   (WebApplicationFactory + Testcontainers PostgreSQL + WireMock.Net para Riot)
├── seed/                    (dump de demo, ver §10.4)
├── docs/
│   ├── PROBLEMA.md
│   ├── SPEC-IMPLEMENTACION.md
│   ├── BACKLOG.md
│   ├── spikes.md            (resultados de S-01 a S-05)
│   ├── PLAN-EVOLUCION.md
│   ├── OWASP-CHECKLIST.md
│   ├── XFACTOR.md
│   └── adr/
├── docker-compose.yml
├── .env.example
├── .github/workflows/ci.yml
├── CLAUDE.md
└── README.md
```

### 7.3 Paquetes previstos
| Capa | Paquetes |
|---|---|
| Application | `MediatR` **12.4.1** (ver nota), `FluentValidation`, `FluentValidation.DependencyInjectionExtensions` |
| Infrastructure | `Npgsql.EntityFrameworkCore.PostgreSQL`, `Microsoft.EntityFrameworkCore.Design`, `Microsoft.Extensions.Http.Resilience`, `Microsoft.Extensions.AI` y **`Google.GenAI` 2.3.0** (SDK oficial de Gemini con adaptador `IChatClient`; ver §10.7 y ADR-004) |
| Api | `Microsoft.AspNetCore.OpenApi`, `Swashbuckle.AspNetCore.SwaggerUI` (o Scalar), `Serilog.AspNetCore`, `Asp.Versioning.Mvc`, `Asp.Versioning.Mvc.ApiExplorer` y `Asp.Versioning.OpenApi` (un documento OpenAPI por versión) |
| Tests | `xunit`, `FluentAssertions` **7.2.0** (ver nota), `NSubstitute`, `Microsoft.AspNetCore.Mvc.Testing`, `Testcontainers.PostgreSql`, `WireMock.Net`, `NetArchTest.Rules`, `coverlet.collector` |

> **Nota de versiones:** los paquetes de Microsoft (EF Core, Npgsql, ASP.NET Core, `Microsoft.Extensions.*`) se mantienen en la línea **10.x**, alineados con el runtime de .NET 10. Las versiones 11.x apuntan a `net11.0` o arrastran dependencias 11.x. **FluentAssertions** se fija en 7.2.0, la última con licencia Apache 2.0: desde v8 la licencia es comercial. Es el mismo criterio que con MediatR.

> **Nota MediatR:** desde 2025 las versiones nuevas de MediatR (v13+) tienen licencia comercial (con licencia gratuita para casos no comerciales/pequeños). Se fija **`MediatR` 12.4.1**, la última versión open source bajo licencia Apache 2.0. Decisión registrada en ADR-001.

---

## 8. Seguridad

### 8.1 Checklist OWASP API Security Top 10 (2023) → `docs/OWASP-CHECKLIST.md`
Resumen de las medidas; el checklist detalla, por riesgo, la clase o middleware que lo implementa y el test que lo verifica.

| Riesgo | Medida en League of Knowledge |
|---|---|
| API1 Broken Object Level Authorization | Recursos de cuenta solo accesibles por `accountId` existente; no se exponen PUUIDs de terceros (se guardan hasheados). |
| API2 Broken Authentication | Endpoints de escritura (registrar cuenta, sincronizar) requieren `X-Admin-Key` validada con comparación en tiempo constante; la clave viene de variable de entorno. |
| API3 Broken Object Property Level Authorization | DTOs de respuesta explícitos; nunca se serializan entidades ni el JSON crudo de Riot. |
| API4 Unrestricted Resource Consumption | Rate limiting de ASP.NET Core (fixed window global + política estricta en `/ask`); paginación con máximo; límite de 500 caracteres por pregunta, máx. 5 tool calls y tope de tokens por respuesta. Sin listados paginados: las series están acotadas por la ventana de 365 días. |
| API5 Broken Function Level Authorization | Política de autorización `Admin` aplicada por atributo a comandos; tests que verifican `401/403`. |
| API6 Unrestricted Access to Sensitive Business Flows | Un solo `SyncJob` activo por cuenta (`409`). |
| API7 SSRF | Hosts de Riot y Data Dragon fijos por configuración; región desde enum cerrado; ninguna URL se arma con input libre. |
| API8 Security Misconfiguration | Sin política CORS: el cliente se sirve desde el mismo origen (nginx/proxy de Vite) y los navegadores bloquean otros orígenes; headers de seguridad (`nosniff`, `X-Frame-Options`, `Referrer-Policy`, CSP en nginx); detalles de excepción solo en Development; TLS en el proxy de entrada en producción. |
| API9 Improper Inventory Management | Versionado `/api/v1`; OpenAPI publicado y actualizado por CI. |
| API10 Unsafe Consumption of APIs | Timeouts y reintentos acotados a Riot; validación de los payloads (campos requeridos, rangos); la salida del LLM se trata como no confiable (texto plano, sin ejecutar ni renderizar HTML). |
| LLM (extra) | Mitigación de prompt injection: system prompt fijo, la pregunta del usuario va como mensaje de usuario, herramientas de solo lectura, sin acceso a datos fuera de la cuenta analizada. |

### 8.2 Secretos (variables de entorno, ver `.env.example`)
`RIOT__APIKEY`, `RIOT__PLATFORM` (default `LA2`), `RIOT__REGIONALROUTE` (default `americas`), `ADMIN__APIKEY`, `AI__PROVIDER`, `AI__APIKEY`, `AI__MODEL`, `AI__ENDPOINT`, `CONNECTIONSTRINGS__LEAGUEOFKNOWLEDGE`.

---

## 9. Contrato HTTP (API First — ADR-002)

### 9.1 Endpoints `/api/v1`

| Método | Ruta | Caso de uso | Auth | Respuestas |
|---|---|---|---|---|
| POST | `/accounts` | `RegisterAccountCommand` | Admin | 201, 200, 400, 401, 403, 404, 502 |
| GET | `/accounts/{accountId}` | `GetAccountQuery` | — | 200, 404 |
| POST | `/accounts/{accountId}/sync` | `StartSyncCommand` (`mode=initial\|incremental`) | Admin | 202, 401, 403, 404, 409 |
| GET | `/accounts/{accountId}/sync/{jobId}` | `GetSyncStatusQuery` | — | 200, 404 |
| GET | `/accounts/{accountId}/summary` | `GetAccountSummaryQuery` | — | 200, 404 |
| GET | `/accounts/{accountId}/roles` | `GetRolesOverviewQuery` | — | 200 |
| GET | `/accounts/{accountId}/roles/{role}/report` | `GetRoleReportQuery` (insights + comparación vs. rival + factores) | — | 200, 400, 404 |
| GET | `/accounts/{accountId}/roles/{role}/champions` | `GetChampionPoolQuery` | — | 200, 400, 404 |
| GET | `/accounts/{accountId}/roles/{role}/matchups` | `GetMatchupsQuery` | — | 200, 400, 404 |
| GET | `/accounts/{accountId}/net-wins` | `GetNetWinsCurveQuery` (`queue`, `role`, `from`, `to`, `granularity=match\|week`; sin `granularity` devuelve las dos series) | — | 200, 400, 404 |
| GET | `/accounts/{accountId}/break-points` | `GetBreakPointsQuery` (`queue`, `from`, `to`; con menos de 60 partidas válidas devuelve la lista vacía y `minimumGames`) | — | 200, 400, 404 |
| POST | `/accounts/{accountId}/ask` | `AskQuestionCommand` | — (rate limited) | 200, 400, 404, 429, 503 |
| POST | `/champions/sync` | `SyncChampionsCommand` (RF-15 CA1, "bajo demanda") | Admin | 200, 401, 403, 502 |
| GET | `/health/live`, `/health/ready` | Health checks | — | 200, 503 |

Filtros comunes de query string: `queue=solo|flex|all` (default `all`), `from`, `to` (ISO 8601).

Autenticación de los comandos `Admin`: header `X-Admin-Key` comparado en tiempo constante con `ADMIN__APIKEY`; sin header `401`, con clave inválida `403`. Mapeo de errores: validación `400`, recurso inexistente `404`, job activo `409` (también si dos pedidos simultáneos chocan con el índice único parcial; incluye `activeSyncJobId` cuando se conoce), falla de Riot o Data Dragon `502`, invariante de dominio `422`.

Errores: siempre `application/problem+json` con `type`, `title`, `status`, `detail`, `instance`, `traceId` y `errors` (validación). Títulos y detalles localizados según `Accept-Language` (es-AR por defecto).

### 9.2 Herramientas expuestas al LLM (RF-14)
Cada tool es un wrapper fino sobre una query de Application, de **solo lectura** y con la cuenta fijada por el servidor (el modelo no elige `accountId`):

| Tool | Query | Parámetros |
|---|---|---|
| `get_account_summary` | `GetAccountSummaryQuery` | `queue?` |
| `get_role_report` | `GetRoleReportQuery` | `role` (enum) |
| `get_champion_pool` | `GetChampionPoolQuery` | `role` |
| `get_champion_stats` | `GetChampionPoolQuery` filtrado | `championName` |
| `get_matchups` | `GetMatchupsQuery` | `role` |
| `get_net_wins` | `GetNetWinsCurveQuery` | `role?`, `from?`, `to?` |
| `get_break_points` | `GetBreakPointsQuery` | — |

Las 7 están implementadas en `v0.3`. `get_net_wins` devuelve la serie semanal; `get_champion_stats` consulta el pool de cada rol filtrado por nombre (sin distinguir mayúsculas ni tildes) y devuelve los roles donde se jugó el campeón. Pasada la quinta llamada, la herramienta no se ejecuta y el modelo recibe un aviso; "basado en" lista solo las herramientas ejecutadas.

System prompt (resumen; versión completa en `Infrastructure/Ai/Prompts`): rol de analista que explica en español rioplatense claro; solo usa números de las herramientas y menciona el N; respeta la regla R1; si no hay datos, lo dice; no habla de otros jugadores; no responde temas ajenos a la cuenta.

---

## 10. Integraciones e infraestructura

### 10.1 Riot API
| Uso | Endpoint | Host |
|---|---|---|
| Riot ID → PUUID | `GET /riot/account/v1/accounts/by-riot-id/{gameName}/{tagLine}` | `americas.api.riotgames.com` |
| IDs de partidas | `GET /lol/match/v5/matches/by-puuid/{puuid}/ids?queue=&startTime=&start=&count=100` | `americas.api.riotgames.com` |
| Partida | `GET /lol/match/v5/matches/{matchId}` | `americas.api.riotgames.com` |
| Timeline | `GET /lol/match/v5/matches/{matchId}/timeline` | `americas.api.riotgames.com` |
| Rango actual | `GET /lol/league/v4/entries/by-puuid/{puuid}` | `{platform}.api.riotgames.com` (LAS = `la2`) |
| Campeones | `https://ddragon.leagueoflegends.com/api/versions.json` y `/cdn/{version}/data/es_AR/champion.json` | Data Dragon |

- Header `X-Riot-Token` con la clave desde configuración y **`User-Agent` propio** (ej. `LeagueOfKnowledge/1.0`). Riot está detrás de Cloudflare, que rechaza con `403` (*error code: 1010*) los pedidos con el `User-Agent` por defecto de algunas librerías (detectado en los spikes del día 1).
- `RiotRateLimiter`: dos ventanas deslizantes (20/1 s, 100/120 s) por host, implementado con `System.Threading.RateLimiting` y con margen (ej. 90/120 s).
- `429`: esperar `Retry-After` y reintentar; `5xx`: reintento exponencial (máx. 3) vía `Microsoft.Extensions.Http.Resilience`; `403` de Riot (cuerpo JSON `status`): clave vencida → el job pasa a `Failed` con motivo "clave de Riot inválida o vencida". Un `403` de Cloudflare (cuerpo `error code: 1010`) no es un problema de clave y se registra como error de configuración del cliente.
- Retención: las partidas se conservan ~2 años en Riot. **S-02 confirmó timelines disponibles en toda la ventana de 365 días** (100/100, incluida una de hace 364 días).
- **Tiempo de ingesta medido (S-04):** 100 partidas con sus timelines en 249,8 s, sin `429`, con margen 19/1 s y 95/120 s. El cuello de botella es la ventana de 100 cada 2 min: la sincronización anual de la cuenta de prueba (481 partidas) lleva unos 20 min y la de 600 partidas, unos 25 min (cumple RNF-02).

### 10.2 Ingesta en segundo plano (ADR-005)
- `ISyncQueue` (Application) implementado con `Channel<Guid>` acotado (Infrastructure).
- `SyncWorker : BackgroundService` lee jobs, crea un scope por job y ejecuta `ProcessSyncJobCommand` vía MediatR (la lógica vive en Application, no en el worker).
- Al iniciar la app, los jobs en `Running`/`Pending` se re-encolan (reanudación).
- Persistencia por partida en una transacción: payload crudo + entidades derivadas.

### 10.3 Persistencia
- PostgreSQL 17 + EF Core 10 (Npgsql). Migraciones en Infrastructure; se aplican al iniciar en Development y, en el compose, con `Database__MigrateOnStartup=true`.
- Tablas: `accounts`, `rank_snapshots`, `sync_jobs`, `matches`, `participants` (métricas en columnas para consultas; timeline stats en columnas nulables), `raw_match_payloads` (`jsonb`), `champions`, `champion_class_overrides`, `ask_logs` (pregunta, tools usadas, latencia, sin datos sensibles).
- `raw_match_payloads` usa `match_id` como clave primaria y foránea hacia `matches`, sin propiedad de navegación desde `Match` (relación 1:1 unidireccional): las consultas analíticas no traen el `jsonb`; el payload solo se lee explícitamente al reprocesar.
- Índices: `participants (match_id)`, `participants (puuid_hash)`, `matches (started_at)`, `matches (queue)`.
- Cache del reporte: `IMemoryCache` por `accountId` + versión de datos (se invalida al completar sync).

### 10.4 Datos de demo y ejecución sin clave
- `seed/demo.sql.gz`: dump con la cuenta de demo (la cuenta principal de un integrante) ya sincronizada y el catálogo de campeones.
- El compose restaura el seed si la base está vacía. Con eso, `docker compose up` funciona **sin clave de Riot ni de IA** (el chat responde `503` sin clave de IA; el resto funciona).
- Con `RIOT__APIKEY` configurada, se puede sincronizar en vivo las partidas nuevas durante la defensa.
- El seed guarda solo el PUUID hasheado de los demás participantes y no guarda sus Riot IDs.

### 10.5 Docker Compose
Servicios: `db` (postgres:17, healthcheck), `api` (build multi-stage, depende de `db` healthy, migra al iniciar), `client` (build + nginx, proxy `/api` → `api`) y `seed` (restaura `seed/demo.sql.gz` una vez). El perfil `ollama` de IA local no se implementó: pasa a `docs/PLAN-EVOLUCION.md`. Volumen persistente para la base. Puertos: client `8080`, api `5080`, db solo interno.

### 10.6 CI (GitHub Actions — ADR-003)
`.github/workflows/ci.yml` en cada push y PR: `dotnet restore` → `dotnet build -c Release --no-restore` (warnings como errores en Domain/Application) → `dotnet test` con cobertura (coverlet) → publicar reporte → build del cliente → `docker compose build` como verificación. Los tests de integración usan Testcontainers (Docker disponible en `ubuntu-latest`).

### 10.7 Proveedor de IA (ADR-004, spike S-05)
- **Implementación:** `Google.GenAI` 2.3.0 (`client.AsIChatClient(modelo)`) detrás de `IChatClient`, con `ChatClientBuilder().UseFunctionInvocation()` y un máximo de 5 iteraciones. Application solo conoce `IAskAssistant` e `IChatClient`.
- **Modelo:** `gemini-3.5-flash-lite`, configurable con `AI__MODEL` y nunca fijo en el código. Medido en S-05: 2–4 s con una llamada a tool, ~1 s sin tool, cita bien los números de la tool y responde "no tengo ese dato" cuando corresponde. `gemini-2.5-flash` ya no está disponible para claves nuevas.
- **Descartado:** el endpoint compatible con OpenAI (`/v1beta/openai/`) con `Microsoft.Extensions.AI.OpenAI`. Con los modelos Gemini 3, la segunda vuelta del tool calling falla con `400` *"Function call is missing a thought_signature"*, porque el SDK de OpenAI para .NET descarta esa firma.
- **Trazabilidad (RF-14 CA4):** "basado en: …" se arma con las tools que **realmente se ejecutaron**. En S-05 el modelo llegó a pedir una tool que no existía.
- **Configuración:** `AI__PROVIDER=Gemini`, `AI__APIKEY`, `AI__MODEL`. `AI__ENDPOINT` no se usa: queda reservado para el perfil local `ollama` del plan de evolución.

---

## 11. Estrategia de testing (TDD)

| Nivel | Qué cubre | Herramientas |
|---|---|---|
| Domain (unit) | Todos los servicios de §6.4 y las reglas de §6.5. Casos borde: remakes, sin rival de línea, sin timeline, muestras chicas, empates en prioridad. | xUnit, FluentAssertions, builders de partidas |
| Application (unit) | Handlers con puertos falsos: registrar cuenta (nueva/existente/no existe), StartSync (409), ProcessSyncJob (reanudación, 429, 403), reportes, Ask (sin proveedor → 503, límite de tools). Validadores. | xUnit, NSubstitute |
| Arquitectura | Reglas de dependencia entre capas; controllers sin `DbContext`. | NetArchTest |
| Integración (flujo crítico) | `POST /accounts` → `POST /sync` → worker procesa contra Riot simulado (WireMock con fixtures reales anonimizadas) → `GET /summary` y `GET /roles/{role}/report` devuelven datos coherentes. | WebApplicationFactory, Testcontainers.PostgreSql, WireMock.Net |

Fixtures: 20–30 partidas reales (JSON de Match y Timeline) en `tests/fixtures/`, con PUUIDs y Riot IDs reemplazados. Builders (`MatchBuilder`, `ParticipantBuilder`) para casos sintéticos.

Ciclo: **rojo → verde → refactor** en cada servicio de dominio. Los commits muestran el test antes que la implementación cuando sea posible (evidencia de proceso).

---

## 12. Spikes del día 1 (riesgos a validar primero)

| ID | Pregunta | Cómo | Si sale mal |
|---|---|---|---|
| S-01 | ¿Match-V5 expone el orden de pick de cada participante? | Descargar 3 partidas de la cuenta y revisar el JSON (`teams[].bans[].pickTurn` existe para bans; buscar equivalente para picks). | RF-11 queda con CA2 como versión final (campeones "seguros" vs. dependientes del matchup). |
| S-02 | ¿Qué campos de `challenges` vienen en todas las partidas? ¿Hay timeline para todo el año? | Script de exploración sobre 50 partidas: % de presencia de cada campo. | Usar fallbacks de §6.3. |
| S-03 | ¿`teamPosition` es confiable en Flex? | Contar vacíos/inconsistencias. | Fallback a `individualPosition`; si ambos fallan, partida "no clasificable". |
| S-04 | Tiempo real de ingesta con la clave disponible. | Medir 100 partidas + timelines. | Reducir ventana a 180 días para la demo en vivo; el seed cubre el año. |
| S-05 | Proveedor de IA con tool calling funcionando en .NET 10 vía `Microsoft.Extensions.AI`. | Hola-mundo con 1 tool. | Cambiar de proveedor (la abstracción lo permite). |

---

## 13. Plan de trabajo (Scrum, 2 sprints de 1 semana)

Backlog en GitHub Issues con labels `rf-xx`, `adr`, `test`, `docs`, `spike`. Un milestone por hito. Commit etiquetado + issue cerrado al cierre de cada tramo.

| Tramo | Objetivo | Entregable de control |
|---|---|---|
| Días 1–2 | Problema y arquitectura | `docs/PROBLEMA.md`; solución con 4 proyectos + tests; CI verde; ADR-001; spikes S-01 a S-05; pedido de clave personal de Riot. Tag `v0.1-arquitectura`. |
| Días 3–7 | Vertical slice core | RF-01, RF-02, RF-03, RF-06, RF-07, RF-08, RF-12 de punta a punta (Controller → Command/Query → Repository → BD) con tests de Domain y Application; endpoints en Swagger; seed de demo inicial. Tag `v0.2-slice`. |
| Días 8–9 | Tecnología no estándar + feature sorpresa | RF-14 (preguntas con IA) y RF-13 (puntos de quiebre); RF-09, RF-10, RF-11 si hay tiempo; ADRs restantes. **Congelamiento de alcance al final del día 9.** Tag `v0.3-feature-freeze`. |
| Días 10–11 | Hardening y entregables | `OWASP-CHECKLIST.md` aplicado; Docker Compose de punta a punta; README final; test de integración del flujo crítico; video pitch; `PLAN-EVOLUCION.md`; X-Factor. Tag `v1.0-rc`. |
| Día 12 | Cierre y envío | Mail al docente (§15). Tag `v1.0`. |
| Días 13–14 | Ensayo y defensa | Ensayo sobre la versión enviada. |

**Orden de sacrificio** (de la consigna): X-Factor simplificado → test de integración → pulido de interfaz. Dentro de los RF, se sacrifican en este orden: RF-11 → RF-10 → RF-09 → RF-05. **Nunca** se sacrifican: arquitectura, tests unitarios de Application, RF marcados [core], demo funcional.

### Reparto sugerido (3 integrantes, propiedad colectiva y pair programming rotativo)
- **A – Ingesta e infraestructura:** Riot gateway, rate limiter, worker, persistencia, seed, Docker Compose.
- **B – Motor de contexto:** Domain completo (servicios de §6.4), InsightEngine y plantillas.
- **C – API, IA y cliente:** controllers, contrato HTTP, ProblemDetails/localización, AskAssistant, SPA.
Rotación de pares al menos una vez por sprint; todo PR revisado por otro integrante.

---

## 14. Definition of Done (por historia)
- Tests escritos primero y en verde; cobertura de los caminos felices y de error del caso de uso.
- Respeta las reglas de dependencia (test de arquitectura verde).
- Endpoint documentado en OpenAPI con ejemplos y respuestas de error.
- Errores como ProblemDetails localizados.
- Logs estructurados en los puntos de integración.
- CI verde; PR revisado; issue cerrado con referencia al commit.

---

## 15. Entregables de la consigna (checklist)

| # | Entregable | Ubicación |
|---|---|---|
| 1 | Video pitch 2–3 min (problema, solución, demo) | Link en README |
| 2 | Demo funcional real | `docker compose up` + datos de la cuenta de demo |
| 3 | README con setup Docker Compose, diagrama Mermaid de capas, ≥ 3 ADRs | `README.md`, `docs/adr/` |
| 4 | Plan de evolución (1 página) | `docs/PLAN-EVOLUCION.md` |
| 5 | Defensa con demo en vivo | — |
| X | X-Factor: **comparación técnica contra Mobalytics / OP.GG / U.GG** (tabla de trade-offs) — encaja con la tesis del proyecto | `docs/XFACTOR.md` |

Mail: asunto `[TPF T123-41] Apellidos - League of Knowledge`, con link al repo (acceso de lectura al docente), link al video, integrantes y ubicación de README, ADRs, plan de evolución y X-Factor. Enviar como máximo 2 días antes de la mesa.

---

## 16. Índice de ADRs
| ADR | Decisión |
|---|---|
| 001 | Clean Architecture + CQRS con MediatR |
| 002 | Contrato HTTP: OpenAPI 3.1, ProblemDetails, versionado y localización |
| 003 | Prácticas XP: TDD, CI con GitHub Actions, pair programming, propiedad colectiva |
| 004 | **Tecnología no estándar:** integración con LLM vía `Microsoft.Extensions.AI` con tool calling |
| 005 | Ingesta en segundo plano con `BackgroundService` + `Channel<T>` (no Hangfire) |
| 006 | El rival de línea como vara de comparación (no benchmarks externos) |
| 007 | Victorias netas como proxy de progreso (no LP/MMR) |
| 008 | PostgreSQL con payload crudo en `jsonb` + tablas derivadas |
| 009 | Cliente SPA liviano (no Blazor WebAssembly) |
