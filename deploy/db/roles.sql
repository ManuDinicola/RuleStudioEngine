-- The database roles of Rule Studio (SPEC 2 section 9).
--
--   rules_migrator  owns schema rules; only the migration bundle connects as it
--   rules_studio    select, insert, update, delete on the tables of rules; select, insert only on audit_event
--   rules_engine    select on rule_set and rule_set_version only
--
-- Run it as an administrator (the postgres superuser), connected to the rules database, BEFORE the migration bundle
-- (it creates the roles and the schema) and again AFTER it (the tables exist only then):
--
--   psql -v ON_ERROR_STOP=1 -f deploy/db/roles.sql
--
-- It can be run any number of times. It takes away what PostgreSQL gives PUBLIC on the database (connect,
-- temporary) and on schema public, so grant any other login of this database what it needs. It fails, and changes
-- nothing, when one of the three roles has a role attribute beyond LOGIN or is a member of another role.
--
-- It sets no password: the deployment does that. Do not send a password in a statement, which the server may log:
-- use psql's \password, which sends only its hash (deploy/db/set-passwords.sh). A role without a password cannot
-- sign in with one.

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

end $$;

-- A role that existed before may be able to do more than this script gives. That is for an administrator to look
-- into, so the script reports it instead of changing it.
do $$
declare
  found text;
begin
  select string_agg(rolname::text, ', ' order by rolname) into found
  from pg_roles
  where rolname in ('rules_migrator', 'rules_studio', 'rules_engine')
    and (rolsuper or rolcreaterole or rolcreatedb or rolreplication or rolbypassrls);
  if found is not null then
    raise exception 'These roles must not be superuser, createrole, createdb, replication or bypassrls: %', found;
  end if;

  select string_agg(format('%s in %s', m.rolname, r.rolname), ', ' order by m.rolname, r.rolname) into found
  from pg_auth_members a
  join pg_roles m on m.oid = a.member
  join pg_roles r on r.oid = a.roleid
  where m.rolname in ('rules_migrator', 'rules_studio', 'rules_engine');
  if found is not null then
    raise exception 'These roles must not be members of another role: %', found;
  end if;
end $$;

-- On the database, the three roles may connect and nothing else (no temporary tables, no new schemas); PUBLIC may
-- do nothing.
do $$
begin
  execute format(
    'revoke all on database %I from public, rules_migrator, rules_studio, rules_engine', current_database());
  execute format(
    'grant connect on database %I to rules_migrator, rules_studio, rules_engine', current_database());
end $$;

-- Nothing of Rule Studio is in schema public.
revoke all on schema public from public, rules_migrator, rules_studio, rules_engine;

create schema if not exists rules;
alter schema rules owner to rules_migrator;

-- Start from nothing, so that a right this script no longer gives does not stay behind.
revoke all on schema rules from public, rules_studio, rules_engine;
revoke all on all tables in schema rules from public, rules_studio, rules_engine;
revoke all on all sequences in schema rules from public, rules_studio, rules_engine;

grant usage on schema rules to rules_studio, rules_engine;

grant select, insert, update, delete on all tables in schema rules to rules_studio;

do $$
begin
  -- What happened cannot be changed afterwards: Studio only adds to the audit log.
  if to_regclass('rules.audit_event') is not null then
    revoke update, delete on rules.audit_event from rules_studio;
  end if;

  -- The history of the migrations belongs to the migrator alone.
  if to_regclass('rules.__ef_migrations_history') is not null then
    revoke all on rules.__ef_migrations_history from rules_studio;
  end if;

  if to_regclass('rules.rule_set') is not null and to_regclass('rules.rule_set_version') is not null then
    grant select on rules.rule_set, rules.rule_set_version to rules_engine;
  end if;
end $$;

commit;
