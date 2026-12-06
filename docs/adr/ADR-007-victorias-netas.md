# ADR-007 · Victorias netas como proxy de progreso (no LP ni MMR)

- **Estado:** Aceptado
- **Fecha:** Día 1 (2026-12-05)
- **Revisión:** 2026-12-06 (`v1.0-rc`): sin cambios en la decisión.
- **Relación con la cursada y la consigna:** Aplicación real: el progreso se mide con datos que la API de Riot entrega de verdad, sin estimaciones.

## Contexto
El usuario quiere entender por qué sube o baja. La API de Riot **no** entrega LP ganados/perdidos por partida ni rango histórico: League-V4 solo devuelve el rango y los LP actuales. El MMR no es público. Los sitios que muestran historial de LP lo construyeron guardando snapshots durante años.

## Decisión
Se usa la **curva de victorias netas** (victorias − derrotas acumuladas) como proxy de progreso, desagregable por rol, cola y período, y anclada al rango actual. Mientras un jugador gana más de lo que pierde, su progreso en LP es en general positivo; lo relevante para la devolución es **en qué contexto** gana más de lo que pierde.

Adicionalmente, cada sincronización guarda un `RankSnapshot` (rango y LP actuales) para habilitar en el futuro un historial real de LP.

## Alternativas consideradas
- Snapshots de LP solo a partir de ahora: datos reales, pero para la defensa habría pocos días de historia. Se guarda como dato complementario.
- Estimar MMR: sin datos oficiales, cualquier estimación sería especulativa. Descartado.

## Consecuencias
- (+) Cubre el año completo desde el primer día; cálculo trivialmente verificable.
- (−) No captura diferencias de LP por partida (ganancias/pérdidas asimétricas). Se comunica en la interfaz como "progreso en victorias netas", nunca como LP.
