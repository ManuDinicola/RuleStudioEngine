#!/usr/bin/env sh
# Smoke test of the docker compose stack, from clean: build and start it, create a rule set in Studio, publish it, and
# check that the engine evaluates the published version within 5 seconds. Then replace the Studio container and
# publish a second version with the antiforgery token from before. It needs docker compose and curl, and on Windows Git Bash.
#
#   sh deploy/smoke-test.sh
#
#   SMOKE_PROJECT   compose project of the test, default rulestudio-smoke. It must not exist yet: the test removes it,
#                   volumes included, when it ends.
#   STUDIO_PORT     default 5000
#   ENGINE_PORT     default 8080
#   KEEP=1          leave the stack running at the end
set -eu

cd "$(dirname "$0")/.."

project="${SMOKE_PROJECT:-rulestudio-smoke}"
export STUDIO_PORT="${STUDIO_PORT:-5000}"
export ENGINE_PORT="${ENGINE_PORT:-8080}"
# The server logs every statement, so that the logs can be searched for passwords.
export DB_LOG_STATEMENT=all

studio="http://127.0.0.1:$STUDIO_PORT"
engine="http://127.0.0.1:$ENGINE_PORT"
work="$(mktemp -d)"

compose() { docker compose --project-name "$project" "$@"; }

fail() {
    echo "FAIL: $*" >&2
    exit 1
}

if [ -n "$(docker ps --all --quiet --filter "label=com.docker.compose.project=$project")" ] ||
    [ -n "$(docker volume ls --quiet --filter "label=com.docker.compose.project=$project")" ]; then
    rm -rf "$work"
    fail "the compose project '$project' already exists; the test starts from clean and removes it afterwards"
fi

finish() {
    status=$?
    if [ "$status" -ne 0 ]; then
        echo "--- last log lines ---" >&2
        compose logs --no-color --tail 20 engine studio migrate db-roles db-grants >&2 || true
    fi
    if [ "${KEEP:-}" = 1 ]; then
        echo "Left running: docker compose --project-name $project down --volumes removes it."
    else
        compose down --volumes --remove-orphans >/dev/null 2>&1 || echo "WARNING: docker compose down failed" >&2
        echo "Removed project $project and its volumes."
    fi
    rm -rf "$work"
}
trap finish EXIT
trap 'exit 130' INT TERM

wait_for() { # url
    tries=0
    until [ "$(curl --silent --output /dev/null --max-time 2 --write-out '%{http_code}' "$1")" = 200 ]; do
        tries=$((tries + 1))
        [ "$tries" -lt 120 ] || fail "$1 did not answer 200 within two minutes"
        sleep 1
    done
    echo "OK   $1"
}

# request EXPECTED-STATUS METHOD PATH [BODY [IF-MATCH]]: a Studio call, signed in by DevAuth. The body of the answer
# is in $work/body, its headers in $work/headers.
request() {
    expected=$1
    method=$2
    path=$3
    body=${4:-}
    match=${5:-}
    set -- --silent --show-error --max-time 30 --request "$method" \
        --cookie "$work/cookies" --cookie-jar "$work/cookies" \
        --dump-header "$work/headers" --output "$work/body" --write-out '%{http_code}'
    [ -z "${token:-}" ] || set -- "$@" --header "X-XSRF-TOKEN: $token"
    [ -z "$body" ] || set -- "$@" --header 'Content-Type: application/json' --data "$body"
    [ -z "$match" ] || set -- "$@" --header "If-Match: $match"
    actual="$(curl "$@" "$studio$path")"
    [ "$actual" = "$expected" ] || fail "$method $path answered $actual, not $expected: $(cat "$work/body")"
    echo "OK   $method $path -> $actual"
}

etag() { sed -n 's/^[Ee][Tt]ag: *//p' "$work/headers" | tr -d '\r'; }

# The draft: one code rule, "the applicant is at least $1", into the decision.
graph() {
    printf '%s' '{"schemaVersion":1,"contextSchema":"loan-application","evaluationMode":"ShortCircuit","nodes":['
    printf '%s' '{"id":"decision","type":"decision","position":{"x":400,"y":100}},'
    printf '%s' '{"id":"n-age","type":"codeRule","rule":"applicant.minimum-age","parameters":{"minimumAge":'"$1"'},'
    printf '%s' '"position":{"x":100,"y":100}}],"edges":[{"id":"e1","source":"n-age","target":"decision"}]}'
}

applicant='{"applicant":{"age":25,"countryCode":"BE","isBlacklisted":false},"amount":1000,"hasGuarantor":false}'

now_ms() { echo $(($(date +%s%N) / 1000000)); }

# expect_engine VERSION DECISION SINCE-MS: the engine answers with that version within 5 s of SINCE-MS.
expect_engine() {
    while :; do
        answer="$(curl --silent --max-time 2 --header 'Content-Type: application/json' \
            --data '{"ruleSetId":"'"$set_id"'","context":'"$applicant"'}' "$engine/api/v1/evaluations" || true)"
        elapsed=$(($(now_ms) - $3))
        case "$answer" in
            *'"ruleSetVersion":'"$1"[,}]*) break ;;
        esac
        [ "$elapsed" -lt 5000 ] || fail "after $elapsed ms the engine does not serve version $1: $answer"
        sleep 0.2
    done
    [ "$elapsed" -le 5000 ] || fail "the engine served version $1 only after $elapsed ms"
    case "$answer" in
        *'"decision":'"$2"[,}]*) ;;
        *) fail "version $1 should decide $2: $answer" ;;
    esac
    echo "OK   engine serves version $1 (decision $2) $elapsed ms after publish answered"
}

