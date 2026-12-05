# Spikes del día 1 (S-01 a S-05)

- **Fecha:** Día 1 (2026-12-05)
- **Cuenta de prueba:** `DON IBARRA#TAXI` (LA2, ruteo `americas`), con clave personal de desarrollo de Riot.
- **Código:** scripts descartables fuera del repo (Python para Riot y una consola .NET 10 para S-05). En `src/` no quedó nada.
- **Datos:** 100 partidas ranked repartidas a lo largo de los últimos 365 días (Match-V5 + Timeline-V5). Hay 8 anonimizadas en `tests/fixtures/`.

> **Nota sobre el Riot ID:** `Don-Ibarra#TAXI` (con guion) devuelve `404` en Account-V1. El Riot ID real es `DON IBARRA#TAXI`, con espacio. Account-V1 resuelve sin importar mayúsculas y aceptó `Don Ibarra`, `DonIbarra` y el tag `taxi`, pero no el guion. RF-01 debe aceptar espacios en `gameName` y codificarlos en la URL.

> **Nota sobre el cliente HTTP:** Riot está detrás de Cloudflare, que rechaza con `403` (*error code: 1010*) los pedidos con el `User-Agent` por defecto de algunas librerías, aunque la clave sea válida. `RiotGateway` tiene que mandar un `User-Agent` propio. Ese `403` **no** es "clave vencida" y no tiene que marcar el job como `Failed` con ese motivo: hay que distinguirlo por el cuerpo de la respuesta.

## Contexto de la muestra

| Dato | Valor |
|---|---|
| Partidas ranked en los últimos 365 días | **481**: 36 de Solo/Duo (420) y 445 de Flex (440) |
| Muestra analizada | 100: 94 Flex y 6 Solo/Duo, proporcional a la cuenta, del 2025-12-07 al 2026-12-05 |
| Parches en la muestra | 15.24 a 16.23 (20 parches) |
| Remakes | **7 de 100 (7 %)**: todos con `gameEndedInEarlySurrender = true` y entre 69 y 162 s |
| Meses sin partidas | 2026-06 |

---

## S-01 · ¿Match-V5 expone el orden de pick? (#3)

**Resultado: no.** Se revisó la estructura completa de 3 partidas (`LA2_1551948729`, `LA2_1552091081`, `LA2_1552739146`):
- `info.participants[]` tiene 145 claves y ninguna tiene que ver con el pick (se buscaron `pick`, `order`, `turn`, `draft` y `select`).
- `info.teams[]` solo tiene `bans`, `feats`, `objectives`, `teamId` y `win`.
- `teams[].bans[]` sí trae `pickTurn`, pero es el **turno de ban** (`{ "championId": 902, "pickTurn": 1 }`), no el de selección.
- `info` no tiene datos de la fase de selección. El `participantId` (1 a 10) sigue el orden del lobby, no el del pick.

**Impacto:** RF-11 se queda con **CA2 como versión final**: campeones "seguros para elegir temprano" frente a los que dependen del matchup, agrupando por clase del rival. No se implementa "pickeás primero con X". Con esto se cierra la condición de RF-11 CA3.

---

## S-02 · Campos de `challenges` y disponibilidad de timelines (#4)

Sobre las 93 partidas válidas (sin remakes), es decir 930 participantes:

| Campo | Cuenta analizada | Todos los participantes |
|---|---|---|
| Objeto `challenges` presente | 93/93 | 930/930 (100 %) |
| `challenges.killParticipation` | 93/93 (100 %) | 930/930 (100 %) |
| `challenges.teamDamagePercentage` | 93/93 (100 %) | 930/930 (100 %) |
| `challenges.soloKills` | 100 % | 100 % |
| `challenges.turretPlatesTaken` | 100 % | 100 % |
| `challenges.controlWardsPlaced` | 100 % | 100 % |
| `challenges.visionScorePerMinute`, `damagePerMinute`, `laneMinionsFirst10Minutes` | 100 % | 100 % |

Todos los campos base de §6.3 también están en el 100 % de los participantes: `visionScore`, `neutralMinionsKilled`, `totalMinionsKilled`, `damageDealtToObjectives`, `damageDealtToBuildings`, `wardsKilled`, `timeCCingOthers`, `dragonKills`, `baronKills`, `totalDamageDealtToChampions`, `goldEarned`, `assists` y `deaths`.

**Timelines:**

