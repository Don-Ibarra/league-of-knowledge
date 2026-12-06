# League of Knowledge

Trabajo Práctico Final de "Metodologías y Desarrollos WEB" (UAI).

La especificación está en `docs/SPEC-IMPLEMENTACION.md` y las decisiones de arquitectura en `docs/adr/`.

## Cómo correrlo

Con Docker, sin claves (usa los datos de demo de `seed/`):

```sh
docker compose up --build
```

El cliente queda en http://localhost:8080 y la Api en http://localhost:5080. Si esos puertos están ocupados, `CLIENT_PORT`
y `API_PORT` los cambian. Las claves opcionales (Riot, IA, administración) van en `.env`, copiado de `.env.example`.

En desarrollo, la Api con `dotnet run --project src/LeagueOfKnowledge.Api` (puerto 5080) y el cliente con
`npm install && npm run dev` dentro de `client/`: Vite reenvía `/api` a la Api.
