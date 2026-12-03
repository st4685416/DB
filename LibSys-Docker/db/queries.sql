-- ============================================================================
-- LibSys: Контрольні інформаційно-пошукові запити та перевірки цілісності
-- Запуск: docker exec -i libsys_postgres psql -U libsys_admin -d libsys_db < db/queries.sql
-- ============================================================================

-- 1. Рейтинг найпопулярніших видань фонду за кількістю видач
SELECT b.id AS book_id, LEFT(b.title, 34) AS title, p.name AS publisher,
       COUNT(DISTINCT bc.id) AS copies, COUNT(l.id) AS total_loans
FROM books b
JOIN publishers p ON p.id = b.publisher_id
LEFT JOIN book_copies bc ON bc.book_id = b.id
LEFT JOIN loans l ON l.book_copy_id = bc.id
GROUP BY b.id, b.title, p.name
HAVING COUNT(l.id) > 0
ORDER BY total_loans DESC, b.id
LIMIT 8;

-- 2. Зведений звіт активних боржників (представлення v_active_debtors)
SELECT reader_id, full_name, passport_number, unpaid_loans_count, total_debt
FROM v_active_debtors
ORDER BY total_debt DESC;

-- 3. Оперативний перелік прострочених видач на поточну дату
SELECT loan_id, reader_name, LEFT(book_title, 28) AS book_title, overdue_days, current_debt
FROM v_overdue_loans
ORDER BY overdue_days DESC;

-- 4. План виконання часткового індексу idx_loans_unpaid
EXPLAIN (ANALYZE, BUFFERS)
SELECT id, reader_id, is_lost, expected_return_date
FROM loans
WHERE is_loss_paid = FALSE;

-- 5. Розподіл книг за жанрами / тегами (M:N зв'язок + STRING_AGG)
SELECT t.id AS tag_id, t.name AS tag_name, COUNT(bt.book_id) AS books_cnt,
       LEFT(STRING_AGG(b.title, ', ' ORDER BY b.id), 62) AS sample_books
FROM tags t
JOIN book_tags bt ON bt.tag_id = t.id
JOIN books b ON b.id = bt.book_id
GROUP BY t.id, t.name
ORDER BY books_cnt DESC, t.id
LIMIT 6;

-- 6. Зведена вітрина каталогу (представлення v_catalog_overview)
SELECT id, LEFT(title, 30) AS title, LEFT(authors_list, 26) AS authors,
       total_copies, available_copies
FROM v_catalog_overview
ORDER BY id
LIMIT 8;

-- 7. Останні записи тригерного журналу аудиту
SELECT id, table_name, action, record_id, actor_username,
       LEFT(details, 58) AS details,
       TO_CHAR(created_at, 'YYYY-MM-DD HH24:MI') AS created_at
FROM audit_logs
ORDER BY id DESC
LIMIT 8;

-- 8. Перевірка прав ізольованої ролі libsys_readonly (читання books дозволено)
BEGIN;
SET LOCAL ROLE libsys_readonly;
SELECT COUNT(*) AS readable_books FROM books;
ROLLBACK;
