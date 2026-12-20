#!/usr/bin/env bash
# Integration test for the actual Seed and Migration executables. Never accepts a database URL.
set -euo pipefail
cd "$(dirname "$0")/../.."
pg_bin=${PG_BINDIR:-$(pg_config --bindir)}
dotnet build dotnet/Querify.Tools.Seed -v:q
dotnet build dotnet/Querify.Tools.Migration -v:q

work=$(mktemp -d /tmp/querify-databases.XXXXXXXX)
cleanup() {
    if [[ -f "$work/db/postmaster.pid" ]]; then
        "$pg_bin/pg_ctl" -D "$work/db" -m fast stop >/dev/null || return 1
    fi
    rm -rf -- "$work"
}
trap cleanup EXIT
"$pg_bin/initdb" -D "$work/db" -U querify_test --locale=C -E UTF8 -A trust >"$work/init.log"
"$pg_bin/pg_ctl" -D "$work/db" -l "$work/postgres.log" \
    -o "-k $work -p 55433 -c listen_addresses=''" -w start
server="Host=$work;Port=55433;Username=querify_test"
planning=""
tool() {
    local name="Querify.Tools.$1"
    shift
    # Do not inherit credentials, development overrides or a developer's key ring.
    env -i PATH="$PATH" HOME="$work" DOTNET_ROOT="${DOTNET_ROOT:-}" \
        ConnectionStrings__TenantDb="$server;Database=control" \
        ConnectionStrings__QnADb="$server;Database=product" \
        ConnectionStrings__PlanningDb="$planning" \
        DataProtection__KeyRingPath="$work/keys" \
        Seed__BigData__SpaceCount=1 Seed__BigData__QuestionsPerSpace=2 \
        Seed__BigData__ActivitiesPerQuestion=1 \
        dotnet "dotnet/$name/bin/Debug/net11.0/$name.dll" "$@"
}
seed() {
    printf '%s\nn\nn\n' "$1" | tool Seed >"$work/seed.log" || { cat "$work/seed.log"; return 1; }
}
migrate() {
    tool Migration --module "$1" --command database-update
}
sql() {
    env -i PATH="$PATH" "$pg_bin/psql" -XAt -h "$work" -p 55433 -U querify_test -d "$1" -v ON_ERROR_STOP=1 -c "$2"
}
expect() {
    local actual
    actual=$(sql "$1" "$2")
    if [[ "$actual" != "$3" ]]; then
        printf 'In %s expected %s, got %s for %s\n' "$1" "$3" "$actual" "$2" >&2
        exit 1
    fi
}

echo "Fresh control plane and missing routes"
migrate Tenant
migrate Integrations
if migrate Planning >"$work/missing.log" 2>&1; then
    echo 'Planning must require a provisioned route.' >&2
    exit 1
fi
grep -q 'No configured database for Planning' "$work/missing.log"
seed 2
seed 2
expect control 'SELECT count(*) FROM "TenantConnections" WHERE "IsCurrent"' 2
expect control 'SELECT count(*) FROM "Tenants"' 1
expect product 'SELECT count(*) FROM planning."Records"' 0
expect product 'SELECT count(*) FROM "Questions"' 0
expect control 'SELECT count(*) FROM integrations."Profiles"' 0

echo "Realistic seed, ownership and repeat execution"
seed 1
owner=$(sql control 'SELECT "TenantId"||$$/$$||"UserId" FROM "TenantUsers" m JOIN "Tenants" t ON t."Id"=m."TenantId" WHERE t."Slug"=$$tenant-001$$ AND m."Role"=1')
query='SELECT DISTINCT "TenantId"||$$/$$||"UserId" FROM planning."Records"'
expect product "$query" "$owner"
expect product 'SELECT count(*) FROM planning."Records" WHERE "Kind"=$$event$$' 1
expect product 'SELECT count(*) FROM planning."Records" WHERE "ParentId" IS NOT NULL' 1
expect control 'SELECT count(DISTINCT "TenantId") FROM "TenantUsers" WHERE "Role"=1 AND NOT "IsDeleted"' 6
expect control 'SELECT count(*) FROM "EmailOutboxes"' 0
expect control 'SELECT count(*) FROM integrations."Registrations"' 0
questions=$(sql product 'SELECT count(*) FROM "Questions"')
[[ "$questions" -gt 0 ]]
seed 1
expect product 'SELECT count(*) FROM planning."Records"' 4
expect product 'SELECT count(*) FROM planning."Activities"' 4
expect product 'SELECT count(*) FROM "Questions"' "$questions"
expect control 'SELECT count(*) FROM integrations."Profiles"' 0
for module in Tenant Integrations Planning QnA; do
    migrate "$module" | tee "$work/migrate.log"
    grep -q '(1 database(s))' "$work/migrate.log"
done

echo "Bounded performance seed and isolated resets"
seed 3
seed 5
expect product 'SELECT count(*) FROM "Questions"' "$questions"
seed 7
expect product 'SELECT count(*) FROM "Questions"' 0
expect product 'SELECT count(*) FROM planning."Records"' 4
# An inert marker verifies that an Integrations reset stays within its schema.
sql control 'INSERT INTO integrations."Profiles" ("Id","TenantId","UserId","Kind","Revision","ProtectedValue")
    SELECT gen_random_uuid(),"TenantId","UserId",$$test$$,gen_random_uuid(),$$test$$ FROM "TenantUsers" LIMIT 1' >/dev/null
seed 10
expect control 'SELECT count(*) FROM integrations."Profiles"' 0
expect control 'SELECT count(*) FROM "Tenants"' 6
seed 9
expect product 'SELECT count(*) FROM planning."Records"' 0
expect control 'SELECT count(*) FROM "TenantUsers"' 11

echo "Dedicated Planning route, CLI discovery and full reset"
planning="$server;Database=schedule"
seed 4
expect schedule 'SELECT count(*) FROM planning."Records"' 4
expect product 'SELECT count(*) FROM planning."Records"' 0
expect product 'SELECT count(*) FROM "Questions"' "$questions"
# One demo workspace keeps its own product database as its primary Planning route.
sql control 'UPDATE "Tenants" SET "Module"=11 WHERE "Slug"=$$northpeak-analytics$$' >/dev/null
migrate Planning | tee "$work/two-targets.log"
grep -q '(2 database(s))' "$work/two-targets.log"
# Drop only this scratch schema to prove that Migration follows the stored route.
sql schedule 'DROP SCHEMA planning CASCADE' >/dev/null
planning=""
printf '2\n2\n' | tool Migration
expect schedule 'SELECT count(*) FROM planning."Records"' 0
planning="$server;Database=schedule"
seed 8
expect control 'SELECT count(*) FROM "Tenants"' 0
expect product 'SELECT count(*) FROM "Questions"' 0
expect schedule 'SELECT count(*) FROM planning."Records"' 0
seed 2
seed 6
expect control 'SELECT count(*) FROM "TenantConnections"' 0
echo 'Seed and Migration checks passed.'
