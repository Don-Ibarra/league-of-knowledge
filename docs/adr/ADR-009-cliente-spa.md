# ADR-009 · Cliente SPA liviano (no Blazor WebAssembly)

- **Estado:** Aceptado
- **Fecha:** Día 1 (2026-12-05)
- **Revisión:** 2026-12-06 (`v1.0-rc`): implementación final del cliente en `client/`.
- **Relación con la cursada y la consigna:** Flujo Cliente → API → BD exigido por la consigna; WebAssembly figura en la lista de tecnologías no estándar.

## Contexto
La consigna exige un flujo Cliente → API → BD, pero el foco de evaluación es el backend. El cliente tiene que mostrar gráficos (curva de victorias netas), tablas y un chat.

## Decisión
SPA con **React + Vite + TypeScript** y **Recharts**, servida por nginx en el compose, que consume solo `/api/v1`.

### Implementación final (`v1.0-rc`, carpeta `client/`)
- **Versiones:** React 19.3, Vite 8.4, TypeScript 7.0 con `strict` y `noUncheckedIndexedAccess`, Recharts 3.11. Sin router ni librería de estado: cuatro pantallas en pestañas accesibles (Cuentas y sincronización, Resumen, Detalle por rol, Preguntas).
- **Contrato:** tipos escritos a mano en `src/api/types.ts`, alineados con los DTOs de Application y verificados contra las respuestas reales. Se descartó generarlos desde el OpenAPI para no sumar una herramienta más al build. Un único `fetch` tipado (`src/api/client.ts`) convierte toda respuesta de error en un `ApiError` con su ProblemDetails (RFC 9457).
- **Origen único:** en desarrollo el proxy de Vite reenvía `/api` a `http://localhost:5080`; en el compose, nginx reenvía `/api` a `http://api:8080`. No hace falta CORS.
- **Seguridad:** la `X-Admin-Key` vive solo en memoria de la pestaña; `localStorage` guarda únicamente id y Riot ID de las cuentas abiertas, porque la API no lista cuentas. nginx agrega CSP y headers de seguridad.
- **UX y accesibilidad (RF-16):** cada número muestra su N, cada insight tiene evidencia expandible, cada gráfico tiene su tabla alternativa, pestañas con teclado (patrón WAI-ARIA), foco visible y contraste AA.
- **Peso:** Recharts se carga diferido al abrir la curva; el bundle inicial pesa ~79 kB comprimido.

## Por qué no Blazor WebAssembly
WebAssembly figura en la lista de tecnologías no estándar de la consigna. Usarlo sumaría una **segunda** tecnología no estándar, y la consigna pide exactamente una (ADR-004).

## Alternativas
- Razor Pages / MVC server-side: un solo stack, pero mezcla la presentación web con la API y complica la separación.
- Cualquier otro framework SPA conocido por el equipo es válido; lo importante es que sea liviano y consuma solo la API pública.

## Consecuencias
- (+) Cliente desacoplado; la API se valida como producto independiente.
- (−) Segundo toolchain (Node) en CI y en el compose.
- (−) Los tipos del cliente se mantienen a mano: si cambia un DTO, `types.ts` cambia en el mismo commit.
