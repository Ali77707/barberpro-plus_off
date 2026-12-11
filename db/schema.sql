CREATE TABLE IF NOT EXISTS "__EFMigrationsHistory" (
    migration_id character varying(150) NOT NULL,
    product_version character varying(32) NOT NULL,
    CONSTRAINT pk___ef_migrations_history PRIMARY KEY (migration_id)
);

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261208000000_Initial') THEN
    -- =====================================================================
    --  ИС барбершопа «BarberPro»: таблицы базы данных (PostgreSQL 12+)
    --  Выполняется первой миграцией перед 02_logic.sql и 03_rls.sql.
    -- =====================================================================

    -- 2.0 Роли (справочник)
    CREATE TABLE roles (
        role_id  smallint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
        code     varchar(20) NOT NULL,
        name     varchar(50) NOT NULL,
        CONSTRAINT uq_roles_code UNIQUE (code),
        CONSTRAINT uq_roles_name UNIQUE (name),
        CONSTRAINT ck_roles_code CHECK (code ~ '^[a-z_]{3,20}$')
    );

    -- 2.1 Пользователи: сотрудники и клиенты сайта
    CREATE TABLE users (
        user_id        integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
        role_id        smallint      NOT NULL,
        full_name      varchar(150)  NOT NULL,
        email          varchar(120)  NOT NULL,
        phone          varchar(20),
        password_hash  varchar(255)  NOT NULL,
        settings       text          NOT NULL DEFAULT '{}',
        created_at     timestamptz   NOT NULL DEFAULT now(),
        deleted_at     timestamptz,
        is_blocked     boolean       NOT NULL DEFAULT false,
        blocked_at     timestamptz,
        block_reason   varchar(200),
        CONSTRAINT fk_users_role       FOREIGN KEY (role_id)
            REFERENCES roles (role_id) ON UPDATE CASCADE ON DELETE RESTRICT,
        CONSTRAINT uq_users_email      UNIQUE (email),
        CONSTRAINT ck_users_full_name  CHECK (length(trim(full_name)) >= 3),
        CONSTRAINT ck_users_email      CHECK (email ~* '^[A-Z0-9._%+-]+@[A-Z0-9.-]+\.[A-Z]{2,}$'),
        CONSTRAINT ck_users_phone      CHECK (phone IS NULL OR phone ~ '^\+7[0-9]{10}$'),
        CONSTRAINT ck_users_pwd_hash   CHECK (password_hash ~ '^\$2[aby]\$')
    );

    -- 2.2 Клиенты барбершопа
    CREATE TABLE clients (
        client_id     integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
        display_name  varchar(150)  NOT NULL,
        phone         varchar(20)   NOT NULL,
        email         varchar(120),
        birth_date    date,
        notes         varchar(500),
        created_at    timestamptz   NOT NULL DEFAULT now(),
        deleted_at    timestamptz,
        user_id       integer,
        CONSTRAINT fk_clients_user  FOREIGN KEY (user_id)
            REFERENCES users (user_id) ON UPDATE CASCADE ON DELETE SET NULL,
        CONSTRAINT uq_clients_phone UNIQUE (phone),
        CONSTRAINT uq_clients_user  UNIQUE (user_id),
        CONSTRAINT ck_clients_name  CHECK (length(trim(display_name)) >= 2),
        CONSTRAINT ck_clients_phone CHECK (phone ~ '^\+7[0-9]{10}$'),
        CONSTRAINT ck_clients_email CHECK (email IS NULL OR email ~* '^[A-Z0-9._%+-]+@[A-Z0-9.-]+\.[A-Z]{2,}$')
    );

    -- 2.3 Справочник услуг барбершопа
    CREATE TABLE services (
        service_id        integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
        name              varchar(150)  NOT NULL,
        category          varchar(50)   NOT NULL,
        duration_minutes  integer       NOT NULL,
        price             decimal(12,2) NOT NULL,
        description       varchar(500),
        deleted_at        timestamptz,
        CONSTRAINT uq_services_name     UNIQUE (name, category),
        CONSTRAINT ck_services_name     CHECK (length(trim(name)) >= 2),
        CONSTRAINT ck_services_duration CHECK (duration_minutes BETWEEN 15 AND 240),
        CONSTRAINT ck_services_price    CHECK (price >= 0)
    );

    -- 2.4 Товары и расходные материалы
    CREATE TABLE products (
        product_id  integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
        article     varchar(50)   NOT NULL,
        name        varchar(150)  NOT NULL,
        category    varchar(50)   NOT NULL,
        unit        varchar(10)   NOT NULL DEFAULT 'шт',
        price       decimal(12,2) NOT NULL DEFAULT 0,
        min_stock   integer       NOT NULL DEFAULT 0,
        deleted_at  timestamptz,
        CONSTRAINT uq_products_article UNIQUE (article),
        CONSTRAINT ck_products_article CHECK (article ~ '^[A-Za-z0-9._-]{3,50}$'),
        CONSTRAINT ck_products_unit    CHECK (unit IN ('шт', 'компл', 'м', 'кг', 'л', 'упак')),
        CONSTRAINT ck_products_price   CHECK (price >= 0),
        CONSTRAINT ck_products_min_stock CHECK (min_stock >= 0)
    );

    -- 2.5 Записи клиентов на приём. Услуга и мастер выбираются заранее,
    --     цена и длительность фиксируются на момент записи.
    CREATE TABLE appointments (
        appointment_id    integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
        client_id         integer       NOT NULL,
        service_id        integer       NOT NULL,
        barber_id         integer,
        receptionist_id   integer,
        slot_start        timestamptz   NOT NULL,
        slot_end          timestamptz   NOT NULL,
        duration_minutes  integer       NOT NULL,
        price             decimal(12,2) NOT NULL,
        client_wishes     varchar(500),
        status            varchar(20)   NOT NULL DEFAULT 'booked',
        source            varchar(10)   NOT NULL DEFAULT 'site',
        created_at        timestamptz   NOT NULL DEFAULT now(),
        CONSTRAINT fk_appointments_client   FOREIGN KEY (client_id)
            REFERENCES clients (client_id) ON UPDATE CASCADE ON DELETE RESTRICT,
        CONSTRAINT fk_appointments_service  FOREIGN KEY (service_id)
            REFERENCES services (service_id) ON UPDATE CASCADE ON DELETE RESTRICT,
        CONSTRAINT fk_appointments_barber   FOREIGN KEY (barber_id)
            REFERENCES users (user_id) ON UPDATE CASCADE ON DELETE SET NULL,
        CONSTRAINT fk_appointments_receptionist FOREIGN KEY (receptionist_id)
            REFERENCES users (user_id) ON UPDATE CASCADE ON DELETE SET NULL,
        CONSTRAINT ck_appointments_slot     CHECK (slot_end > slot_start),
        CONSTRAINT ck_appointments_duration CHECK (duration_minutes BETWEEN 15 AND 240),
        CONSTRAINT ck_appointments_price    CHECK (price >= 0),
        CONSTRAINT ck_appointments_status   CHECK (status IN ('booked', 'confirmed', 'arrived',
                                                              'completed', 'cancelled', 'no_show')),
        CONSTRAINT ck_appointments_source   CHECK (source IN ('site', 'phone', 'walk_in'))
    );

    -- 2.6 Визиты: открываются, когда клиент пришёл. Клиент определяется через запись.
    CREATE TABLE visits (
        visit_id          integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
        visit_number      varchar(30)  NOT NULL,
        appointment_id    integer      NOT NULL,
        receptionist_id   integer      NOT NULL,
        barber_id         integer,
        status            varchar(20)  NOT NULL DEFAULT 'new',
        opened_at         timestamptz  NOT NULL DEFAULT now(),
        closed_at         timestamptz,
        CONSTRAINT fk_visits_appointment FOREIGN KEY (appointment_id)
            REFERENCES appointments (appointment_id) ON UPDATE CASCADE ON DELETE RESTRICT,
        CONSTRAINT fk_visits_receptionist FOREIGN KEY (receptionist_id)
            REFERENCES users (user_id) ON UPDATE CASCADE ON DELETE RESTRICT,
        CONSTRAINT fk_visits_barber      FOREIGN KEY (barber_id)
            REFERENCES users (user_id) ON UPDATE CASCADE ON DELETE RESTRICT,
        CONSTRAINT uq_visits_number      UNIQUE (visit_number),
        CONSTRAINT uq_visits_appointment UNIQUE (appointment_id),  -- связь 1:1 с записью
        CONSTRAINT ck_visits_number      CHECK (visit_number ~ '^ВЗ-[0-9]{4}-[0-9]{5}$'),
        CONSTRAINT ck_visits_status      CHECK (status IN ('new', 'in_progress', 'completed', 'paid', 'cancelled')),
        CONSTRAINT ck_visits_dates       CHECK (closed_at IS NULL OR closed_at >= opened_at)
    );

    -- 2.7 Услуги визита (M:M visits - services)
    CREATE TABLE visit_services (
        visit_service_id   integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
        visit_id           integer       NOT NULL,
        service_id         integer       NOT NULL,
        quantity           decimal(10,2) NOT NULL DEFAULT 1,
        price              decimal(12,2) NOT NULL,
        discount_percent   decimal(5,2)  NOT NULL DEFAULT 0,
        status             varchar(20)   NOT NULL DEFAULT 'planned',
        CONSTRAINT fk_vs_visit   FOREIGN KEY (visit_id)
            REFERENCES visits (visit_id) ON UPDATE CASCADE ON DELETE CASCADE,
        CONSTRAINT fk_vs_service FOREIGN KEY (service_id)
            REFERENCES services (service_id) ON UPDATE CASCADE ON DELETE RESTRICT,
        CONSTRAINT uq_vs_line    UNIQUE (visit_id, service_id),
        CONSTRAINT ck_vs_quantity CHECK (quantity > 0),
        CONSTRAINT ck_vs_price    CHECK (price >= 0),
        CONSTRAINT ck_vs_discount CHECK (discount_percent BETWEEN 0 AND 100),
        CONSTRAINT ck_vs_status   CHECK (status IN ('planned', 'done', 'cancelled'))
    );

    -- 2.8 Товары визита (M:M visits - products)
    CREATE TABLE visit_products (
        visit_product_id integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
        visit_id         integer       NOT NULL,
        product_id       integer       NOT NULL,
        quantity         decimal(10,2) NOT NULL,
        price            decimal(12,2) NOT NULL,
        batch            varchar(50)   NOT NULL DEFAULT '',
        status           varchar(20)   NOT NULL DEFAULT 'planned',
        CONSTRAINT fk_vp_visit   FOREIGN KEY (visit_id)
            REFERENCES visits (visit_id) ON UPDATE CASCADE ON DELETE CASCADE,
        CONSTRAINT fk_vp_product FOREIGN KEY (product_id)
            REFERENCES products (product_id) ON UPDATE CASCADE ON DELETE RESTRICT,
        CONSTRAINT uq_vp_line    UNIQUE (visit_id, product_id, batch),
        CONSTRAINT ck_vp_quantity CHECK (quantity > 0),
        CONSTRAINT ck_vp_price    CHECK (price >= 0),
        CONSTRAINT ck_vp_status   CHECK (status IN ('planned', 'issued'))
    );

    -- 2.9 Счета. Клиент определяется через визит.
    CREATE TABLE invoices (
        invoice_id      integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
        invoice_number  varchar(30)   NOT NULL,
        visit_id        integer       NOT NULL,
        amount          decimal(12,2) NOT NULL,
        status          varchar(20)   NOT NULL DEFAULT 'unpaid',
        issued_at       timestamptz   NOT NULL DEFAULT now(),
        CONSTRAINT fk_invoices_visit FOREIGN KEY (visit_id)
            REFERENCES visits (visit_id) ON UPDATE CASCADE ON DELETE RESTRICT,
        CONSTRAINT uq_invoices_number UNIQUE (invoice_number),
        CONSTRAINT ck_invoices_number CHECK (invoice_number ~ '^СЧ-[0-9]{4}-[0-9]{5}$'),
        CONSTRAINT ck_invoices_status CHECK (status IN ('unpaid', 'partially_paid', 'paid', 'cancelled')),
        CONSTRAINT ck_invoices_amount CHECK (amount >= 0)
    );

    -- 2.10 Платежи (1:M к счёту — возможна частичная оплата)
    CREATE TABLE payments (
        payment_id  integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
        invoice_id  integer       NOT NULL,
        amount      decimal(12,2) NOT NULL,
        method      varchar(15)   NOT NULL,
        is_refund   boolean       NOT NULL DEFAULT false,
        paid_at     timestamptz   NOT NULL DEFAULT now(),
        CONSTRAINT fk_pay_invoice FOREIGN KEY (invoice_id)
            REFERENCES invoices (invoice_id) ON UPDATE CASCADE ON DELETE RESTRICT,
        CONSTRAINT ck_pay_method  CHECK (method IN ('cash', 'card', 'online')),
        CONSTRAINT ck_pay_amount  CHECK (amount > 0)
    );

    -- 2.11 Отзывы клиентов о визите
    CREATE TABLE reviews (
        review_id   integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
        visit_id    integer       NOT NULL,
        rating      smallint      NOT NULL DEFAULT 5,
        comment     varchar(1000),
        response    varchar(1000),
        status      varchar(15)   NOT NULL DEFAULT 'published',
        created_at  timestamptz   NOT NULL DEFAULT now(),
        CONSTRAINT fk_reviews_visit FOREIGN KEY (visit_id)
            REFERENCES visits (visit_id) ON UPDATE CASCADE ON DELETE RESTRICT,
        CONSTRAINT uq_reviews_visit UNIQUE (visit_id),
        CONSTRAINT ck_reviews_rating CHECK (rating BETWEEN 1 AND 5),
        CONSTRAINT ck_reviews_status CHECK (status IN ('published', 'hidden'))
    );

    -- 2.12 Движения склада
    CREATE TABLE stock_moves (
        stock_move_id  integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
        product_id     integer       NOT NULL,
        visit_id       integer,
        move_type      varchar(10)   NOT NULL,
        quantity       decimal(10,2) NOT NULL,
        batch          varchar(50)   NOT NULL,
        storage_cell   varchar(20),
        performed_by   integer       NOT NULL,
        moved_at       timestamptz   NOT NULL DEFAULT now(),
        CONSTRAINT fk_sm_product      FOREIGN KEY (product_id)
            REFERENCES products (product_id) ON UPDATE CASCADE ON DELETE RESTRICT,
        CONSTRAINT fk_sm_visit        FOREIGN KEY (visit_id)
            REFERENCES visits (visit_id) ON UPDATE CASCADE ON DELETE RESTRICT,
        CONSTRAINT fk_sm_performed_by FOREIGN KEY (performed_by)
            REFERENCES users (user_id) ON UPDATE CASCADE ON DELETE RESTRICT,
        CONSTRAINT ck_sm_move_type    CHECK (move_type IN ('receipt', 'reserve', 'issue', 'return', 'write_off')),
        CONSTRAINT ck_sm_quantity     CHECK (quantity > 0),
        CONSTRAINT ck_sm_cell         CHECK (storage_cell IS NULL OR storage_cell ~ '^[A-Z]-[0-9]{2}-[0-9]{2}$'),
        CONSTRAINT ck_sm_visit        CHECK (move_type NOT IN ('reserve', 'issue', 'return') OR visit_id IS NOT NULL),
        CONSTRAINT ck_sm_receipt_cell CHECK (move_type <> 'receipt' OR storage_cell IS NOT NULL)
    );

    -- 2.13 Заявки на запись с сайта (без регистрации)
    CREATE TABLE booking_requests (
        request_id    integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
        client_name   varchar(150)  NOT NULL,
        phone         varchar(20)   NOT NULL,
        email         varchar(120),
        service_id    integer,
        barber_id     integer,
        desired_at    timestamptz   NOT NULL,
        comment       varchar(500),
        status        varchar(20)   NOT NULL DEFAULT 'new',
        created_at    timestamptz   NOT NULL DEFAULT now(),
        processed_by  integer,
        processed_at  timestamptz,
        CONSTRAINT fk_br_service   FOREIGN KEY (service_id)
            REFERENCES services (service_id) ON UPDATE CASCADE ON DELETE SET NULL,
        CONSTRAINT fk_br_barber    FOREIGN KEY (barber_id)
            REFERENCES users (user_id) ON UPDATE CASCADE ON DELETE SET NULL,
        CONSTRAINT fk_br_processor FOREIGN KEY (processed_by)
            REFERENCES users (user_id) ON UPDATE CASCADE ON DELETE SET NULL,
        CONSTRAINT ck_br_name      CHECK (length(trim(client_name)) >= 2),
        CONSTRAINT ck_br_phone     CHECK (phone ~ '^\+7[0-9]{10}$'),
        CONSTRAINT ck_br_status    CHECK (status IN ('new', 'processing', 'done', 'rejected')),
        CONSTRAINT ck_br_processed CHECK (status IN ('new', 'processing')
                                          OR (processed_by IS NOT NULL AND processed_at IS NOT NULL))
    );

    -- 2.14 Refresh-токены (в базе лежит только SHA-256 токена)
    CREATE TABLE refresh_tokens (
        refresh_token_id  integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
        user_id           integer      NOT NULL,
        token_hash        varchar(64)  NOT NULL,
        expires_at        timestamptz  NOT NULL,
        created_at        timestamptz  NOT NULL DEFAULT now(),
        CONSTRAINT fk_refresh_tokens_user FOREIGN KEY (user_id)
            REFERENCES users (user_id) ON UPDATE CASCADE ON DELETE CASCADE,
        CONSTRAINT uq_refresh_tokens_hash UNIQUE (token_hash)
    );

    -- 2.15 Аудит-лог (пишут триггеры и сервер при входе/выходе)
    CREATE TABLE audit_log (
        audit_id      integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
        user_id       integer,
        action        varchar(50)  NOT NULL,
        object_table  varchar(50)  NOT NULL,
        object_id     integer,
        before_data   text,
        after_data    text,
        ip_address    varchar(45),
        user_agent    varchar(255),
        created_at    timestamptz  NOT NULL DEFAULT now(),
        CONSTRAINT fk_audit_user FOREIGN KEY (user_id)
            REFERENCES users (user_id) ON UPDATE CASCADE ON DELETE SET NULL
    );

    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261208000000_Initial') THEN
    -- =====================================================================
    --  ИС барбершопа «BarberPro»
    --  Серверная логика базы данных (PostgreSQL 12+)
    --
    --  1. Функции
    --  2. Представления
    --  3. Хранимые процедуры (CRUD клиента и бизнес-операции)
    --  4. Триггеры
    -- =====================================================================

    -- =====================================================================
    -- 1. ФУНКЦИИ
    -- =====================================================================

    -- 1.1 Текущий пользователь приложения. Сервер после входа выполняет
    --     SELECT set_config('app.user_id', '2', false)
    CREATE OR REPLACE FUNCTION fn_app_user_id() RETURNS integer
    LANGUAGE sql STABLE AS $$
        SELECT nullif(current_setting('app.user_id', true), '')::integer;
    $$;

    -- 1.2 Код роли пользователя
    CREATE OR REPLACE FUNCTION fn_user_role(p_user_id integer) RETURNS varchar
    LANGUAGE sql STABLE AS $$
        SELECT r.code
        FROM users u
        JOIN roles r ON r.role_id = u.role_id
        WHERE u.user_id = p_user_id;
    $$;

    -- 1.3 Итоговая сумма визита: услуги и товары, кроме отменённых
    CREATE OR REPLACE FUNCTION fn_visit_total(p_visit_id integer) RETURNS numeric
    LANGUAGE sql STABLE AS $$
        SELECT round(
            coalesce((SELECT sum(quantity * price * (1 - discount_percent / 100))
                      FROM visit_services
                      WHERE visit_id = p_visit_id AND status <> 'cancelled'), 0)
          + coalesce((SELECT sum(quantity * price)
                      FROM visit_products
                      WHERE visit_id = p_visit_id), 0), 2);
    $$;

    -- 1.4 Остаток товара на складе по партии:
    --     приход + возврат - выдача - списание
    CREATE OR REPLACE FUNCTION fn_stock_on_hand(p_product_id integer, p_batch varchar) RETURNS numeric
    LANGUAGE sql STABLE AS $$
        SELECT coalesce(sum(CASE WHEN move_type IN ('receipt', 'return')   THEN quantity
                                 WHEN move_type IN ('issue', 'write_off') THEN -quantity
                                 ELSE 0 END), 0)
        FROM stock_moves
        WHERE product_id = p_product_id AND batch = p_batch;
    $$;

    -- 1.5 Свободный остаток: остаток минус резерв, ещё не выданный в работу
    CREATE OR REPLACE FUNCTION fn_stock_available(p_product_id integer, p_batch varchar) RETURNS numeric
    LANGUAGE sql STABLE AS $$
        SELECT fn_stock_on_hand(p_product_id, p_batch)
             - coalesce((SELECT sum(greatest(reserved, 0))
                         FROM (SELECT sum(CASE move_type WHEN 'reserve' THEN quantity
                                                         WHEN 'issue'   THEN -quantity
                                                         ELSE 0 END) AS reserved
                               FROM stock_moves
                               WHERE product_id = p_product_id AND batch = p_batch
                                 AND visit_id IS NOT NULL
                               GROUP BY visit_id) t), 0);
    $$;

    -- 1.6 Оплачено по счёту с учётом возвратов
    CREATE OR REPLACE FUNCTION fn_invoice_paid(p_invoice_id integer) RETURNS numeric
    LANGUAGE sql STABLE AS $$
        SELECT coalesce(sum(CASE WHEN is_refund THEN -amount ELSE amount END), 0)
        FROM payments
        WHERE invoice_id = p_invoice_id;
    $$;

    -- =====================================================================
    -- 2. ПРЕДСТАВЛЕНИЯ
    -- =====================================================================

    -- 2.1 Сводка по визитам (клиент определяется через запись)
    CREATE OR REPLACE VIEW v_visits AS
    SELECT v.visit_id,
           v.visit_number,
           v.status,
           c.client_id,
           c.display_name                              AS client,
           c.phone,
           v.barber_id,
           b.full_name                                 AS barber,
           r.full_name                                 AS receptionist,
           fn_visit_total(v.visit_id)                  AS total_amount,
           i.invoice_number,
           i.status                                    AS invoice_status,
           coalesce((SELECT string_agg(s.name, ', ' ORDER BY s.name)
                     FROM visit_services vs
                     JOIN services s ON s.service_id = vs.service_id
                     WHERE vs.visit_id = v.visit_id AND vs.status <> 'cancelled'), '') AS services_summary,
           v.opened_at,
           v.closed_at
    FROM visits v
    JOIN appointments a ON a.appointment_id = v.appointment_id
    JOIN clients c      ON c.client_id = a.client_id
    JOIN users r        ON r.user_id = v.receptionist_id
    LEFT JOIN users b   ON b.user_id = v.barber_id
    LEFT JOIN invoices i ON i.visit_id = v.visit_id AND i.status <> 'cancelled';

    -- 2.2 Остатки склада по товару и партии
    CREATE OR REPLACE VIEW v_stock_balance AS
    SELECT p.product_id,
           p.article,
           p.name,
           sm.batch,
           max(sm.storage_cell)                          AS storage_cell,
           fn_stock_on_hand(p.product_id, sm.batch)      AS on_hand,
           fn_stock_on_hand(p.product_id, sm.batch)
             - fn_stock_available(p.product_id, sm.batch) AS reserved,
           fn_stock_available(p.product_id, sm.batch)    AS available
    FROM products p
    JOIN stock_moves sm ON sm.product_id = p.product_id
    GROUP BY p.product_id, p.article, p.name, sm.batch;

    -- 2.3 Товары, остаток которых ниже минимального запаса
    CREATE OR REPLACE VIEW v_products_below_min AS
    SELECT p.product_id,
           p.article,
           p.name,
           p.min_stock,
           coalesce(sum(b.on_hand), 0)               AS on_hand,
           p.min_stock - coalesce(sum(b.on_hand), 0) AS to_order
    FROM products p
    LEFT JOIN v_stock_balance b ON b.product_id = p.product_id
    GROUP BY p.product_id, p.article, p.name, p.min_stock
    HAVING coalesce(sum(b.on_hand), 0) < p.min_stock;

    -- 2.4 Счета: сумма, оплачено, долг
    CREATE OR REPLACE VIEW v_invoices AS
    SELECT i.invoice_id,
           i.invoice_number,
           v.visit_number,
           v.client,
           i.amount,
           fn_invoice_paid(i.invoice_id)            AS paid,
           i.amount - fn_invoice_paid(i.invoice_id) AS debt,
           i.status,
           i.issued_at
    FROM invoices i
    JOIN v_visits v ON v.visit_id = i.visit_id;

    -- 2.5 Загрузка барберов: активные и завершённые визиты, выручка
    CREATE OR REPLACE VIEW v_barber_workload AS
    SELECT u.user_id                                        AS barber_id,
           u.full_name                                      AS barber,
           count(DISTINCT v.visit_id) FILTER
               (WHERE v.status IN ('new', 'in_progress'))   AS active_visits,
           count(DISTINCT v.visit_id) FILTER
               (WHERE v.status IN ('completed', 'paid'))     AS completed_visits,
           coalesce(sum(fn_visit_total(v.visit_id)) FILTER
               (WHERE v.status IN ('completed', 'paid')), 0) AS revenue
    FROM users u
    JOIN roles r ON r.role_id = u.role_id AND r.code = 'barber'
    LEFT JOIN visits v ON v.barber_id = u.user_id
    GROUP BY u.user_id, u.full_name;

    -- ---------- представления для сервиса статистики ----------

    -- 2.6 Сводка «в одну строку»
    CREATE OR REPLACE VIEW v_stats_summary AS
    SELECT (SELECT count(*) FROM clients WHERE deleted_at IS NULL)                       AS clients,
           (SELECT count(*) FROM users WHERE deleted_at IS NULL)                         AS users,
           (SELECT count(*) FROM visits WHERE status IN ('new', 'in_progress'))          AS active_visits,
           (SELECT coalesce(sum(debt), 0) FROM v_invoices WHERE status <> 'cancelled')   AS total_debt;

    -- 2.7 Количество визитов по статусам
    CREATE OR REPLACE VIEW v_visit_status_counts AS
    SELECT status, count(*) AS visits
    FROM visits
    GROUP BY status;

    -- 2.8 Выручка и возвраты по месяцам
    CREATE OR REPLACE VIEW v_revenue_by_month AS
    SELECT date_trunc('month', p.paid_at)::date                       AS month,
           coalesce(sum(CASE WHEN p.is_refund THEN 0 ELSE p.amount END), 0) AS income,
           coalesce(sum(CASE WHEN p.is_refund THEN p.amount ELSE 0 END), 0) AS refunds
    FROM payments p
    GROUP BY date_trunc('month', p.paid_at);

    -- 2.9 Пользователи: всего, активные, заблокированные, удалённые
    CREATE OR REPLACE VIEW v_stats_users AS
    SELECT count(*)                                                         AS total,
           count(*) FILTER (WHERE deleted_at IS NULL AND NOT is_blocked
                            AND (created_at >= now() - interval '30 days'
                                 OR user_id IN (SELECT DISTINCT user_id FROM audit_log
                                                WHERE action = 'LOGIN'
                                                  AND created_at >= now() - interval '30 days'))) AS active,
           count(*) FILTER (WHERE deleted_at IS NULL AND is_blocked)        AS blocked,
           count(*) FILTER (WHERE deleted_at IS NOT NULL)                   AS deleted
    FROM users;

    -- 2.10 Пользователи по ролям
    CREATE OR REPLACE VIEW v_stats_users_by_role AS
    SELECT r.role_id, r.name AS role, count(u.user_id) AS users
    FROM roles r
    LEFT JOIN users u ON u.role_id = r.role_id AND u.deleted_at IS NULL
    GROUP BY r.role_id, r.name;

    -- 2.11 Регистрации (пользователи) по месяцам
    CREATE OR REPLACE VIEW v_stats_registrations_by_month AS
    SELECT date_trunc('month', u.created_at)::date AS month, count(*) AS users
    FROM users u
    GROUP BY date_trunc('month', u.created_at);

    -- 2.12 Новые клиенты и визиты по месяцам
    CREATE OR REPLACE VIEW v_stats_new_by_month AS
    SELECT date_trunc('month', d.m)::date AS month,
           coalesce(c.clients, 0)         AS clients,
           coalesce(v.visits, 0)          AS visits
    FROM (SELECT created_at AS m FROM clients UNION ALL SELECT opened_at FROM visits) d
    LEFT JOIN (SELECT date_trunc('month', created_at) AS m, count(*) AS clients FROM clients GROUP BY 1) c ON c.m = date_trunc('month', d.m)
    LEFT JOIN (SELECT date_trunc('month', opened_at) AS m, count(*) AS visits FROM visits GROUP BY 1) v ON v.m = date_trunc('month', d.m)
    GROUP BY date_trunc('month', d.m), c.clients, v.visits;

    -- 2.13 Средняя длительность визита по месяцам
    CREATE OR REPLACE VIEW v_stats_visit_duration_by_month AS
    SELECT date_trunc('month', v.closed_at)::date AS month,
           count(*)                               AS closed,
           round(avg(extract(epoch FROM (v.closed_at - v.opened_at)) / 60), 1) AS avg_minutes
    FROM visits v
    WHERE v.closed_at IS NOT NULL
    GROUP BY date_trunc('month', v.closed_at);

    -- 2.14 Топ услуг
    CREATE OR REPLACE VIEW v_stats_top_services AS
    SELECT s.name,
           count(*)                                                       AS times,
           round(sum(vs.quantity * vs.price * (1 - vs.discount_percent / 100)), 2) AS revenue
    FROM visit_services vs
    JOIN services s ON s.service_id = vs.service_id
    JOIN visits v   ON v.visit_id = vs.visit_id
    WHERE vs.status <> 'cancelled' AND v.status IN ('completed', 'paid')
    GROUP BY s.name;

    -- 2.15 Топ товаров
    CREATE OR REPLACE VIEW v_stats_top_products AS
    SELECT p.article, p.name, p.unit, coalesce(sum(vp.quantity), 0) AS used
    FROM products p
    LEFT JOIN visit_products vp ON vp.product_id = p.product_id
    GROUP BY p.article, p.name, p.unit;

    -- 2.16 Безопасность по дням
    CREATE OR REPLACE VIEW v_stats_security_by_day AS
    SELECT (a.created_at AT TIME ZONE 'Europe/Moscow')::date                       AS day,
           count(*) FILTER (WHERE a.action = 'LOGIN')                              AS logins,
           count(*) FILTER (WHERE a.action = 'LOGIN_FAILED')                       AS failed,
           count(*) FILTER (WHERE a.action IN ('ACCESS_DENIED', 'UNAUTHORIZED'))   AS denied,
           count(*) FILTER (WHERE a.action = 'NOT_FOUND')                          AS not_found
    FROM audit_log a
    GROUP BY (a.created_at AT TIME ZONE 'Europe/Moscow')::date;

    -- 2.17 Подозрительные IP (много неудачных входов)
    CREATE OR REPLACE VIEW v_stats_suspicious_ips AS
    SELECT coalesce(ip_address, '—')                  AS ip,
           count(*)                                   AS attempts,
           max(created_at)                            AS last_at
    FROM audit_log
    WHERE action IN ('LOGIN_FAILED', 'LOGIN_BLOCKED', 'UNAUTHORIZED', 'ACCESS_DENIED')
      AND ip_address IS NOT NULL
    GROUP BY ip_address
    HAVING count(*) >= 3;

    -- =====================================================================
    -- 3. ХРАНИМЫЕ ПРОЦЕДУРЫ
    -- =====================================================================

    -- ---------- CRUD клиентов ----------

    -- 3.1 Добавление клиента. Идентификатор возвращается через p_client_id.
    CREATE OR REPLACE PROCEDURE sp_client_add(
        p_display_name varchar,
        p_phone        varchar,
        p_email        varchar DEFAULT NULL,
        p_birth_date   date    DEFAULT NULL,
        p_notes        varchar DEFAULT NULL,
        INOUT p_client_id integer DEFAULT NULL)
    LANGUAGE plpgsql AS $$
    BEGIN
        IF EXISTS (SELECT 1 FROM clients WHERE phone = p_phone) THEN
            RAISE EXCEPTION 'Клиент с телефоном % уже зарегистрирован', p_phone;
        END IF;

        INSERT INTO clients (display_name, phone, email, birth_date, notes)
        VALUES (trim(p_display_name), p_phone, p_email, p_birth_date, p_notes)
        RETURNING client_id INTO p_client_id;
    END;
    $$;

    -- 3.2 Изменение данных клиента. NULL — поле не меняется.
    CREATE OR REPLACE PROCEDURE sp_client_update(
        p_client_id    integer,
        p_display_name varchar DEFAULT NULL,
        p_phone        varchar DEFAULT NULL,
        p_email        varchar DEFAULT NULL,
        p_birth_date   date    DEFAULT NULL,
        p_notes        varchar DEFAULT NULL)
    LANGUAGE plpgsql AS $$
    BEGIN
        UPDATE clients
           SET display_name = coalesce(trim(p_display_name), display_name),
               phone        = coalesce(p_phone, phone),
               email        = coalesce(p_email, email),
               birth_date   = coalesce(p_birth_date, birth_date),
               notes        = coalesce(p_notes, notes)
         WHERE client_id = p_client_id;

        IF NOT FOUND THEN
            RAISE EXCEPTION 'Клиент % не найден', p_client_id;
        END IF;
    END;
    $$;

    -- 3.3 Удаление клиента навсегда. Клиента с записями удалить нельзя.
    CREATE OR REPLACE PROCEDURE sp_client_delete(p_client_id integer)
    LANGUAGE plpgsql AS $$
    BEGIN
        IF EXISTS (SELECT 1 FROM appointments WHERE client_id = p_client_id) THEN
            RAISE EXCEPTION 'Клиента % удалить нельзя: за ним числятся записи и визиты', p_client_id;
        END IF;

        DELETE FROM clients WHERE client_id = p_client_id;

        IF NOT FOUND THEN
            RAISE EXCEPTION 'Клиент % не найден', p_client_id;
        END IF;
    END;
    $$;

    -- ---------- Бизнес-операции ----------

    -- 3.4 Открытие визита по записи. Номер визита формируется автоматически.
    CREATE OR REPLACE PROCEDURE sp_open_visit(
        p_appointment_id  integer,
        p_receptionist_id integer,
        INOUT p_visit_id  integer DEFAULT NULL)
    LANGUAGE plpgsql AS $$
    DECLARE
        v_status varchar;
        v_barber integer;
        v_year   text := to_char(now(), 'YYYY');
        v_next   integer;
    BEGIN
        SELECT status, barber_id INTO v_status, v_barber
        FROM appointments WHERE appointment_id = p_appointment_id FOR UPDATE;

        IF v_status IS NULL THEN
            RAISE EXCEPTION 'Запись % не найдена', p_appointment_id;
        END IF;
        IF v_status IN ('cancelled', 'no_show') THEN
            RAISE EXCEPTION 'По записи в статусе % визит не открывается', v_status;
        END IF;
        IF EXISTS (SELECT 1 FROM visits WHERE appointment_id = p_appointment_id) THEN
            RAISE EXCEPTION 'По записи % визит уже открыт', p_appointment_id;
        END IF;

        UPDATE appointments
           SET status = 'arrived', receptionist_id = p_receptionist_id
         WHERE appointment_id = p_appointment_id;

        SELECT coalesce(max(right(visit_number, 5)::integer), 0) + 1 INTO v_next
        FROM visits
        WHERE visit_number LIKE 'ВЗ-' || v_year || '-%';

        INSERT INTO visits (visit_number, appointment_id, receptionist_id, barber_id)
        VALUES ('ВЗ-' || v_year || '-' || lpad(v_next::text, 5, '0'),
                p_appointment_id, p_receptionist_id, v_barber)
        RETURNING visit_id INTO p_visit_id;
    END;
    $$;

    -- 3.5 Назначение барбера на визит
    CREATE OR REPLACE PROCEDURE sp_assign_barber(p_visit_id integer, p_barber_id integer)
    LANGUAGE plpgsql AS $$
    DECLARE
        v_status varchar;
    BEGIN
        SELECT status INTO v_status FROM visits WHERE visit_id = p_visit_id FOR UPDATE;
        IF v_status IS NULL THEN
            RAISE EXCEPTION 'Визит % не найден', p_visit_id;
        END IF;
        IF v_status IN ('completed', 'paid', 'cancelled') THEN
            RAISE EXCEPTION 'В визит в статусе % барбера уже не назначить', v_status;
        END IF;

        UPDATE visits SET barber_id = p_barber_id WHERE visit_id = p_visit_id;
    END;
    $$;

    -- 3.6 Выдача товара со склада в работу. Остаток проверяет триггер склада.
    CREATE OR REPLACE PROCEDURE sp_issue_product(
        p_visit_id   integer,
        p_product_id integer,
        p_batch      varchar,
        p_quantity   numeric,
        p_user_id    integer)
    LANGUAGE plpgsql AS $$
    BEGIN
        INSERT INTO stock_moves (product_id, visit_id, move_type, quantity, batch, performed_by)
        VALUES (p_product_id, p_visit_id, 'issue', p_quantity, p_batch, p_user_id);

        UPDATE visit_products
           SET status = 'issued'
         WHERE visit_id = p_visit_id AND product_id = p_product_id
           AND status <> 'issued';
    END;
    $$;

    -- 3.7 Регистрация платежа или возврата по счёту.
    CREATE OR REPLACE PROCEDURE sp_register_payment(
        p_invoice_id integer,
        p_amount     numeric,
        p_method     varchar,
        p_is_refund  boolean DEFAULT false)
    LANGUAGE plpgsql AS $$
    DECLARE
        v_visit integer;
        v_amount numeric;
        v_paid   numeric;
    BEGIN
        SELECT visit_id, amount INTO v_visit, v_amount
        FROM invoices WHERE invoice_id = p_invoice_id FOR UPDATE;

        IF v_visit IS NULL THEN
            RAISE EXCEPTION 'Счёт % не найден', p_invoice_id;
        END IF;

        INSERT INTO payments (invoice_id, amount, method, is_refund)
        VALUES (p_invoice_id, p_amount, p_method, p_is_refund);

        v_paid := fn_invoice_paid(p_invoice_id);

        -- полностью оплаченный счёт закрывает визит
        IF NOT p_is_refund AND v_paid >= v_amount THEN
            UPDATE visits
               SET status = 'paid', closed_at = coalesce(closed_at, now())
             WHERE visit_id = v_visit AND status = 'completed';
        END IF;
    END;
    $$;

    -- 3.8 Закрытие визита: выставление счёта и перевод в статус completed.
    CREATE OR REPLACE PROCEDURE sp_close_visit(p_visit_id integer)
    LANGUAGE plpgsql AS $$
    DECLARE
        v_status      varchar;
        v_appointment integer;
        v_total       numeric;
        v_year        text := to_char(now(), 'YYYY');
        v_next        integer;
    BEGIN
        SELECT status, appointment_id INTO v_status, v_appointment
        FROM visits WHERE visit_id = p_visit_id FOR UPDATE;

        IF v_status IS NULL THEN
            RAISE EXCEPTION 'Визит % не найден', p_visit_id;
        END IF;
        IF v_status NOT IN ('new', 'in_progress') THEN
            RAISE EXCEPTION 'Закрыть можно только визит в работе (сейчас: %)', v_status;
        END IF;

        IF NOT EXISTS (SELECT 1 FROM invoices
                       WHERE visit_id = p_visit_id AND status <> 'cancelled') THEN
            v_total := fn_visit_total(p_visit_id);
            IF v_total <= 0 THEN
                RAISE EXCEPTION 'Сумма визита равна нулю: счёт не может быть выставлен';
            END IF;

            SELECT coalesce(max(right(invoice_number, 5)::integer), 0) + 1 INTO v_next
            FROM invoices
            WHERE invoice_number LIKE 'СЧ-' || v_year || '-%';

            INSERT INTO invoices (invoice_number, visit_id, amount)
            VALUES ('СЧ-' || v_year || '-' || lpad(v_next::text, 5, '0'), p_visit_id, v_total);
        END IF;

        UPDATE visits SET status = 'completed' WHERE visit_id = p_visit_id;
        UPDATE appointments SET status = 'completed' WHERE appointment_id = v_appointment;
    END;
    $$;

    -- =====================================================================
    -- 4. ТРИГГЕРЫ
    -- =====================================================================

    -- 4.1 Визиты: роли ответственных и жизненный цикл статусов
    CREATE OR REPLACE FUNCTION trg_visits_guard() RETURNS trigger
    LANGUAGE plpgsql AS $$
    DECLARE
        v_allowed text[];
    BEGIN
        IF fn_user_role(NEW.receptionist_id) IS DISTINCT FROM 'receptionist' THEN
            RAISE EXCEPTION 'Ответственным за визит может быть только администратор приёмной';
        END IF;
        IF NEW.barber_id IS NOT NULL AND fn_user_role(NEW.barber_id) IS DISTINCT FROM 'barber' THEN
            RAISE EXCEPTION 'Исполнителем визита может быть только пользователь с ролью «Барбер»';
        END IF;

        IF TG_OP = 'INSERT' THEN
            IF NEW.status <> 'new' THEN
                RAISE EXCEPTION 'Визит создаётся в статусе new';
            END IF;
            RETURN NEW;
        END IF;

        IF OLD.status IN ('paid', 'cancelled') THEN
            RAISE EXCEPTION 'Визит % в статусе % не изменяется', OLD.visit_number, OLD.status;
        END IF;

        IF NEW.status <> OLD.status THEN
            v_allowed := CASE OLD.status
                WHEN 'new'         THEN ARRAY['in_progress', 'cancelled']
                WHEN 'in_progress' THEN ARRAY['completed', 'cancelled']
                WHEN 'completed'   THEN ARRAY['paid']
            END;
            IF NOT (NEW.status = ANY (v_allowed)) THEN
                RAISE EXCEPTION 'Недопустимый переход статуса визита: % -> %', OLD.status, NEW.status;
            END IF;

            IF NEW.status = 'completed' AND NEW.closed_at IS NULL THEN
                NEW.closed_at := now();
            END IF;
            IF NEW.status = 'paid' AND NEW.closed_at IS NULL THEN
                NEW.closed_at := now();
            END IF;
        END IF;

        RETURN NEW;
    END;
    $$;

    DROP TRIGGER IF EXISTS visits_guard ON visits;
    CREATE TRIGGER visits_guard
        BEFORE INSERT OR UPDATE ON visits
        FOR EACH ROW EXECUTE FUNCTION trg_visits_guard();

    -- 4.2 Записи: жизненный цикл статусов
    CREATE OR REPLACE FUNCTION trg_appointments_guard() RETURNS trigger
    LANGUAGE plpgsql AS $$
    DECLARE
        v_allowed text[];
    BEGIN
        IF TG_OP = 'INSERT' THEN
            IF NEW.status NOT IN ('booked', 'confirmed') THEN
                RAISE EXCEPTION 'Запись создаётся в статусе booked или confirmed';
            END IF;
            RETURN NEW;
        END IF;

        IF NEW.status <> OLD.status THEN
            v_allowed := CASE OLD.status
                WHEN 'booked'    THEN ARRAY['confirmed', 'arrived', 'cancelled', 'no_show']
                WHEN 'confirmed' THEN ARRAY['arrived', 'cancelled', 'no_show']
                WHEN 'arrived'   THEN ARRAY['completed', 'cancelled']
            END;
            IF NOT (NEW.status = ANY (v_allowed)) THEN
                RAISE EXCEPTION 'Недопустимый переход статуса записи: % -> %', OLD.status, NEW.status;
            END IF;
        END IF;

        RETURN NEW;
    END;
    $$;

    DROP TRIGGER IF EXISTS appointments_guard ON appointments;
    CREATE TRIGGER appointments_guard
        BEFORE INSERT OR UPDATE ON appointments
        FOR EACH ROW EXECUTE FUNCTION trg_appointments_guard();

    -- 4.3 Склад: запрет отрицательных остатков, возврат не больше выданного,
    --     выдача только товаров из визита
    CREATE OR REPLACE FUNCTION trg_stock_moves_guard() RETURNS trigger
    LANGUAGE plpgsql AS $$
    DECLARE
        v_on_hand   numeric;
        v_available numeric;
        v_issued    numeric;
    BEGIN
        IF fn_user_role(NEW.performed_by) NOT IN ('purchaser', 'admin') THEN
            RAISE EXCEPTION 'Складские операции выполняет закупщик';
        END IF;

        -- операции по одному товару выполняются строго по очереди
        PERFORM pg_advisory_xact_lock(NEW.product_id);

        v_on_hand   := fn_stock_on_hand(NEW.product_id, NEW.batch);
        v_available := fn_stock_available(NEW.product_id, NEW.batch);

        IF NEW.move_type = 'issue' AND v_on_hand < NEW.quantity THEN
            RAISE EXCEPTION 'Недостаточно остатка: партия %, на складе %, требуется %',
                NEW.batch, v_on_hand, NEW.quantity;
        END IF;

        IF NEW.move_type IN ('reserve', 'write_off') AND v_available < NEW.quantity THEN
            RAISE EXCEPTION 'Недостаточно свободного остатка: партия %, свободно %, требуется %',
                NEW.batch, v_available, NEW.quantity;
        END IF;

        IF NEW.move_type = 'return' THEN
            SELECT coalesce(sum(CASE move_type WHEN 'issue' THEN quantity ELSE -quantity END), 0)
              INTO v_issued
            FROM stock_moves
            WHERE visit_id = NEW.visit_id AND product_id = NEW.product_id
              AND batch = NEW.batch AND move_type IN ('issue', 'return');
            IF v_issued < NEW.quantity THEN
                RAISE EXCEPTION 'Возврат % превышает выданное в визит количество %', NEW.quantity, v_issued;
            END IF;
        END IF;

        IF NEW.move_type IN ('reserve', 'issue') AND NOT EXISTS (
            SELECT 1 FROM visit_products
            WHERE visit_id = NEW.visit_id AND product_id = NEW.product_id) THEN
            RAISE EXCEPTION 'Товар отсутствует в визите';
        END IF;

        RETURN NEW;
    END;
    $$;

    DROP TRIGGER IF EXISTS stock_moves_guard ON stock_moves;
    CREATE TRIGGER stock_moves_guard
        BEFORE INSERT ON stock_moves
        FOR EACH ROW EXECUTE FUNCTION trg_stock_moves_guard();

    -- 4.4 Проведённые документы (движения склада, платежи) не редактируются
    --     и не удаляются: исправления вносятся сторнирующей записью
    CREATE OR REPLACE FUNCTION trg_immutable() RETURNS trigger
    LANGUAGE plpgsql AS $$
    BEGIN
        RAISE EXCEPTION 'Таблица %: проведённые записи не изменяются и не удаляются', TG_TABLE_NAME;
    END;
    $$;

    DROP TRIGGER IF EXISTS stock_moves_immutable ON stock_moves;
    CREATE TRIGGER stock_moves_immutable
        BEFORE UPDATE OR DELETE ON stock_moves
        FOR EACH ROW EXECUTE FUNCTION trg_immutable();

    DROP TRIGGER IF EXISTS payments_immutable ON payments;
    CREATE TRIGGER payments_immutable
        BEFORE UPDATE OR DELETE ON payments
        FOR EACH ROW EXECUTE FUNCTION trg_immutable();

    -- 4.5 Платежи: запрет переплаты и возврата сверх оплаченного,
    --     автоматический пересчёт статуса счёта
    CREATE OR REPLACE FUNCTION trg_payments_guard() RETURNS trigger
    LANGUAGE plpgsql AS $$
    DECLARE
        v_amount numeric;
        v_status varchar;
        v_paid   numeric;
    BEGIN
        SELECT amount, status INTO v_amount, v_status
        FROM invoices WHERE invoice_id = NEW.invoice_id FOR UPDATE;

        v_paid := fn_invoice_paid(NEW.invoice_id);

        IF TG_WHEN = 'BEFORE' THEN
            IF v_status = 'cancelled' THEN
                RAISE EXCEPTION 'Счёт отменён: платежи по нему не принимаются';
            END IF;
            IF NOT NEW.is_refund AND v_paid + NEW.amount > v_amount THEN
                RAISE EXCEPTION 'Переплата: к оплате %, уже внесено %, платёж %', v_amount, v_paid, NEW.amount;
            END IF;
            IF NEW.is_refund AND NEW.amount > v_paid THEN
                RAISE EXCEPTION 'Возврат % превышает оплаченную сумму %', NEW.amount, v_paid;
            END IF;
            RETURN NEW;
        END IF;

        -- AFTER INSERT: новый статус счёта
        UPDATE invoices
           SET status = CASE WHEN v_paid <= 0        THEN 'unpaid'
                             WHEN v_paid < v_amount  THEN 'partially_paid'
                             ELSE 'paid' END
         WHERE invoice_id = NEW.invoice_id;
        RETURN NULL;
    END;
    $$;

    DROP TRIGGER IF EXISTS payments_check ON payments;
    CREATE TRIGGER payments_check
        BEFORE INSERT ON payments
        FOR EACH ROW EXECUTE FUNCTION trg_payments_guard();

    DROP TRIGGER IF EXISTS payments_status ON payments;
    CREATE TRIGGER payments_status
        AFTER INSERT ON payments
        FOR EACH ROW EXECUTE FUNCTION trg_payments_guard();

    -- 4.6 Отзыв можно оставить только по завершённому визиту
    CREATE OR REPLACE FUNCTION trg_reviews_guard() RETURNS trigger
    LANGUAGE plpgsql AS $$
    DECLARE
        v_status varchar;
    BEGIN
        SELECT status INTO v_status FROM visits WHERE visit_id = NEW.visit_id;
        IF v_status NOT IN ('completed', 'paid') THEN
            RAISE EXCEPTION 'Отзыв можно оставить только по завершённому визиту (сейчас: %)', v_status;
        END IF;
        RETURN NEW;
    END;
    $$;

    DROP TRIGGER IF EXISTS reviews_guard ON reviews;
    CREATE TRIGGER reviews_guard
        BEFORE INSERT ON reviews
        FOR EACH ROW EXECUTE FUNCTION trg_reviews_guard();

    -- 4.7 Аудит: кто, что и когда изменил; состояние записи до и после
    CREATE OR REPLACE FUNCTION trg_audit() RETURNS trigger
    LANGUAGE plpgsql AS $$
    DECLARE
        v_before jsonb := CASE WHEN TG_OP IN ('UPDATE', 'DELETE') THEN to_jsonb(OLD) END;
        v_after  jsonb := CASE WHEN TG_OP IN ('INSERT', 'UPDATE') THEN to_jsonb(NEW) END;
    BEGIN
        INSERT INTO audit_log (user_id, action, object_table, object_id, before_data, after_data)
        VALUES (fn_app_user_id(), TG_OP, TG_TABLE_NAME,
                (coalesce(v_after, v_before) ->> TG_ARGV[0])::integer,
                v_before::text, v_after::text);
        RETURN NULL;
    END;
    $$;

    DROP TRIGGER IF EXISTS audit_clients ON clients;
    CREATE TRIGGER audit_clients AFTER INSERT OR UPDATE OR DELETE ON clients
        FOR EACH ROW EXECUTE FUNCTION trg_audit('client_id');

    DROP TRIGGER IF EXISTS audit_appointments ON appointments;
    CREATE TRIGGER audit_appointments AFTER INSERT OR UPDATE OR DELETE ON appointments
        FOR EACH ROW EXECUTE FUNCTION trg_audit('appointment_id');

    DROP TRIGGER IF EXISTS audit_visits ON visits;
    CREATE TRIGGER audit_visits AFTER INSERT OR UPDATE OR DELETE ON visits
        FOR EACH ROW EXECUTE FUNCTION trg_audit('visit_id');

    DROP TRIGGER IF EXISTS audit_invoices ON invoices;
    CREATE TRIGGER audit_invoices AFTER INSERT OR UPDATE OR DELETE ON invoices
        FOR EACH ROW EXECUTE FUNCTION trg_audit('invoice_id');

    DROP TRIGGER IF EXISTS audit_payments ON payments;
    CREATE TRIGGER audit_payments AFTER INSERT ON payments
        FOR EACH ROW EXECUTE FUNCTION trg_audit('payment_id');

    DROP TRIGGER IF EXISTS audit_stock_moves ON stock_moves;
    CREATE TRIGGER audit_stock_moves AFTER INSERT ON stock_moves
        FOR EACH ROW EXECUTE FUNCTION trg_audit('stock_move_id');

    DROP TRIGGER IF EXISTS audit_reviews ON reviews;
    CREATE TRIGGER audit_reviews AFTER INSERT OR UPDATE OR DELETE ON reviews
        FOR EACH ROW EXECUTE FUNCTION trg_audit('review_id');

    DROP TRIGGER IF EXISTS audit_booking_requests ON booking_requests;
    CREATE TRIGGER audit_booking_requests AFTER INSERT OR UPDATE OR DELETE ON booking_requests
        FOR EACH ROW EXECUTE FUNCTION trg_audit('request_id');

    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261208000000_Initial') THEN
    -- RLS без правил: на владельца таблиц (подключение Api) не действует,
    -- а всем остальным (например, ролям anon и authenticated в Supabase) закрывает доступ.
    -- Так база защищена от прямых запросов извне в обход приложения.
    ALTER TABLE roles             ENABLE ROW LEVEL SECURITY;
    ALTER TABLE users             ENABLE ROW LEVEL SECURITY;
    ALTER TABLE clients           ENABLE ROW LEVEL SECURITY;
    ALTER TABLE services          ENABLE ROW LEVEL SECURITY;
    ALTER TABLE products          ENABLE ROW LEVEL SECURITY;
    ALTER TABLE appointments      ENABLE ROW LEVEL SECURITY;
    ALTER TABLE visits            ENABLE ROW LEVEL SECURITY;
    ALTER TABLE visit_services    ENABLE ROW LEVEL SECURITY;
    ALTER TABLE visit_products    ENABLE ROW LEVEL SECURITY;
    ALTER TABLE invoices          ENABLE ROW LEVEL SECURITY;
    ALTER TABLE payments          ENABLE ROW LEVEL SECURITY;
    ALTER TABLE reviews           ENABLE ROW LEVEL SECURITY;
    ALTER TABLE stock_moves       ENABLE ROW LEVEL SECURITY;
    ALTER TABLE booking_requests  ENABLE ROW LEVEL SECURITY;
    ALTER TABLE refresh_tokens    ENABLE ROW LEVEL SECURITY;
    ALTER TABLE audit_log         ENABLE ROW LEVEL SECURITY;

    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "migration_id" = '20261208000000_Initial') THEN
    INSERT INTO "__EFMigrationsHistory" (migration_id, product_version)
    VALUES ('20261208000000_Initial', '10.0.15');
    END IF;
END $EF$;
COMMIT;

