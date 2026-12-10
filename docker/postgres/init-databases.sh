#!/bin/bash
# Runs only on the first start (empty volume). Creates the Evolution API database
# next to the application database (POSTGRES_DB), which holds one schema per service.
set -e

psql -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname "$POSTGRES_DB" <<-EOSQL
    CREATE DATABASE ${EVOLUTION_DB:-evolution};
EOSQL
