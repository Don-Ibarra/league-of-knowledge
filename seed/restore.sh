#!/bin/sh
# Restaura seed/demo.sql.gz si existe y la base no tiene cuentas (spec §10.4). Corre una vez en el compose.
set -eu

SEED=/seed/demo.sql.gz
if [ ! -f "$SEED" ]; then
  echo "seed: no hay $SEED; la base queda vacía."
  exit 0
fi

# La Api migra y carga el catálogo antes de empezar a escuchar: cuando responde, el esquema está completo.
echo "seed: esperando a la Api..."
intentos=0
until wget -q -O /dev/null "http://api:8080/health/live"; do
  intentos=$((intentos + 1))
  if [ "$intentos" -ge 90 ]; then
    echo "seed: la Api no respondió en 3 minutos." >&2
    exit 1
  fi
  sleep 2
done

cuentas=$(psql -tAc "SELECT count(*) FROM accounts")
if [ "$cuentas" != "0" ]; then
  echo "seed: la base ya tiene $cuentas cuenta(s); no se restaura nada."
  exit 0
fi

echo "seed: restaurando $SEED..."
gunzip -c "$SEED" | psql -q -v ON_ERROR_STOP=1 --single-transaction > /dev/null
echo "seed: listo."
