-- ============================================================================
-- LibSys PostgreSQL Database Schema (3NF)
-- Дисципліна: Технології проєктування та адміністрування баз даних та сховищ даних
-- ============================================================================

-- 1. Користувацькі перелічувані типи (ENUM)
DO $$ BEGIN
    CREATE TYPE book_copy_status AS ENUM ('available', 'loaned', 'lost', 'written_off');
EXCEPTION WHEN duplicate_object THEN NULL;
END $$;

DO $$ BEGIN
    CREATE TYPE staff_role AS ENUM ('admin', 'librarian');
EXCEPTION WHEN duplicate_object THEN NULL;
END $$;

DO $$ BEGIN
    CREATE TYPE audit_action_type AS ENUM (
        'INSERT', 'UPDATE', 'DELETE',
        'ISSUE', 'RETURN', 'LOSS', 'PAYMENT',
        'ARCHIVE', 'RESTORE', 'WRITE_OFF'
    );
EXCEPTION WHEN duplicate_object THEN NULL;
END $$;

-- ============================================================================
-- 2. Таблиці бази даних
-- ============================================================================

-- Персонал бібліотеки (автентифікація та розмежування прав)
CREATE TABLE IF NOT EXISTS staff_users (
    id              SERIAL CONSTRAINT pk_staff_users PRIMARY KEY,
    username        VARCHAR(50) NOT NULL CONSTRAINT uq_staff_users_username UNIQUE,
    password_hash   VARCHAR(255) NOT NULL,
    full_name       VARCHAR(150) NOT NULL,
    role            staff_role NOT NULL DEFAULT 'librarian',
    is_active       BOOLEAN NOT NULL DEFAULT TRUE,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    last_login_at   TIMESTAMPTZ
);

-- Довідник видавництв
CREATE TABLE IF NOT EXISTS publishers (
    id              SERIAL CONSTRAINT pk_publishers PRIMARY KEY,
    name            VARCHAR(150) NOT NULL CONSTRAINT uq_publishers_name UNIQUE,
    is_archived     BOOLEAN NOT NULL DEFAULT FALSE,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
);

-- Довідник авторів
CREATE TABLE IF NOT EXISTS authors (
    id              SERIAL CONSTRAINT pk_authors PRIMARY KEY,
    last_name       VARCHAR(80),
    first_name      VARCHAR(80),
    middle_name     VARCHAR(80),
    pseudonym       VARCHAR(100),
    is_archived     BOOLEAN NOT NULL DEFAULT FALSE,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT chk_authors_identity CHECK (
        (last_name IS NOT NULL AND first_name IS NOT NULL)
        OR pseudonym IS NOT NULL
    )
);

-- Довідник жанрів / тегів
CREATE TABLE IF NOT EXISTS tags (
    id              SERIAL CONSTRAINT pk_tags PRIMARY KEY,
    name            VARCHAR(80) NOT NULL CONSTRAINT uq_tags_name UNIQUE,
    is_archived     BOOLEAN NOT NULL DEFAULT FALSE
);

-- Бібліографічний каталог книг
CREATE TABLE IF NOT EXISTS books (
    id                  SERIAL CONSTRAINT pk_books PRIMARY KEY,
    title               VARCHAR(250) NOT NULL,
    publication_year    SMALLINT NOT NULL CONSTRAINT chk_books_year CHECK (publication_year BETWEEN 1450 AND 2100),
    price               NUMERIC(10, 2) NOT NULL CONSTRAINT chk_books_price CHECK (price >= 0),
    publisher_id        INTEGER NOT NULL CONSTRAINT fk_books_publisher REFERENCES publishers(id) ON DELETE RESTRICT,
    cover_image         BYTEA,
    cover_mime          VARCHAR(50),
    is_archived         BOOLEAN NOT NULL DEFAULT FALSE,
    created_at          TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at          TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
);

-- Асоціативна таблиця Книга <-> Автор (M:N)
CREATE TABLE IF NOT EXISTS book_authors (
    book_id         INTEGER NOT NULL CONSTRAINT fk_book_authors_book REFERENCES books(id) ON DELETE CASCADE,
    author_id       INTEGER NOT NULL CONSTRAINT fk_book_authors_author REFERENCES authors(id) ON DELETE RESTRICT,
    CONSTRAINT pk_book_authors PRIMARY KEY (book_id, author_id)
);