| Dato | Valor |
|---|---|
| Timeline-V5 disponible | **100/100 (100 %)**, sin ningún `404`, incluida la partida más vieja (2025-12-07, día 364 de la ventana) |
| Por mes | 2025-12: 12/12 · 2026-01: 9/9 · 02: 14/14 · 03: 14/14 · 04: 10/10 · 05: 3/3 · 07: 3/3 · 08: 12/12 · 09: 5/5 · 10: 5/5 · 11: 11/11 · 12: 2/2 |
| Frame del minuto 15 en partidas de 16 min o más | 93/93 (100 %) |
| `frameInterval` | 60 000 ms (un frame por minuto: el minuto N es `frames[N]`) |
| Campos de `participantFrames` | `totalGold`, `currentGold`, `minionsKilled`, `jungleMinionsKilled`, `xp`, `level`, `position`, `championStats`, `damageStats`, `goldPerSecond`, `timeEnemySpentControlled` |

**Impacto:**
- No hacen falta los fallbacks de §6.3 para `killParticipation` ni `teamDamagePercentage`. Se mantienen en el mapeo por defensa (si `challenges` falta, se calcula con los campos base) y se cubren con un test.
- `Gold@10/15`, `Cs@10/15` (`minionsKilled + jungleMinionsKilled`) y `Xp@10/15` salen directamente de `frames[10]` y `frames[15]`.
- El caso `HasTimeline = false` sigue siendo necesario (RF-02 CA3) aunque no apareció en la muestra. Se testea con builders.
- **Tamaño:** una timeline pesa entre ~0,5 y 1,5 MB (790 KB de promedio; la de un remake, ~60 KB); una partida, unos 80 KB. Una cuenta de 481 partidas ocupa ~420 MB en `raw_match_payloads`, dentro de lo previsto en ADR-008 ("cientos de MB").

---

## S-03 · ¿`teamPosition` es confiable en Flex? (#5)

Sobre las 88 partidas de Flex válidas (880 participantes):

| Chequeo | Flex | Solo/Duo (referencia, 5 partidas) |
|---|---|---|
| `teamPosition` vacío o inválido | **0/880 (0 %)** | 0/50 |
| `individualPosition` distinto de `teamPosition` | **0/880 (0 %)** | 0/50 |
| Cuenta analizada: `teamPosition` vacío | 0/88 | 0/5 |
| Partidas con rival de línea único para la cuenta | **88/88 (100 %)** | 5/5 |
| Partidas con las 5 posiciones distintas en ambos equipos | 88/88 (100 %) | 5/5 |

Roles de la cuenta en Flex: JUNGLE 38, BOTTOM 21, MIDDLE 16, UTILITY 8, TOP 5. Es justo el perfil multirol que motiva el producto.

**Hallazgo:** los `teamPosition` vacíos aparecen **solo en los remakes** (4 de los 7 tienen algún participante vacío). Como los remakes se excluyen antes (RF-07 CA4), en las partidas válidas nunca se dio el caso "no clasificable".

**Impacto:** `LaneOpponentResolver` usa `teamPosition` como fuente principal, tal como dice la spec. Se mantiene el fallback a `individualPosition` y la categoría "no clasificable" (RF-07 CA3) por defensa, porque es una sola cuenta y hay que poder explicar el caso en la defensa. Además, **el filtro de remakes se aplica antes que la clasificación por rol**, así los remakes no inflan el contador de "no clasificables".

---

## S-04 · Tiempo real de ingesta (#6)

Descarga de **100 partidas + 100 timelines (200 requests)** con un limitador propio de dos ventanas, con margen: 19/1 s y 95/120 s, frente a los 20/1 s y 100/120 s de la clave.

| Métrica | Valor |
|---|---|
| Tiempo total | **249,8 s (4 min 10 s)** |
| Tiempo frenado por el limitador | 115,7 s |
| Respuestas `429` | **0** |
| Requests por segundo efectivos | 0,8 |
| Segundos por partida (match + timeline) | 2,5 |
| Límites que informó Riot | `X-App-Rate-Limit: 100:120,20:1`; `X-Method-Rate-Limit: 2000:10` (Match-V5) |

Las requests se hicieron **en serie**. De los 249,8 s, 115,7 s fueron espera del limitador y los ~134 s restantes, latencia de Riot (**~0,67 s por request**, con timelines de ~800 KB). En una sincronización anual manda la ventana de **100 requests cada 2 minutos**: 969 requests necesitan al menos ~20 min por la ventana, contra ~11 min de latencia. Paralelizar no mejoraría el tiempo total, solo agregaría riesgo de `429`.

**Proyección:**

| Escenario | Requests | Tiempo estimado |
|---|---|---|
| Esta cuenta (481 partidas en el año) | ~969 (2 por partida + paginación de IDs + Account-V1) | **~20 min** |
| Cuenta de ~600 partidas (supuesto de RNF-02) | ~1.208 | **~25 min** |

