# ADR-006 · El rival de línea como vara de comparación

- **Estado:** Aceptado
- **Fecha:** Día 1 (2026-12-05)
- **Revisión:** 2026-12-06 (`v1.0-rc`): sin cambios en la decisión.
- **Relación con la cursada y la consigna:** Aplicación real: la referencia de comparación tiene que tener sentido para el jugador y salir de datos que la API de Riot entrega.

## Contexto
Para decir que algo está "bien" o "mal" hace falta una referencia. Las herramientas existentes comparan contra el promedio de una liga, mezclando roles. Una alternativa evaluada fue comparar contra jugadores especialistas de alto elo de cada campeón.

## Decisión
La referencia principal es **el rival de línea de cada partida**: mismo rol, misma partida, mismo elo, mismo parche y mismo contexto de juego. Como referencia secundaria se usa el promedio de los demás participantes del mismo rol en las partidas del jugador.

## Alternativas consideradas
| Alternativa | Trade-off |
|---|---|
| Promedio por liga (como Mobalytics) | Requiere datos masivos y mezcla contextos. |
| Benchmarks de especialistas de alto elo | Muy interesante, pero responde "cómo juego X campeón vs. los mejores", no "cómo juego mi cuenta"; requiere miles de llamadas extra a Riot y se desactualiza con cada parche. Pasa al plan de evolución. |
| **Rival de línea** | Comparación justa, sin llamadas extra (los datos vienen en cada partida), siempre del mismo parche y elo. |

## Consecuencias
- (+) Cero costo adicional de API; vara siempre actualizada.
- (+) Explicable en una frase: "te comparamos con quien tenías enfrente".
- (−) El rival varía partida a partida (ruido); se mitiga agregando por segmento y mostrando N.
- (−) Partidas sin rival de línea único (roles intercambiados) quedan fuera de la comparación de línea.
