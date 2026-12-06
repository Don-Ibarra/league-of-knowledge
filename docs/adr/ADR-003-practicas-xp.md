# ADR-003 · Prácticas XP: TDD, CI, pair programming y propiedad colectiva

- **Estado:** Aceptado
- **Fecha:** Día 1 (2026-12-05)
- **Revisión:** 2026-12-06 (`v1.0-rc`): sin cambios en la decisión; CI y flujo de integración descriptos como quedaron.
- **Relación con la cursada y la consigna:** Extreme Programming; Scrum / Manifiesto Ágil.

## Contexto
El motor de análisis tiene muchas reglas sutiles (remakes, partidas sin rival de línea, muestras chicas, "no recomendar abandonar lo que funciona"). Un error ahí genera devoluciones incorrectas que el usuario no puede detectar. Además, tres personas trabajan en paralelo durante dos semanas.

## Decisión
- **TDD** (rojo → verde → refactor) para todo Domain y los handlers de Application. Cada regla de negocio de la spec tiene al menos un test con nombre en lenguaje de dominio (ej. `R1_nunca_sugiere_abandonar_un_segmento_con_victorias_netas_positivas`).
- **Fixtures reales:** partidas descargadas de Riot, anonimizadas, como datos de prueba; builders para casos sintéticos.
- **CI con GitHub Actions** en cada push y PR a `main`: build con warnings como errores en Domain y Application, tests con cobertura, build del cliente y `docker compose build`.
- **Integración continua sobre `main`:** commits chicos y atómicos, cada uno verificado localmente (build y tests en verde) antes del push, con el issue referenciado en el mensaje. La rama no tiene protección configurada en GitHub: la disciplina de CI verde es del equipo.
- **Pair programming** rotativo, al menos una rotación por sprint; las partes más críticas (InsightEngine, rate limiter) se hacen en par.
- **Propiedad colectiva:** cualquiera puede modificar cualquier parte; ningún módulo tiene "dueño exclusivo".
- **Scrum liviano:** dos sprints de una semana, backlog en GitHub Issues, milestones por hito, tag + issue cerrado al final de cada tramo.

## Consecuencias
- (+) Las reglas de la devolución quedan documentadas como tests ejecutables.
- (+) El historial de commits y de CI evidencia el proceso (también se evalúa).
- (−) Más tiempo al inicio. Se compensa con menos regresiones al integrar.
