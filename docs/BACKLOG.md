# Backlog inicial (para cargar en GitHub Issues)

Formato: historia → RF de la spec → criterio de aceptación resumido. Prioridad: P0 = vertical slice [core], P1 = deseable, P2 = si hay tiempo.

## Sprint 1 (días 1–7)

| # | Historia | RF | Prio | Labels |
|---|---|---|---|---|
| 1 | Como equipo, quiero la solución con Clean Architecture, test de arquitectura y CI corriendo en cada push | — | P0 | `infra`, `adr` |
| 2 | Como equipo, quiero el documento de problema y ADR-001 en el repo | — | P0 | `docs` |
| 3 | Spike S-01: orden de pick en Match-V5 | RF-11 | P0 | `spike` |
| 4 | Spike S-02: presencia de campos `challenges` y timelines | RF-08 | P0 | `spike` |
| 5 | Spike S-03: confiabilidad de `teamPosition` en Flex | RF-07 | P0 | `spike` |
| 6 | Spike S-04: tiempo real de ingesta | RF-02 | P0 | `spike` |
| 7 | Spike S-05: tool calling con `Microsoft.Extensions.AI` | RF-14 | P0 | `spike` |
| 8 | Como jugador, quiero registrar mi cuenta con mi Riot ID para que se analice | RF-01 | P0 | `rf-01` |
| 9 | Como jugador, quiero que se descargue mi historial ranked del último año sin esperar en la pantalla | RF-02 | P0 | `rf-02` |
| 10 | Como jugador, quiero ver el progreso de la descarga | RF-03 | P0 | `rf-03` |
| 11 | Como jugador, quiero un resumen de mi cuenta con victorias netas y distribución de roles | RF-06 | P0 | `rf-06` |
| 12 | Como jugador multirol, quiero ver mis estadísticas separadas por rol y tipo de campeón | RF-07 | P0 | `rf-07` |
| 13 | Como jugador, quiero saber cómo me fue contra mi rival de línea en cada rol | RF-08 | P0 | `rf-08` |
| 14 | Como jugador, quiero una devolución por rol con lo que hago bien y lo que puedo ajustar | RF-12 | P0 | `rf-12` |
| 15 | Como evaluador, quiero levantar el proyecto con datos de demo sin claves | §10.4 | P0 | `infra` |
| 16 | Como jugador, quiero ver mi rango actual | RF-04 | P1 | `rf-04` |
| 17 | Catálogo de campeones desde Data Dragon con overrides de clase | RF-15 | P0 | `rf-15` |

## Sprint 2 (días 8–14)

| # | Historia | RF | Prio | Labels |
|---|---|---|---|---|
| 18 | Como jugador, quiero hacerle preguntas a mi cuenta en lenguaje natural | RF-14 | P0 | `rf-14`, `ia` |
| 19 | Como jugador, quiero saber qué cambió cuando empecé a subir o a bajar | RF-13 | P0 | `rf-13`, `sorpresa` |
| 20 | Como jugador, quiero saber qué separa mis victorias de mis derrotas en cada rol | RF-09 | P1 | `rf-09` |
| 21 | Como jugador, quiero saber qué campeones de mi pool me funcionan en cada rol | RF-10 | P1 | `rf-10` |
| 22 | Como jugador, quiero saber contra qué tipo de campeones rindo mejor o peor | RF-11 | P2 | `rf-11` |
| 23 | Como jugador, quiero sincronizar solo mis partidas nuevas | RF-05 | P2 | `rf-05` |
| 24 | Cliente web: pantallas de registro/progreso, resumen, rol y chat | RF-16 | P0 | `client` |
| 25 | Checklist OWASP API Top 10 aplicado y documentado | RNF-04 | P0 | `security` |
| 26 | Test de integración del flujo crítico | §11 | P1 | `test` |
| 27 | README final con Docker Compose y diagrama Mermaid | — | P0 | `docs` |
| 28 | ADRs 002 a 009 | — | P0 | `adr` |
| 29 | Plan de evolución | — | P0 | `docs` |
| 30 | X-Factor: comparación técnica vs. Mobalytics / OP.GG / U.GG | — | P1 | `docs` |
| 31 | Video pitch 2–3 min | — | P0 | `pitch` |

Feature freeze: fin del día 9. Desde ahí solo bugs, tests, seguridad y documentación.
