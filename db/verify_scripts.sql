-- =====================================================================
--  Проверка установки схемы: выполняет три SQL-скрипта Api
--  (таблицы, серверная логика, RLS) и выводит число созданных объектов.
--  Запуск из корня репозитория:
--    psql -h localhost -p 5433 -U postgres -d barberpro_check -f db/verify_scripts.sql
-- =====================================================================
\encoding UTF8
\set QUIET on
SET client_min_messages = warning;
\i src/BarberPro.Api/Data/Sql/01_tables.sql
\i src/BarberPro.Api/Data/Sql/02_logic.sql
\i src/BarberPro.Api/Data/Sql/03_rls.sql
RESET client_min_messages;
\set QUIET off
SELECT (SELECT count(*) FROM information_schema.tables
         WHERE table_schema = 'public' AND table_type = 'BASE TABLE')       AS "таблиц",
       (SELECT count(*) FROM pg_proc p JOIN pg_namespace n ON n.oid = p.pronamespace
         WHERE n.nspname = 'public' AND p.prokind = 'f')                     AS "функций",
       (SELECT count(*) FROM pg_proc p JOIN pg_namespace n ON n.oid = p.pronamespace
         WHERE n.nspname = 'public' AND p.prokind = 'p')                     AS "процедур",
       (SELECT count(*) FROM information_schema.views
         WHERE table_schema = 'public')                                      AS "представлений",
       (SELECT count(*) FROM pg_trigger t JOIN pg_class c ON c.oid = t.tgrelid
          JOIN pg_namespace n ON n.oid = c.relnamespace
         WHERE n.nspname = 'public' AND NOT t.tgisinternal)                  AS "триггеров",
       (SELECT count(*) FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
         WHERE n.nspname = 'public' AND c.relkind = 'r' AND c.relrowsecurity) AS "таблиц с RLS";
