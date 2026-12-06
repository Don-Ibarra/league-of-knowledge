# ADR-002 · Contrato HTTP: OpenAPI 3.1, ProblemDetails, versionado y localización

- **Estado:** Aceptado
- **Fecha:** Día 1 (2026-12-05)
- **Revisión:** 2026-12-06 (`v1.0-rc`): sin cambios en la decisión.
- **Relación con la cursada y la consigna:** Usabilidad y accesibilidad (MEELS, 508) → calidad del contrato HTTP; API First / REST / JSON.

## Contexto
La API la consumen el cliente web y el asistente de IA (vía herramientas). Un contrato ambiguo produce errores difíciles de diagnosticar y una mala experiencia. Los usuarios son hispanohablantes.

## Decisión
- **Contract-first:** los endpoints y DTOs se definen en la spec (§9) antes de implementarlos; el documento OpenAPI 3.1 se genera con `Microsoft.AspNetCore.OpenApi` y se publica con Swagger UI.
- **Errores:** `application/problem+json` (RFC 9457) en todos los casos, con `traceId` y `errors` para validación. Manejo global de excepciones que mapea excepciones de dominio/aplicación a códigos HTTP.
- **Versionado** por URL: `/api/v1`.
- **Localización:** `Accept-Language` con `es-AR` por defecto y `en` como alternativa, para títulos y detalles de ProblemDetails y mensajes de validación.
- **Operaciones largas:** la sincronización responde `202 Accepted` + `Location` al recurso de estado (patrón de operación asíncrona), nunca bloquea el request.
- Fechas en ISO 8601 con offset; enums como strings.

## Alternativas consideradas
- Errores con formato propio: no estándar, el cliente tendría que conocerlo. Descartado.
- Versionado por header: menos visible para la demo y Swagger. Descartado.

## Consecuencias
- (+) El cliente y los tests tratan todos los errores de la misma forma.
- (+) Swagger sirve como documentación viva para la defensa.
- (−) Hay que mantener archivos de recursos en dos idiomas.
