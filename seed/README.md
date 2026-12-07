# Datos de demo

`demo.sql.gz` es un volcado solo de datos (`pg_dump --data-only --inserts --on-conflict-do-nothing`) que el servicio
`seed` del compose restaura con `restore.sh` cuando la base no tiene cuentas (spec §10.4).

- Cuenta de demo: `5eed0000-0000-4000-8000-000000000001` (el cliente la abre sola).
- Contenido: el historial real de `DON IBARRA#TAXI` (LA2), sincronizado con `mode=initial` sobre los últimos 365 días.
- El PUUID de la cuenta es el que entrega la clave permanente personal. Riot cifra los PUUID por clave de aplicación:
  si la clave cambia, hay que actualizar `accounts.puuid` y el `puuid_hash` de sus filas en `participants`
  (SHA-256 en hex minúscula) antes de sincronizar, y regenerar este volcado.
- Los demás participantes figuran solo con el PUUID hasheado, sin Riot IDs.
- No incluye `raw_match_payloads`: el JSON crudo de Riot trae PUUIDs y Riot IDs de los otros nueve jugadores
  (spec RNF-09, §10.4). El análisis no lo necesita: solo se lee al reprocesar.
- Incluye `champions` y `champion_class_overrides` con `ON CONFLICT DO NOTHING`, así la demo no depende de Data Dragon
  ni choca con lo que crea la migración.
- No incluye `__EFMigrationsHistory`, `sync_jobs` ni `ask_logs`.

Para regenerarlo desde una base sincronizada, sobre una copia para no tocar la base viva. `CREATE DATABASE ... TEMPLATE`
exige que nadie esté conectado al origen, por eso se detiene la Api un momento. `<id-real>` es el id que devolvió
`POST /accounts`:

```sh
docker compose stop api
docker compose exec -T db psql -U leagueofknowledge -d postgres -c "CREATE DATABASE demo_export TEMPLATE leagueofknowledge"
docker compose start api

# En la copia, la cuenta pasa a tener el id de demo que conoce el cliente. El PUUID se mueve por una tabla temporal
# porque accounts.puuid tiene índice único y las dos filas no pueden convivir con el mismo valor.
docker compose exec -T db psql -U leagueofknowledge -d demo_export -v ON_ERROR_STOP=1 <<'SQL'
BEGIN;
DELETE FROM sync_jobs; DELETE FROM ask_logs;
CREATE TEMP TABLE original AS SELECT * FROM accounts WHERE id = '<id-real>';
INSERT INTO accounts SELECT '5eed0000-0000-4000-8000-000000000001', 'temporal', riot_id, platform, registered_at, last_synced_at FROM original;
UPDATE rank_snapshots SET account_id = '5eed0000-0000-4000-8000-000000000001' WHERE account_id = '<id-real>';
DELETE FROM accounts WHERE id = '<id-real>';
UPDATE accounts SET puuid = (SELECT puuid FROM original) WHERE id = '5eed0000-0000-4000-8000-000000000001';
COMMIT;
SQL

docker compose exec -T db pg_dump -U leagueofknowledge -d demo_export --data-only --inserts --on-conflict-do-nothing   --no-owner --no-privileges --exclude-table-data=__EFMigrationsHistory --exclude-table-data=sync_jobs   --exclude-table-data=ask_logs --exclude-table-data=raw_match_payloads | gzip -9 > seed/demo.sql.gz
docker compose exec -T db psql -U leagueofknowledge -d postgres -c "DROP DATABASE demo_export"
```

Para controlar la privacidad antes de commitear: `gunzip -c seed/demo.sql.gz | grep -c raw_match_payloads` tiene que
dar `0`, y el único PUUID crudo (78 caracteres) tiene que ser el de la cuenta de demo.
