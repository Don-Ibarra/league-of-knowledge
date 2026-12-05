# Fixtures de partidas reales (anonimizadas)

8 partidas ranked reales de LA2 (Match-V5 + Timeline-V5), descargadas en los spikes del día 1 (ver `docs/spikes.md`). Sirven para tests unitarios de Domain, mapeos de Infrastructure y como respuestas de WireMock en los tests de integración.

## Anonimización
- **PUUIDs** reemplazados por hashes SHA-256 con una sal aleatoria que no se guardó: no se pueden revertir. Siguen teniendo 78 caracteres.
- La **cuenta analizada** tiene siempre el mismo PUUID falso, el de `manifest.json` → `puuidCuentaAnalizada`, para que los tests puedan ubicarla.
- **Riot IDs**: la cuenta analizada es `CuentaDemo#DEMO` y los demás jugadores son `JugadorN#ANON`. `summonerId` e ícono de perfil también se reemplazaron.
- **`matchId` / `gameId`** reemplazados por `LA2_900000000N` / `900000000N`, también en los eventos de la timeline. Con el ID real se podría buscar la partida en sitios públicos y ver los nombres.
- Se verificó que no quede ningún valor real (PUUID, Riot ID, `summonerId`, `matchId` ni `gameId`) en ningún archivo.
- El resto del JSON (estadísticas, `challenges`, frames y eventos) queda **sin tocar**.

## Contenido

| Archivo | Cola | Fecha | Parche | Duración | Rol de la cuenta | Campeón | Resultado | Para qué sirve |
|---|---|---|---|---|---|---|---|---|
| `LA2_9000000001` | Flex | 2025-12-07 | 15.24 | 23 min | MIDDLE | Sylas | Victoria | Partida más vieja de la ventana; parche de la temporada anterior |
| `LA2_9000000002` | Flex | 2026-04-01 | 16.7 | 2 min 31 s | JUNGLE | Skarner | Victoria | **Remake** (`gameEndedInEarlySurrender`), con `teamPosition` vacío en otros participantes |
| `LA2_9000000003` | Flex | 2026-08-28 | 16.17 | 29 min | TOP | Nasus | Victoria | Rol top |
| `LA2_9000000004` | Flex | 2026-11-06 | 16.22 | 26 min | JUNGLE | Dr. Mundo | Victoria | Rol jungla |
| `LA2_9000000005` | Flex | 2026-11-14 | 16.22 | 40 min | UTILITY | Leona | Victoria | Rol soporte; partida larga |
| `LA2_9000000006` | Flex | 2026-11-18 | 16.22 | 23 min | MIDDLE | Hwei | Victoria | Rol mid |
| `LA2_9000000007` | Flex | 2026-11-19 | 16.23 | 34 min | BOTTOM | Smolder | Derrota | Rol ADC; derrota |
| `LA2_9000000008` | Solo/Duo | 2026-12-05 | 16.23 | 26 min | MIDDLE | Akshan | Derrota | Cola Solo/Duo |

`matches/` tiene la respuesta de `GET /lol/match/v5/matches/{matchId}` y `timelines/`, la de `.../timeline`, ambas en JSON compacto. `manifest.json` resume cada partida en formato leíble por máquina.

Faltan casos que no aparecieron en la muestra: una partida sin timeline (404) y una partida con roles intercambiados (sin rival de línea único). Esos casos se cubren con builders sintéticos (`MatchBuilder`).
