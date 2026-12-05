-- Creates (or updates) the least-privilege role the API connects as: it can read and write
-- data but cannot change the schema. Run it as the database owner, the role migrations use,
-- on the direct (non-pooled) connection, before the first deploy. Safe to re-run; re-running
-- with a new password changes the password.
--
--   psql "<direct connection string>" -v app_password='<password>' -f deploy/neon-setup.sql

\set ON_ERROR_STOP on

-- A missing or empty password fails (non-zero exit) before anything changes; an empty one
-- would otherwise clear the password and lock the API out.
\if :{?app_password}
  SELECT :'app_password' = '' AS app_password_empty \gset
\else
  \set app_password_empty true
\endif
\if :app_password_empty
  DO $$ BEGIN RAISE EXCEPTION 'Pass a non-empty role password: -v app_password=...'; END $$;
\endif

-- psql variables are not expanded inside DO blocks, so conditional statements go through \gexec.
SELECT format('CREATE ROLE lifepuzzle_app LOGIN PASSWORD %L', :'app_password')
WHERE NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'lifepuzzle_app') \gexec

SELECT format('ALTER ROLE lifepuzzle_app WITH LOGIN PASSWORD %L', :'app_password') \gexec

SELECT format('GRANT CONNECT ON DATABASE %I TO lifepuzzle_app', current_database()) \gexec

GRANT USAGE ON SCHEMA public TO lifepuzzle_app;

-- What exists already.
GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO lifepuzzle_app;
GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA public TO lifepuzzle_app;

-- What future migrations create (as the role running this script).
ALTER DEFAULT PRIVILEGES IN SCHEMA public GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO lifepuzzle_app;
ALTER DEFAULT PRIVILEGES IN SCHEMA public GRANT USAGE, SELECT ON SEQUENCES TO lifepuzzle_app;
