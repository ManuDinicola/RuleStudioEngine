#!/usr/bin/env sh
# Gives the three database roles of Rule Studio their passwords, after deploy/db/roles.sql made them.
#
#   RULES_MIGRATOR_PASSWORD=... RULES_STUDIO_PASSWORD=... RULES_ENGINE_PASSWORD=... sh deploy/db/set-passwords.sh
#
# psql connects as an administrator, from its usual variables (PGHOST, PGUSER, PGPASSWORD, PGDATABASE).
#
# psql's \password hashes the password before sending it, so the server, and so its logs, only ever see the hash.
# The password reaches psql on its standard input: it is in no command line and nothing prints it. This needs a run
# without a terminal (a container job); on a terminal, psql asks the person instead.
set -eu

: "${RULES_MIGRATOR_PASSWORD:?is not set}"
: "${RULES_STUDIO_PASSWORD:?is not set}"
: "${RULES_ENGINE_PASSWORD:?is not set}"

set_password() {
    # printf is built into the shell, so the password is not on any process's command line. psql asks twice.
    printf '%s\n%s\n' "$2" "$2" | psql --no-psqlrc --quiet --set ON_ERROR_STOP=1 --command "\\password $1"
    echo "Password set for $1."
}

set_password rules_migrator "$RULES_MIGRATOR_PASSWORD"
set_password rules_studio "$RULES_STUDIO_PASSWORD"
set_password rules_engine "$RULES_ENGINE_PASSWORD"
