# Datos de demo

`demo.sql.gz` es un volcado solo de datos (`pg_dump --data-only --inserts --on-conflict-do-nothing`) que el servicio
`seed` del compose restaura con `restore.sh` cuando la base no tiene cuentas (spec §10.4).

- Cuenta de demo: `5eed0000-0000-4000-8000-000000000001` (el cliente la abre sola).
- Versión inicial: las 8 partidas anonimizadas de `tests/fixtures`. Se reemplaza por el volcado del historial real.
- Los demás participantes figuran solo con el PUUID hasheado, sin Riot IDs.
- No incluye `__EFMigrationsHistory` ni `champion_class_overrides`: los crea la migración. El catálogo de campeones lo
  baja la Api de Data Dragon al iniciar.

Para regenerarlo desde una base sincronizada (con la cuenta de demo ya con ese id y sin `sync_jobs` ni `ask_logs`):

```sh
pg_dump --data-only --inserts --on-conflict-do-nothing --no-owner --no-privileges \
  --exclude-table-data=__EFMigrationsHistory --exclude-table-data=champion_class_overrides \
  --exclude-table-data=sync_jobs --exclude-table-data=ask_logs | gzip -9 > seed/demo.sql.gz
```