-- Асоціативна таблиця Книга <-> Тег (M:N)
CREATE TABLE IF NOT EXISTS book_tags (
    book_id         INTEGER NOT NULL CONSTRAINT fk_book_tags_book REFERENCES books(id) ON DELETE CASCADE,
    tag_id          INTEGER NOT NULL CONSTRAINT fk_book_tags_tag REFERENCES tags(id) ON DELETE CASCADE,
    CONSTRAINT pk_book_tags PRIMARY KEY (book_id, tag_id)
);

-- Інвентарні примірники книг
CREATE TABLE IF NOT EXISTS book_copies (
    id              SERIAL CONSTRAINT pk_book_copies PRIMARY KEY,
    book_id         INTEGER NOT NULL CONSTRAINT fk_book_copies_book REFERENCES books(id) ON DELETE RESTRICT,
    arrival_date    DATE NOT NULL DEFAULT CURRENT_DATE CONSTRAINT chk_book_copies_arrival CHECK (arrival_date <= CURRENT_DATE),
    state_score     SMALLINT NOT NULL DEFAULT 100 CONSTRAINT chk_book_copies_state CHECK (state_score BETWEEN 0 AND 100),
    status          book_copy_status NOT NULL DEFAULT 'available',
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
);

-- Читачі бібліотеки
CREATE TABLE IF NOT EXISTS readers (
    id              SERIAL CONSTRAINT pk_readers PRIMARY KEY,
    last_name       VARCHAR(80) NOT NULL,
    first_name      VARCHAR(80) NOT NULL,
    middle_name     VARCHAR(80),
    passport_number VARCHAR(20) NOT NULL CONSTRAINT uq_readers_passport UNIQUE,
    phone           VARCHAR(20) NOT NULL,
    email           VARCHAR(150),
    birth_date      DATE NOT NULL CONSTRAINT chk_readers_age CHECK (birth_date <= CURRENT_DATE - INTERVAL '14 years'),
    created_at      TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
);

-- Операції видачі, повернення та контролю боргів
CREATE TABLE IF NOT EXISTS loans (
    id                      SERIAL CONSTRAINT pk_loans PRIMARY KEY,
    reader_id               INTEGER NOT NULL CONSTRAINT fk_loans_reader REFERENCES readers(id) ON DELETE RESTRICT,
    book_copy_id            INTEGER NOT NULL CONSTRAINT fk_loans_book_copy REFERENCES book_copies(id) ON DELETE RESTRICT,
    staff_user_id           INTEGER CONSTRAINT fk_loans_staff REFERENCES staff_users(id) ON DELETE SET NULL,
    issue_date              TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    expected_return_date    DATE NOT NULL,
    actual_return_date      TIMESTAMPTZ,
    is_lost                 BOOLEAN NOT NULL DEFAULT FALSE,
    payment_date            TIMESTAMPTZ,
    is_loss_paid            BOOLEAN NOT NULL DEFAULT TRUE,
    fixed_price             NUMERIC(10, 2) NOT NULL CONSTRAINT chk_loans_fixed_price CHECK (fixed_price >= 0),
    fixed_penalty_base      NUMERIC(10, 2) NOT NULL CONSTRAINT chk_loans_penalty_base CHECK (fixed_penalty_base >= 0),
    fixed_penalty_percent   NUMERIC(5, 4) NOT NULL CONSTRAINT chk_loans_penalty_pct CHECK (fixed_penalty_percent >= 0),
    CONSTRAINT chk_loans_dates CHECK (expected_return_date >= (issue_date AT TIME ZONE 'Europe/Kyiv')::date)
);

-- Глобальні системні налаштування (синглтон id = 1)
CREATE TABLE IF NOT EXISTS system_settings (
    id                          INTEGER CONSTRAINT pk_system_settings PRIMARY KEY CONSTRAINT chk_settings_singleton CHECK (id = 1),
    max_books_per_reader        INTEGER NOT NULL DEFAULT 3 CHECK (max_books_per_reader > 0),
    short_loan_days             INTEGER NOT NULL DEFAULT 14 CHECK (short_loan_days > 0),
    long_loan_days              INTEGER NOT NULL DEFAULT 28 CHECK (long_loan_days >= short_loan_days),
    ban_days_for_short_loan     INTEGER NOT NULL DEFAULT 7 CHECK (ban_days_for_short_loan >= 0),
    penalty_base_amount         NUMERIC(10, 2) NOT NULL DEFAULT 1.00 CHECK (penalty_base_amount >= 0),
    penalty_percent             NUMERIC(5, 4) NOT NULL DEFAULT 0.0300 CHECK (penalty_percent >= 0),
    new_book_age_threshold      INTEGER NOT NULL DEFAULT 1 CHECK (new_book_age_threshold >= 0),
    rare_book_copies_threshold  INTEGER NOT NULL DEFAULT 5 CHECK (rare_book_copies_threshold >= 0),
    updated_at                  TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
);

