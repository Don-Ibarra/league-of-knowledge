# X-Factor: comparación técnica con OP.GG, U.GG y Mobalytics

Comparación de enfoque y arquitectura, no de calidad general. OP.GG, U.GG y Mobalytics son productos públicos, con años
de datos acumulados, que resuelven muchas cosas que League of Knowledge no intenta resolver. La pregunta es acotada: para
un jugador multirol que quiere saber qué mejorar, ¿qué decisiones técnicas cambian la respuesta que recibe?

**Método.** Las otras plataformas se describen por su funcionalidad pública visible (perfiles, estadísticas por campeón,
gráficos de LP, índices de rendimiento), tal como se relevó para `docs/PROBLEMA.md`. No se conoce su implementación
interna, y sus funciones cambian seguido. De League of Knowledge se citan el código y los tests del repositorio.

## Tabla comparativa de arquitectura y trade-offs

| Dimensión | OP.GG / U.GG | Mobalytics (GPI) | League of Knowledge | Trade-off |
|---|---|---|---|---|
| **Unidad de análisis** | Perfil de cuenta con estadísticas agregadas, filtrable por cola y por campeón. | Índice de rendimiento por áreas (lucha, farmeo, visión, etc.) sobre el perfil del jugador. | **Segmento**: rol, clase de campeón, rol principal o secundario, cola y período (`Segmenter`, RF-07). Cada conclusión nombra su segmento. | Más granularidad deja menos partidas por segmento. Por eso cada número lleva su N y hay umbrales de muestra (§6.6: 15 por rol, 10 por campeón). |
| **Vara de comparación** | Números absolutos del jugador, y rankings o promedios globales por campeón. | Promedio de jugadores de una liga o rango objetivo. | **Rival de línea de cada partida**: mismo rol, partida, elo y parche (`LaneOpponentResolver`, ADR-006). Se mide como `LaneDiff` por métrica. | No requiere datos de terceros ni llamadas extra a Riot, y la vara está siempre al día. A cambio, el rival varía de partida en partida (ruido), y las partidas sin rival único quedan fuera de la comparación de línea. |
| **Incertidumbre** | Winrate y KDA como valores puntuales. | Puntajes por área. | Winrate con **intervalo de Wilson al 95 %**; factores de victoria con **d de Cohen** (RF-09); una conclusión solo se emite si el intervalo no cruza 50 % o el efecto es relevante. | Menos conclusiones, pero defendibles. Con pocas partidas el sistema dice "muestra insuficiente" en lugar de opinar. |
| **Recomendación sobre la estrategia** | No recomienda: muestra datos. | Señala áreas débiles respecto del promedio. | **Regla R1**: nunca sugiere abandonar un rol, clase o campeón con victorias netas positivas. Es una invariante del dominio: `Insight` la rechaza en su constructor, y la cubren tests como `R1_nunca_sugiere_abandonar_un_segmento_con_victorias_netas_positivas`. | Puede no señalar algo que un coach humano sí diría. Se prioriza no destruir una estrategia multirol que funciona. |
| **Explicación** | Tablas y gráficos; la interpretación queda a cargo del jugador. | Textos y consejos por área. | **Motor determinístico** con plantillas en español (RF-12) y un **LLM acotado por tool calling** (ADR-004): 7 herramientas de solo lectura, como máximo 5 llamadas y "basado en" con las herramientas ejecutadas. El LLM nunca es fuente de números (RNF-10). | Las respuestas del chat son más lentas (segundos) y dependen de un proveedor externo. A cambio, cada cifra es trazable a una query testeada. |
| **Progreso en el tiempo** | Gráfico de LP construido con snapshots propios acumulados. | Evolución de sus puntajes. | **Victorias netas** acumuladas por partida o semana (ADR-007) y **puntos de quiebre** de tendencia con lo que cambió alrededor (RF-13). | Cubre todo el historial desde el primer día, pero no son LP: las ganancias y pérdidas asimétricas no se ven. |
| **Escala y datos** | Ingesta masiva de millones de partidas; estadísticas globales por campeón y parche. | Ingesta masiva; promedios por liga. | Una cuenta, con clave personal de Riot (100 pedidos cada 2 min). Payload crudo en `jsonb` y tablas derivadas (ADR-008). | Sin infraestructura de datos masiva, pero la sincronización inicial de un año lleva unos 25 minutos (spike S-04). Agregar una métrica nueva implica reprocesar `jsonb`, no volver a descargar. |
| **Privacidad de terceros** | Perfiles públicos de cualquier jugador. | Perfiles públicos. | Solo se analiza la cuenta registrada. De los demás participantes se guarda el SHA-256 del PUUID, sin Riot IDs (RNF-09). El asistente no habla de otros jugadores. | No permite buscar a cualquier jugador ni ver rivales: limita los usos de *scouting*. |

## Dónde gana League of Knowledge

- **Jugadores multirol.** Separar por rol, y medir cada rol contra quien estaba enfrente, evita el número que "existe pero
  no significa nada" (`docs/PROBLEMA.md`). La pregunta pasa de "¿cuánto KP tenés?" a "¿qué hacés bien en jungla y qué te
  falta en soporte?".
- **Conclusiones verificables.** Cada insight trae su segmento, su N, el intervalo o el tamaño de efecto y su evidencia
  expandible en el cliente. El mismo motor alimenta las plantillas y las herramientas del LLM.
- **IA sin números inventados.** El patrón de tool calling con herramientas de solo lectura y la trazabilidad de "basado en"
  responden preguntas abiertas sin ceder la precisión. Lo cubren tests de integración con un cliente de chat guionado.

## Dónde pierde League of Knowledge

- **No puede reconstruir LP ni MMR pasados.** La API de Riot solo da el rango actual, y el MMR no es público. Las
  plataformas que muestran historial de LP lo armaron guardando snapshots durante años. League of Knowledge empieza a
  guardar `RankSnapshot` desde la primera sincronización: el historial real de LP recién existe hacia adelante (ADR-007,
  `docs/PLAN-EVOLUCION.md`).
- **No tiene percentiles globales.** Sin ingesta masiva no puede decir "estás en el top X % del servidor" ni comparar contra
  todos los jugadores de un campeón o una liga. Solo compara contra los rivales de línea de las partidas propias.
- **Alcance acotado a ranked y a 365 días.** Solo Solo/Duo y Flex de Grieta del Invocador, en el último año. No cubre
  ARAM, normales, otros modos ni temporadas anteriores.
- **Una cuenta por instancia, sin búsqueda pública.** Con clave personal no se puede ofrecer como servicio abierto. La
  primera sincronización tarda minutos, no segundos.
- **Sin builds, tier lists ni partida en vivo.** Es otra pregunta de producto: League of Knowledge solo hace análisis
  post-partida (RNF-09).
- **Muestras chicas.** Un jugador con pocas partidas por segmento recibe muchos "muestra insuficiente". Un índice
  agregado siempre da un número, aunque sea poco informativo.
- **Sin análisis espacial.** No detecta split push ni rotaciones: usa estadísticas a los 10 y 15 minutos, no posiciones.

## Conclusión

League of Knowledge no reemplaza a OP.GG, U.GG ni Mobalytics: responde una pregunta que ellos no priorizan. Cambia
alcance (una cuenta, ranked, un año) por profundidad contextual (segmentos, rival directo, incertidumbre explícita, R1)
y por una IA que explica sin inventar. Los puntos débiles (LP histórico, percentiles globales, escala) dependen de datos
acumulados o de una clave de producción, y están planificados en `docs/PLAN-EVOLUCION.md`.
