# ADR-001 · Clean Architecture con CQRS (MediatR)

- **Estado:** Aceptado
- **Fecha:** Día 1 (2026-12-05)
- **Revisión:** 2026-12-06 (`v1.0-rc`): sin cambios en la decisión; la lista de puertos refleja los nombres finales.
- **Relación con la cursada y la consigna:** MDA / MIDAS (PIM–PSM) → Clean Architecture; MVC + AJAX → CQRS con controllers delgados.

## Contexto
El núcleo de valor de League of Knowledge es un **motor de análisis** (segmentación, comparación con el rival de línea, factores de victoria, reglas de devolución). Ese motor tiene que ser testeable sin red ni base de datos, y debe sobrevivir a cambios en la API de Riot, en el proveedor de IA o en la base de datos. La consigna exige Clean Architecture completa con Domain, Application, Infrastructure, Presentation y Tests.

## Decisión
- Cuatro proyectos de producción (`Domain`, `Application`, `Infrastructure`, `Api`) y proyectos de test por capa.
- **Domain** (equivalente al PIM): entidades, value objects y **servicios de dominio puros** con todo el motor de contexto. Sin dependencias externas.
- **Application:** casos de uso como Commands/Queries de MediatR, validación con FluentValidation en un pipeline behavior y **puertos** (`IRiotGateway`, `IDataDragonClient`, `IMatchRepository`, `IChampionRepository`, `ISyncQueue`, `IReportCache`, `IAskAssistant`, `IClock`, entre otros).
- **Infrastructure** (equivalente al PSM): EF Core/PostgreSQL, cliente de Riot, Data Dragon, worker de ingesta, adaptador de IA.
- **Api:** controllers delgados que solo traducen HTTP ↔ Command/Query.
- Separación lectura/escritura (CQRS) a nivel de modelos: los Commands mutan agregados; las Queries devuelven DTOs de lectura proyectados.
- Las reglas de dependencia se verifican con un **test de arquitectura**.

## Alternativas consideradas
| Alternativa | Por qué no |
|---|---|
| Capas tradicionales (N-tier) | El motor terminaría acoplado a EF Core y a los DTOs de Riot; difícil de testear. |
| Vertical slices sin capas | Válido, pero la consigna exige Clean Architecture explícita. |
| Servicios de aplicación sin MediatR | Menos ceremonia, pero se pierde el pipeline de behaviors (validación, logging) y la correspondencia con lo visto en la cursada. |

## Consecuencias
- (+) El motor de análisis se desarrolla con TDD puro y rápido.
- (+) Cambiar de proveedor de IA o de base de datos no toca Domain ni Application.
- (−) Más proyectos y mapeos (DTO de Riot → dominio → DTO de respuesta). Se acepta.
- **Licencia de MediatR:** desde 2025 las versiones nuevas (v13+) son comerciales con licencia gratuita para ciertos usos. Versión elegida: **`MediatR` 12.4.1**, la última publicada bajo licencia open source Apache 2.0. Queda fijada en el `.csproj` de Application; subir a v13+ requiere un ADR nuevo que evalúe la licencia comercial.
