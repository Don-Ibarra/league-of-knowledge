# Plan de evolución (borrador — completar al cierre)

## Qué se recortó por el plazo
- Historial real de LP por partida (hoy: victorias netas + snapshots desde la primera sincronización).
- Benchmarks contra especialistas de alto elo por campeón.
- Análisis de duos y sinergia con compañeros recurrentes.
- Análisis espacial de timeline (detección de split push, rotaciones, presencia en objetivos).
- Multiusuario con login (Riot Sign-On requiere clave de producción).
- _(agregar lo que se recorte durante el desarrollo)_

## Con tres meses más y un equipo de cinco
| Mes | Objetivo | Detalle |
|---|---|---|
| 1 | Producto público | Clave de producción de Riot, Riot Sign-On, multiusuario, broker real para la ingesta (reemplaza `ISyncQueue`), despliegue en la nube. |
| 2 | Profundidad de análisis | Timeline espacial (split push, rotaciones), duos, benchmarks opcionales de especialistas, historial de LP a partir de snapshots acumulados. |
| 3 | Producto y negocio | Seguimiento de objetivos ("mejorar visión en soporte" con progreso semana a semana), notificaciones post-sesión, modo coach para equipos de Flex, métricas de uso. |

## Roles sugeridos para un equipo de cinco
Backend/ingesta · Motor de análisis/datos · Frontend · IA/producto · DevOps/QA.
