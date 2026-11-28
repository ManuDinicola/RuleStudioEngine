-- The database roles of Rule Studio (SPEC 2 section 9).
--
--   rules_migrator  owns schema rules; only the migration bundle connects as it
--   rules_studio    select, insert, update, delete on the tables of rules
--   rules_engine    select on rule_set and rule_set_version only
--
-- Run it as an administrator (the postgres superuser), connected to the rules database, BEFORE the migration bundle
-- (it creates the roles and the schema) and again AFTER it (the tables exist only then):
--
--   psql -v ON_ERROR_STOP=1 -f deploy/db/roles.sql
--
-- It can be run any number of times. It sets no password: the deployment does that, for example with
-- "alter role rules_studio password '...'". A role without a password cannot sign in with one.

begin;

do $$
declare
  role_name text;
begin
  foreach role_name in array array['rules_migrator', 'rules_studio', 'rules_engine'] loop
    if not exists (select from pg_roles where rolname = role_name) then
      execute format('create role %I login', role_name);
    end if;
  end loop;

  execute format(
    'grant connect on database %I to rules_migrator, rules_studio, rules_engine', current_database());
end $$;

create schema if not exists rules;
alter schema rules owner to rules_migrator;
grant usage on schema rules to rules_studio, rules_engine;

-- Start from nothing, so that a right this script no longer gives does not stay behind.
revoke all on all tables in schema rules from rules_studio, rules_engine;

grant select, insert, update, delete on all tables in schema rules to rules_studio;

do $$
begin
  -- The history of the migrations belongs to the migrator alone.
  if to_regclass('rules.__ef_migrations_history') is not null then
    revoke all on rules.__ef_migrations_history from rules_studio;
  end if;

  if to_regclass('rules.rule_set') is not null and to_regclass('rules.rule_set_version') is not null then
    grant select on rules.rule_set, rules.rule_set_version to rules_engine;
  end if;
end $$;

commit;