-- Журнал аудиту подій БД
CREATE TABLE IF NOT EXISTS audit_logs (
    id              BIGSERIAL CONSTRAINT pk_audit_logs PRIMARY KEY,
    table_name      VARCHAR(64) NOT NULL,
    record_id       INTEGER,
    action          audit_action_type NOT NULL,
    actor_username  VARCHAR(50) NOT NULL DEFAULT 'system',
    details         TEXT NOT NULL,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP
);

-- ============================================================================
-- 3. Індекси для оптимізації інформаційно-пошукових запитів
-- ============================================================================

CREATE INDEX IF NOT EXISTS idx_books_title ON books (title);
CREATE INDEX IF NOT EXISTS idx_books_publisher_id ON books (publisher_id);
CREATE INDEX IF NOT EXISTS idx_books_active_year ON books (is_archived, publication_year DESC);

CREATE INDEX IF NOT EXISTS idx_book_copies_book_id ON book_copies (book_id);
CREATE INDEX IF NOT EXISTS idx_book_copies_status ON book_copies (status);

CREATE INDEX IF NOT EXISTS idx_readers_fullname ON readers (last_name, first_name);
CREATE INDEX IF NOT EXISTS idx_readers_phone ON readers (phone);

CREATE INDEX IF NOT EXISTS idx_loans_reader_id ON loans (reader_id);
CREATE INDEX IF NOT EXISTS idx_loans_book_copy_id ON loans (book_copy_id);
CREATE INDEX IF NOT EXISTS idx_loans_issue_date ON loans (issue_date DESC);
CREATE INDEX IF NOT EXISTS idx_loans_unpaid ON loans (reader_id) WHERE is_loss_paid = FALSE;

CREATE INDEX IF NOT EXISTS idx_audit_logs_created_at ON audit_logs (created_at DESC);

-- ============================================================================
-- 4. Збережені функції та тригери
-- ============================================================================

-- Функція розрахунку поточного боргу за видачею на боці PostgreSQL
CREATE OR REPLACE FUNCTION fn_calculate_loan_debt(p_loan_id INTEGER)
RETURNS NUMERIC(10, 2)
LANGUAGE plpgsql
STABLE
AS $$
DECLARE
    v_loan RECORD;
    v_daily_penalty NUMERIC(10, 4);
    v_overdue_days INTEGER;
    v_end_date DATE;
BEGIN
    SELECT * INTO v_loan FROM loans WHERE id = p_loan_id;
    IF NOT FOUND OR v_loan.is_loss_paid THEN
        RETURN 0.00;
    END IF;

    v_daily_penalty := v_loan.fixed_penalty_base + (v_loan.fixed_price * v_loan.fixed_penalty_percent);

    IF v_loan.is_lost THEN
        v_end_date := COALESCE((v_loan.payment_date AT TIME ZONE 'Europe/Kyiv')::date, CURRENT_DATE);
        v_overdue_days := v_end_date - v_loan.expected_return_date;
        IF v_overdue_days <= 0 THEN
            RETURN ROUND(v_loan.fixed_price, 2);
        END IF;
        RETURN ROUND(v_loan.fixed_price + (v_overdue_days * v_daily_penalty), 2);
    END IF;

    IF v_loan.actual_return_date IS NOT NULL THEN
        v_overdue_days := (v_loan.actual_return_date AT TIME ZONE 'Europe/Kyiv')::date - v_loan.expected_return_date;
        IF v_overdue_days <= 0 THEN
            RETURN 0.00;
        END IF;
        RETURN ROUND(v_overdue_days * v_daily_penalty, 2);
    END IF;

    v_overdue_days := CURRENT_DATE - v_loan.expected_return_date;
    IF v_overdue_days <= 0 THEN
        RETURN 0.00;
    END IF;
    RETURN ROUND(v_overdue_days * v_daily_penalty, 2);
END;
$$;

-- Тригерна функція автоматичного оновлення updated_at
CREATE OR REPLACE FUNCTION fn_set_updated_at()
RETURNS TRIGGER
LANGUAGE plpgsql
AS $$
BEGIN
    NEW.updated_at := CURRENT_TIMESTAMP;
    RETURN NEW;
END;
$$;

DROP TRIGGER IF EXISTS trg_books_updated_at ON books;
CREATE TRIGGER trg_books_updated_at
    BEFORE UPDATE ON books
    FOR EACH ROW EXECUTE FUNCTION fn_set_updated_at();

