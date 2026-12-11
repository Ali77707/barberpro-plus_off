-- Роли базы данных (RBAC на уровне PostgreSQL).
--
-- Api подключается владельцем таблиц: ему доступно всё, а права пользователей
-- (admin, администратор приёмной, барбер и т. д.) проверяются в самом Api по JWT.
-- Сервис статистики BarberPro.Stats работает под отдельной ролью
-- barberpro_stats: она может только читать представления статистики.
-- Таблицы этой роли не видны: у неё нет на них GRANT, а RLS без правил
-- закрыл бы их, даже если бы права были.
--
-- Как запустить:
--   локально: psql -h localhost -p 5433 -U postgres -d barberpro_dev -f db/roles.sql
--   Supabase: SQL Editor → вставить скрипт → заменить пароль → Run
-- Скрипт можно запускать повторно. Запускать после того, как Api накатил миграции.

DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'barberpro_stats') THEN
        CREATE ROLE barberpro_stats LOGIN;
    END IF;
END $$;

-- настоящий пароль вписываю только в SQL Editor, в git он не попадает
ALTER ROLE barberpro_stats PASSWORD 'ЗАМЕНИ_НА_СВОЙ_ПАРОЛЬ';

-- никаких прав «на всякий случай»: сначала всё забираю, потом выдаю нужное
REVOKE ALL ON ALL TABLES IN SCHEMA public FROM barberpro_stats;
GRANT USAGE ON SCHEMA public TO barberpro_stats;
GRANT SELECT ON v_stats_summary,
                v_visit_status_counts,
                v_revenue_by_month,
                v_barber_workload,
                v_products_below_min,
                v_stats_users,
                v_stats_users_by_role,
                v_stats_registrations_by_month,
                v_stats_security_by_day,
                v_stats_suspicious_ips,
                v_stats_new_by_month,
                v_stats_visit_duration_by_month,
                v_stats_top_services,
                v_stats_top_products
      TO barberpro_stats;

-- Только для Supabase (локально ролей anon и authenticated нет, блок просто пропустится).
-- У этих ролей Supabase по умолчанию даёт права на всё в public — через них работает Data API.
-- Data API я выключаю, но права тоже забираю: к данным должен быть один путь — через мой Api.
-- Представления RLS не закрывает, поэтому без этого REVOKE они были бы видны через Data API
DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'anon') THEN
        REVOKE ALL ON ALL TABLES IN SCHEMA public FROM anon, authenticated;
        REVOKE ALL ON ALL SEQUENCES IN SCHEMA public FROM anon, authenticated;
        REVOKE ALL ON ALL ROUTINES IN SCHEMA public FROM anon, authenticated;
        -- и для таблиц, которые появятся в следующих миграциях
        ALTER DEFAULT PRIVILEGES IN SCHEMA public REVOKE ALL ON TABLES FROM anon, authenticated;
        ALTER DEFAULT PRIVILEGES IN SCHEMA public REVOKE ALL ON SEQUENCES FROM anon, authenticated;
        ALTER DEFAULT PRIVILEGES IN SCHEMA public REVOKE ALL ON ROUTINES FROM anon, authenticated;
    END IF;
END $$;
