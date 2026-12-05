# ADR-009 · Cliente SPA liviano (no Blazor WebAssembly)

- **Estado:** Aceptado (React + Vite + TypeScript, confirmado por el equipo)
- **Fecha:** Día 1 (2026-12-05)

## Contexto
La consigna exige un flujo Cliente → API → BD, pero el foco de evaluación es el backend. El cliente tiene que mostrar gráficos (curva de victorias netas), tablas y un chat.

## Decisión
SPA con **React + Vite + TypeScript** y una librería de gráficos (ej. Recharts), servida por nginx en el compose, consumiendo la API con un cliente generado o tipado a partir del OpenAPI.

## Por qué no Blazor WebAssembly
WebAssembly figura en la lista de tecnologías no estándar de la consigna. Usarlo sumaría una **segunda** tecnología no estándar, y la consigna pide exactamente una (ADR-004).

## Alternativas
- Razor Pages / MVC server-side: un solo stack, pero mezcla la presentación web con la API y complica la separación.
- Cualquier otro framework SPA conocido por el equipo es válido; lo importante es que sea liviano y consuma solo la API pública.

## Consecuencias
- (+) Cliente desacoplado; la API se valida como producto independiente.
- (−) Segundo toolchain (Node) en CI y en el compose.