DROP TRIGGER IF EXISTS trg_book_copies_updated_at ON book_copies;
CREATE TRIGGER trg_book_copies_updated_at
    BEFORE UPDATE ON book_copies
    FOR EACH ROW EXECUTE FUNCTION fn_set_updated_at();

DROP TRIGGER IF EXISTS trg_readers_updated_at ON readers;
CREATE TRIGGER trg_readers_updated_at
    BEFORE UPDATE ON readers
    FOR EACH ROW EXECUTE FUNCTION fn_set_updated_at();

DROP TRIGGER IF EXISTS trg_settings_updated_at ON system_settings;
CREATE TRIGGER trg_settings_updated_at
    BEFORE UPDATE ON system_settings
    FOR EACH ROW EXECUTE FUNCTION fn_set_updated_at();

-- Тригерна функція захисту цілісності статусів примірників
CREATE OR REPLACE FUNCTION fn_guard_book_copy_status()
RETURNS TRIGGER
LANGUAGE plpgsql
AS $$
BEGIN
    IF OLD.status = 'loaned' AND NEW.status = 'written_off' THEN
        RAISE EXCEPTION 'Неможливо списати примірник %, який перебуває на руках у читача', OLD.id;
    END IF;
    RETURN NEW;
END;
$$;

DROP TRIGGER IF EXISTS trg_guard_book_copy_status ON book_copies;
CREATE TRIGGER trg_guard_book_copy_status
    BEFORE UPDATE ON book_copies
    FOR EACH ROW EXECUTE FUNCTION fn_guard_book_copy_status();

-- Тригерна функція автоматичного аудиту операцій видачі / повернення / втрати / оплати
CREATE OR REPLACE FUNCTION fn_audit_loan_events()
RETURNS TRIGGER
LANGUAGE plpgsql
AS $$
DECLARE
    v_actor VARCHAR(50);
    v_book_title VARCHAR(250);
    v_reader_name VARCHAR(250);
BEGIN
    SELECT COALESCE(username, 'system') INTO v_actor
    FROM staff_users WHERE id = COALESCE(NEW.staff_user_id, OLD.staff_user_id);
    IF v_actor IS NULL THEN v_actor := 'system'; END IF;

    SELECT b.title INTO v_book_title
    FROM book_copies bc
    JOIN books b ON b.id = bc.book_id
    WHERE bc.id = NEW.book_copy_id;

    SELECT TRIM(CONCAT_WS(' ', r.last_name, r.first_name, r.middle_name)) INTO v_reader_name
    FROM readers r WHERE r.id = NEW.reader_id;

    IF TG_OP = 'INSERT' THEN
        INSERT INTO audit_logs (table_name, record_id, action, actor_username, details)
        VALUES ('loans', NEW.id, 'ISSUE', v_actor,
                format('Видано книгу «%s» (інв. №%s) читачу %s до %s',
                       v_book_title, NEW.book_copy_id, v_reader_name, NEW.expected_return_date));
        RETURN NEW;
    ELSIF TG_OP = 'UPDATE' THEN
        IF OLD.is_lost = FALSE AND NEW.is_lost = TRUE THEN
            INSERT INTO audit_logs (table_name, record_id, action, actor_username, details)
            VALUES ('loans', NEW.id, 'LOSS', v_actor,
                    format('Зафіксовано втрату книги «%s» (інв. №%s) читачем %s',
                           v_book_title, NEW.book_copy_id, v_reader_name));
        ELSIF OLD.actual_return_date IS NULL AND NEW.actual_return_date IS NOT NULL AND NEW.is_lost = FALSE THEN
            INSERT INTO audit_logs (table_name, record_id, action, actor_username, details)
            VALUES ('loans', NEW.id, 'RETURN', v_actor,
                    format('Повернено книгу «%s» (інв. №%s) від читача %s',
                           v_book_title, NEW.book_copy_id, v_reader_name));
        END IF;

        IF OLD.is_loss_paid = FALSE AND NEW.is_loss_paid = TRUE AND NEW.payment_date IS NOT NULL THEN
            INSERT INTO audit_logs (table_name, record_id, action, actor_username, details)
            VALUES ('loans', NEW.id, 'PAYMENT', v_actor,
                    format('Погашено борг за видачею №%s (книга «%s», читач %s)',
                           NEW.id, v_book_title, v_reader_name));
        END IF;
        RETURN NEW;
    END IF;
    RETURN NULL;
END;
$$;

