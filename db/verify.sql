-- =====================================================================
--  Проверочный сценарий серверной логики BarberPro
--  Запуск: psql -h localhost -p 5433 -U postgres -d barberpro_dev -f db/verify.sql
--
--  Сначала в транзакции выполняется обычный путь: клиент, визит,
--  выдача товара, закрытие визита и оплата. Затем 12 операций,
--  нарушающих бизнес-правила: каждая должна быть отклонена
--  процедурой, триггером или ограничением с понятным сообщением.
--  В конце транзакция откатывается, тестовые данные не меняются.
-- =====================================================================

\encoding UTF8
\set ON_ERROR_STOP off
\set VERBOSITY terse

BEGIN;


DO $$
DECLARE
    v_client  integer;
    v_visit   integer;
    v_invoice integer;
BEGIN
    -- 1.1 Добавление, изменение и удаление клиента
    CALL sp_client_add('Машезов Алибек Муаедович', '+79990000123',
                       'mashezov@example.ru', NULL, 'проверка', v_client);
    RAISE NOTICE 'OK  клиент добавлен, client_id = %', v_client;

    CALL sp_client_update(v_client, 'Машезов А. М.', NULL, NULL, NULL, 'изменён');
    RAISE NOTICE 'OK  клиент изменён';

    CALL sp_client_delete(v_client);
    RAISE NOTICE 'OK  клиент удалён';

    -- 1.2 Открытие визита по записи № 10 (статус booked)
    CALL sp_open_visit(10, 2, v_visit);
    RAISE NOTICE 'OK  визит открыт, visit_id = %, номер = %',
        v_visit, (SELECT visit_number FROM visits WHERE visit_id = v_visit);

    -- 1.3 Услуга и товар в визите
    INSERT INTO visit_services (visit_id, service_id, quantity, price)
    VALUES (v_visit, 1, 1, 1800);

    INSERT INTO visit_products (visit_id, product_id, quantity, price)
    VALUES (v_visit, 1, 1, 500);
    RAISE NOTICE 'OK  в визит добавлены услуга и товар';

    -- 1.4 Выдача товара со склада
    CALL sp_issue_product(v_visit, 1, 'П-2026-1001', 1, 4);
    RAISE NOTICE 'OK  товар выдан со склада';

    -- 1.5 Барбер приступил к работе, визит переведён в in_progress
    UPDATE visits SET status = 'in_progress' WHERE visit_id = v_visit;
    RAISE NOTICE 'OK  визит переведён в работу';

    -- 1.6 Закрытие визита и оплата счёта
    CALL sp_close_visit(v_visit);
    SELECT invoice_id INTO v_invoice
    FROM invoices WHERE visit_id = v_visit AND status <> 'cancelled';
    RAISE NOTICE 'OK  визит закрыт, выставлен счёт %',
        (SELECT invoice_number FROM invoices WHERE invoice_id = v_invoice);

    CALL sp_register_payment(v_invoice, 2300, 'card');
    RAISE NOTICE 'OK  оплата зарегистрирована, визит переведён в %',
        (SELECT status FROM visits WHERE visit_id = v_visit);
END;
$$;


-- 2.1 Повторный телефон клиента отклоняет процедура
DO $$
DECLARE v_id integer;
BEGIN
    CALL sp_client_add('Дубль Телефона', '+79035550101', NULL, NULL, NULL, v_id);
    RAISE NOTICE 'СБОЙ  повторный телефон принят';
EXCEPTION WHEN OTHERS THEN
    RAISE NOTICE 'ОТКАЗ 1/12  %', SQLERRM;
END;
$$;

-- 2.2 Клиента с записями удалить нельзя
DO $$
BEGIN
    CALL sp_client_delete(1);
    RAISE NOTICE 'СБОЙ  клиент с записями удалён';
EXCEPTION WHEN OTHERS THEN
    RAISE NOTICE 'ОТКАЗ 2/12  %', SQLERRM;
END;
$$;

-- 2.3 По отменённой записи визит не открывается
DO $$
DECLARE v_visit integer;
BEGIN
    CALL sp_open_visit(12, 2, v_visit);
    RAISE NOTICE 'СБОЙ  визит по отменённой записи открыт';
