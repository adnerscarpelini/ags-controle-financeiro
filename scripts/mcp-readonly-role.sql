-- Provisionamento reproduzível do papel somente leitura para consultas financeiras do MCP (#185).
-- Execute conectado ao banco do AGS como usuário proprietário/administrador, informando a senha via psql:
--   psql "$ADMIN_CONN" -v mcp_password="SENHA_FORTE_AQUI" -f scripts/mcp-readonly-role.sql
\set ON_ERROR_STOP on

-- O psql só substitui variáveis fora de blocos DO. Reexecutar preserva a senha existente.
SELECT format('CREATE ROLE ags_mcp_readonly LOGIN PASSWORD %L NOSUPERUSER NOCREATEDB NOCREATEROLE NOINHERIT', :'mcp_password')
WHERE NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'ags_mcp_readonly')
\gexec

ALTER ROLE ags_mcp_readonly SET default_transaction_read_only = on;
ALTER ROLE ags_mcp_readonly SET statement_timeout = '15s';

REVOKE ALL ON SCHEMA public FROM ags_mcp_readonly;
REVOKE CREATE ON SCHEMA public FROM ags_mcp_readonly;

DO $$
DECLARE
    fin_schema TEXT;
    blocked_schema TEXT;
BEGIN
    FOREACH fin_schema IN ARRAY ARRAY['accounts', 'transactions', 'invoices', 'reimbursements', 'preferences']
    LOOP
        IF EXISTS (SELECT 1 FROM information_schema.schemata WHERE schema_name = fin_schema) THEN
            EXECUTE format('GRANT USAGE ON SCHEMA %I TO ags_mcp_readonly', fin_schema);
            EXECUTE format('GRANT SELECT ON ALL TABLES IN SCHEMA %I TO ags_mcp_readonly', fin_schema);
            EXECUTE format('ALTER DEFAULT PRIVILEGES IN SCHEMA %I GRANT SELECT ON TABLES TO ags_mcp_readonly', fin_schema);
        END IF;
    END LOOP;

    FOREACH blocked_schema IN ARRAY ARRAY['identity', 'diagnostics', 'attachments', 'notifications']
    LOOP
        IF EXISTS (SELECT 1 FROM information_schema.schemata WHERE schema_name = blocked_schema) THEN
            EXECUTE format('REVOKE ALL ON SCHEMA %I FROM ags_mcp_readonly', blocked_schema);
            EXECUTE format('REVOKE ALL ON ALL TABLES IN SCHEMA %I FROM ags_mcp_readonly', blocked_schema);
        END IF;
    END LOOP;
END
$$;