DROP TRIGGER IF EXISTS trg_audit_loans ON loans;
CREATE TRIGGER trg_audit_loans
    AFTER INSERT OR UPDATE ON loans
    FOR EACH ROW EXECUTE FUNCTION fn_audit_loan_events();

-- ============================================================================
-- 5. Представлення (Views) для аналітики та швидкої вибірки
-- ============================================================================

CREATE OR REPLACE VIEW v_catalog_overview AS
SELECT
    b.id,
    b.title,
    b.publication_year,
    b.price,
    b.is_archived,
    p.id AS publisher_id,
    p.name AS publisher_name,
    COALESCE(
        (SELECT STRING_AGG(
            CASE
                WHEN a.pseudonym IS NOT NULL AND (a.last_name IS NOT NULL OR a.first_name IS NOT NULL)
                    THEN TRIM(CONCAT_WS(' ', a.last_name, a.first_name, a.middle_name)) || ' (' || a.pseudonym || ')'
                WHEN a.pseudonym IS NOT NULL THEN a.pseudonym
                ELSE TRIM(CONCAT_WS(' ', a.last_name, a.first_name, a.middle_name))
            END, ', ' ORDER BY a.last_name, a.pseudonym)
         FROM book_authors ba
         JOIN authors a ON a.id = ba.author_id
         WHERE ba.book_id = b.id), ''
    ) AS authors_list,
    COALESCE(
        (SELECT STRING_AGG(t.name, ', ' ORDER BY t.name)
         FROM book_tags bt
         JOIN tags t ON t.id = bt.tag_id
         WHERE bt.book_id = b.id), ''
    ) AS tags_list,
    (SELECT COUNT(*) FROM book_copies bc WHERE bc.book_id = b.id AND bc.status IN ('available', 'loaned')) AS total_copies,
    (SELECT COUNT(*) FROM book_copies bc WHERE bc.book_id = b.id AND bc.status = 'available') AS available_copies
FROM books b
JOIN publishers p ON p.id = b.publisher_id;

CREATE OR REPLACE VIEW v_active_debtors AS
SELECT
    r.id AS reader_id,
    TRIM(CONCAT_WS(' ', r.last_name, r.first_name, r.middle_name)) AS full_name,
    r.passport_number,
    r.phone,
    COUNT(l.id) AS unpaid_loans_count,
    COALESCE(SUM(fn_calculate_loan_debt(l.id)), 0.00)::NUMERIC(10, 2) AS total_debt
FROM readers r
JOIN loans l ON l.reader_id = r.id
WHERE l.is_loss_paid = FALSE
GROUP BY r.id, r.last_name, r.first_name, r.middle_name, r.passport_number, r.phone
HAVING COALESCE(SUM(fn_calculate_loan_debt(l.id)), 0.00) > 0;

CREATE OR REPLACE VIEW v_inventory_details AS
SELECT
    bc.id AS copy_id,
    bc.book_id,
    b.title,
    p.name AS publisher_name,
    b.publication_year,
    bc.state_score,
    bc.status::text AS status,
    bc.arrival_date
FROM book_copies bc
JOIN books b ON b.id = bc.book_id
JOIN publishers p ON p.id = b.publisher_id;

CREATE OR REPLACE VIEW v_overdue_loans AS
SELECT
    l.id AS loan_id,
    r.id AS reader_id,
    TRIM(CONCAT_WS(' ', r.last_name, r.first_name, r.middle_name)) AS reader_name,
    r.phone,
    b.title AS book_title,
    bc.id AS copy_id,
    l.issue_date,
    l.expected_return_date,
    (CURRENT_DATE - l.expected_return_date) AS overdue_days,
    fn_calculate_loan_debt(l.id) AS current_debt
FROM loans l
JOIN readers r ON r.id = l.reader_id
JOIN book_copies bc ON bc.id = l.book_copy_id
JOIN books b ON b.id = bc.book_id
WHERE l.actual_return_date IS NULL
  AND l.is_lost = FALSE
  AND l.expected_return_date < CURRENT_DATE;

-- ============================================================================
-- 6. Роль тільки для читання (безпечні аналітичні SQL-запити)
-- ============================================================================
DO $$ BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'libsys_readonly') THEN
        CREATE ROLE libsys_readonly NOLOGIN;
    END IF;
END $$;

GRANT USAGE ON SCHEMA public TO libsys_readonly;
GRANT SELECT ON ALL TABLES IN SCHEMA public TO libsys_readonly;
REVOKE SELECT ON staff_users FROM libsys_readonly;