echo "== Build and start, from clean (project $project, Studio $STUDIO_PORT, engine $ENGINE_PORT)"
compose up --build --detach >"$work/up.log" 2>&1 || {
    tail -n 40 "$work/up.log" >&2
    fail "docker compose up failed"
}
wait_for "$engine/health/ready"
wait_for "$studio/health/ready"

echo "== Studio serves the SPA"
request 200 GET /rule-sets
grep -q 'type="module"' "$work/body" || fail "GET /rule-sets is not the built SPA"
asset="$(sed -n 's/.*src="\(\/assets\/[^"]*\.js\)".*/\1/p' "$work/body" | head -n 1)"
[ -n "$asset" ] || fail "the SPA names no script"
request 200 GET "$asset"

echo "== Create, test and publish version 1"
request 200 GET /api/v1/me
token="$(sed -n 's/.*"antiforgeryToken":"\([^"]*\)".*/\1/p' "$work/body")"
[ -n "$token" ] || fail "GET /api/v1/me gave no antiforgery token"

set_id=smoke-test
request 201 POST /api/v1/rule-sets \
    '{"id":"'"$set_id"'","name":"Smoke test","description":"Made by deploy/smoke-test.sh.","contextSchema":"loan-application"}'
# A new rule set has a draft already: saving it needs that draft's entity tag.
request 200 GET "/api/v1/rule-sets/$set_id/draft"
request 200 PUT "/api/v1/rule-sets/$set_id/draft" "$(graph 18)" "$(etag)"
draft="$(etag)"
request 201 POST "/api/v1/rule-sets/$set_id/test-cases" \
    '{"name":"an adult of 40","context":{"applicant":{"age":40,"countryCode":"BE","isBlacklisted":false},"amount":1000,"hasGuarantor":false},"expectedDecision":true}'
# The ETag has quotes of its own, which JSON escapes.
request 201 POST "/api/v1/rule-sets/$set_id/publish" \
    '{"draftEtag":"'"$(printf '%s' "$draft" | sed 's/"/\\"/g')"'","comment":"Smoke test, version 1"}'
expect_engine 1 true "$(now_ms)"

echo "== Replace the Studio container: the token and cookie from before still work, then publish version 2"
# Replacing a container drops its logs, so they are kept for the checks below.
compose logs --no-color studio >"$work/studio-before"
# A new container, as an upgrade makes: only what is on a volume survives.
compose up --detach --no-deps --force-recreate studio >"$work/up.log" 2>&1 || fail "Studio was not replaced"
wait_for "$studio/health/ready"
request 200 GET "/api/v1/rule-sets/$set_id/draft"
request 200 PUT "/api/v1/rule-sets/$set_id/draft" "$(graph 30)" "$(etag)"
draft="$(etag)"
request 201 POST "/api/v1/rule-sets/$set_id/publish" \
    '{"draftEtag":"'"$(printf '%s' "$draft" | sed 's/"/\\"/g')"'","comment":"Smoke test, version 2"}'
expect_engine 2 false "$(now_ms)"

echo "== Published ports are on 127.0.0.1 only"
for id in $(compose ps --quiet); do
    docker port "$id"
done >"$work/ports"
[ -s "$work/ports" ] || fail "no port is published"
if grep -v -- '-> 127\.0\.0\.1:' "$work/ports"; then
    fail "a port is published on another address"
fi
echo "OK   $(wc -l <"$work/ports" | tr -d ' ') published ports, all on 127.0.0.1"

echo "== Both services run without root"
for service in engine studio; do
    user="$(docker inspect --format '{{.Config.User}}' "$(compose ps --quiet "$service")")"
    case "$user" in
        '' | 0 | root) fail "$service runs as root" ;;
    esac
    echo "OK   $service runs as user $user"
done

echo "== No password in any log, with the server logging every statement"
{ cat "$work/studio-before" && compose logs --no-color; } >"$work/logs"
grep -q 'ALTER USER "rules_studio" PASSWORD .SCRAM-SHA-256' "$work/logs" ||
    fail "the server log should show the statement that sets a password, with its hash"
if grep -c 'dev-only-' "$work/logs" >/dev/null; then
    fail "a password is in the logs: $(grep 'dev-only-' "$work/logs" | sed 's/dev-only-[a-z]*/<password>/g' | head -n 3)"
fi
echo "OK   $(wc -l <"$work/logs" | tr -d ' ') log lines, none holds a password"

echo "== Warnings and errors in the logs of the engine and Studio"
grep -E '^(engine|studio)-1 ' "$work/logs" | grep -E -A1 '(warn|fail|crit):|"LogLevel":"(Warning|Error|Critical)"' || echo "OK   none"

echo "PASS"
