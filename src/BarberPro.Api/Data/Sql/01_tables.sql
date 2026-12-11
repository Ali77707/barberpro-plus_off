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