**Impacto:** se cumple RNF-02 (≤ 30 min). Para la demo en vivo, una sincronización incremental de pocas partidas tarda segundos. La inicial se muestra desde el seed (§10.4) y no hace falta reducir la ventana a 180 días. Margen recomendado para `RiotRateLimiter`: 19/1 s y 95/120 s, con `0` respuestas `429` medidas.

---

## S-05 · Tool calling con Gemini en .NET 10 vía `Microsoft.Extensions.AI` (#7)

Consola .NET 10 con `Microsoft.Extensions.AI` 10.11.1, `ChatClientBuilder().UseFunctionInvocation()` (máximo 5 iteraciones), temperatura 0 y una tool **tipada de solo lectura**: `get_account_summary(queue: Cola)`, con un parámetro enum que devuelve un `record`. La tool devuelve números ficticios y poco redondos (87 partidas, 13 victorias netas), así se nota si el modelo los sacó de la tool o los inventó. Se hicieron dos preguntas: una que se responde con la tool y otra fuera de su alcance ("¿winrate con Brand en soporte?").

| Conector | Modelo | Resultado |
|---|---|---|
| Endpoint OpenAI de Gemini + `Microsoft.Extensions.AI.OpenAI` 10.11.1 | `gemini-2.5-flash` | ❌ `404`: *"no longer available to new users"* |
| Endpoint OpenAI de Gemini + `Microsoft.Extensions.AI.OpenAI` 10.11.1 | `gemini-3.5-flash`, `gemini-3.5-flash-lite`, `gemini-flash-latest` | ❌ La tool se ejecuta, pero la segunda vuelta da `400`: *"Function call is missing a thought_signature"* |
| **`Google.GenAI` 2.3.0 (SDK oficial)** | **`gemini-3.5-flash-lite`** | ✅ Usó la tool correcta y citó los números exactos y el N. Sin datos, dijo "no tengo ese dato". |
| `Google.GenAI` 2.3.0 | `gemini-3.5-flash` | ✅ Correcto, pero lento: 65 s y 17,6 s |

Detalle de `gemini-3.5-flash-lite` con `Google.GenAI` (3 corridas):

| Pregunta | Tools invocadas | Latencia | Tokens (entrada/salida) | Respuesta |
|---|---|---|---|---|
| "¿Cómo me va en flex? …" | `get_account_summary(queue=Flex)` | 2,8 s · 2,1 s · 3,6 s | 433 / 51 (1.ª corrida) | "En la cola de Flex, basándonos en 87 partidas, tenés 13 victorias netas (con 50 victorias y 37 derrotas)." |
| "¿Cuál es mi winrate con Brand en soporte?" | ninguna | 0,9 s · 1,1 s · 0,7 s | 170 / 24 (1.ª corrida) | "No tengo información sobre estadísticas por campeón ni por rol en las herramientas disponibles…" |

**Hallazgos:**
1. **`thought_signature`:** los modelos Gemini 3 exigen que en el turno siguiente vuelva la firma de cada llamada a tool. El SDK de OpenAI para .NET no la conserva, así que el endpoint compatible con OpenAI **no sirve para tool calling** con estos modelos. El adaptador `IChatClient` de `Google.GenAI` sí la maneja.
2. Con el endpoint OpenAI y `gemini-3.5-flash`, el modelo pidió una tool que **no existía** (`get_champion_stats`). El contrato de RF-14 CA4 ("basado en: …") tiene que construirse con las tools que realmente se ejecutaron.
3. La clave de AI Studio (formato `AQ.…`) funciona con el SDK nativo: el header `x-goog-api-key` lo arma el propio SDK.
4. `gemini-2.5-flash` ya no está disponible para claves nuevas. Los nombres de modelo van solo en configuración.

**Decisión** (registrada en ADR-004): Gemini `gemini-3.5-flash-lite` con el paquete `Google.GenAI` 2.3.0 en Infrastructure, sobre `Microsoft.Extensions.AI` 10.11.1. `AI__ENDPOINT` no se usa con este proveedor.

---

## Cambios que surgen para la spec y el backlog

| Origen | Cambio | Dónde se aplica |
|---|---|---|
| S-01 | RF-11 queda sin "orden de pick" (CA2 es la versión final) | Spec RF-11, issue #22 |
| S-03 | El filtro de remakes va antes de clasificar por rol | `Segmenter` / RF-07 |
| S-04 | Limitador con margen 19/1 s y 95/120 s | `RiotRateLimiter` (§10.1) |
| Cliente Riot | `User-Agent` propio; el `403` de Cloudflare (*1010*) no es "clave vencida" | `RiotGateway` (§10.1) |
| RF-01 | `gameName` con espacios, codificado en la URL | `RegisterAccountCommand` y validador |
| S-05 | Paquete `Google.GenAI`; modelo `gemini-3.5-flash-lite` | ADR-004, spec §7.3 (Infrastructure) |