EXCEPTION WHEN OTHERS THEN
    RAISE NOTICE 'ОТКАЗ 3/12  %', SQLERRM;
END;
$$;

-- 2.4 Повторно открыть визит по той же записи нельзя
DO $$
DECLARE v_visit integer;
BEGIN
    CALL sp_open_visit(10, 2, v_visit);
    RAISE NOTICE 'СБОЙ  визит открыт повторно';
EXCEPTION WHEN OTHERS THEN
    RAISE NOTICE 'ОТКАЗ 4/12  %', SQLERRM;
END;
$$;

-- 2.5 Выдача сверх остатка отклоняется триггером склада
DO $$
BEGIN
    CALL sp_issue_product(8, 6, 'П-2026-1006', 999, 4);
    RAISE NOTICE 'СБОЙ  выдача сверх остатка прошла';
EXCEPTION WHEN OTHERS THEN
    RAISE NOTICE 'ОТКАЗ 5/12  %', SQLERRM;
END;
$$;

-- 2.6 Возврат больше выданного отклоняется триггером склада
DO $$
BEGIN
    INSERT INTO stock_moves (product_id, visit_id, move_type, quantity, batch, performed_by)
    VALUES (1, 1, 'return', 5, 'П-2026-1001', 4);
    RAISE NOTICE 'СБОЙ  возврат больше выданного прошёл';
EXCEPTION WHEN OTHERS THEN
    RAISE NOTICE 'ОТКАЗ 6/12  %', SQLERRM;
END;
$$;

-- 2.7 Выдача товара, которого нет в визите
DO $$
BEGIN
    CALL sp_issue_product(7, 7, 'П-2026-1007', 1, 4);
    RAISE NOTICE 'СБОЙ  выдан товар не из визита';
EXCEPTION WHEN OTHERS THEN
    RAISE NOTICE 'ОТКАЗ 7/12  %', SQLERRM;
END;
$$;

-- 2.8 Складскую операцию выполняет не закупщик
DO $$
BEGIN
    INSERT INTO stock_moves (product_id, visit_id, move_type, quantity, batch, performed_by)
    VALUES (1, 7, 'issue', 1, 'П-2026-1001', 5);
    RAISE NOTICE 'СБОЙ  складская операция от барбера прошла';
EXCEPTION WHEN OTHERS THEN
    RAISE NOTICE 'ОТКАЗ 8/12  %', SQLERRM;
END;
$$;

-- 2.9 Недопустимый переход статуса визита (new -> paid)
DO $$
BEGIN
    UPDATE visits SET status = 'paid' WHERE visit_id = 8;
    RAISE NOTICE 'СБОЙ  переход new -> paid прошёл';
EXCEPTION WHEN OTHERS THEN
    RAISE NOTICE 'ОТКАЗ 9/12  %', SQLERRM;
END;
$$;

-- 2.10 Недопустимый переход статуса записи (confirmed -> completed)
DO $$
BEGIN
    UPDATE appointments SET status = 'completed' WHERE appointment_id = 9;
    RAISE NOTICE 'СБОЙ  переход confirmed -> completed прошёл';
EXCEPTION WHEN OTHERS THEN
    RAISE NOTICE 'ОТКАЗ 10/12  %', SQLERRM;
END;
$$;

-- 2.11 Проведённое складское движение не редактируется
DO $$
BEGIN
    UPDATE stock_moves SET quantity = 2 WHERE stock_move_id = 1;
    RAISE NOTICE 'СБОЙ  проведённое движение изменено';
EXCEPTION WHEN OTHERS THEN
    RAISE NOTICE 'ОТКАЗ 11/12  %', SQLERRM;
END;
$$;

-- 2.12 Платёж по несуществующему счёту отклоняется процедурой
DO $$
BEGIN
    CALL sp_register_payment(999999, 100, 'cash');
    RAISE NOTICE 'СБОЙ  платёж по несуществующему счёту прошёл';
EXCEPTION WHEN OTHERS THEN
    RAISE NOTICE 'ОТКАЗ 12/12  %', SQLERRM;
END;
$$;

ROLLBACK;

