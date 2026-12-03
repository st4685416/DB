-- ============================================================================
-- LibSys Початкове наповнення бази даних (Seed Data)
-- ============================================================================

-- 1. Системні налаштування (id = 1)
INSERT INTO system_settings (
    id, max_books_per_reader, short_loan_days, long_loan_days,
    ban_days_for_short_loan, penalty_base_amount, penalty_percent,
    new_book_age_threshold, rare_book_copies_threshold
) VALUES (1, 3, 14, 28, 7, 1.00, 0.0300, 1, 5)
ON CONFLICT (id) DO NOTHING;

-- 2. Персонал бібліотеки (паролі зберігаються у форматі PBKDF2-SHA256)
-- Облікові записи: admin / admin123, librarian / librarian123
INSERT INTO staff_users (username, password_hash, full_name, role, is_active) VALUES
('admin', 'PBKDF2$100000$Euj0eXwKEiIbmieClD50ng==$Js7fLhe7ae3TfIH2f6zYGeOfQRJzw7F48yYp48c4fYM=', 'Коваленко Тарас Олегович', 'admin', TRUE),
('librarian', 'PBKDF2$100000$PbQy/RTnG0dXdjgVIinwfw==$nWFNJgauseEEASXhRsmC+dg8xTJXwhPes68eX199rmE=', 'Коваленко Олена Вікторівна', 'librarian', TRUE)
ON CONFLICT (username) DO NOTHING;

-- 3. Видавництва (15 записів)
INSERT INTO publishers (id, name, is_archived) VALUES
(1, 'А-БА-БА-ГА-ЛА-МА-ГА', FALSE),
(2, 'Видавництво Старого Лева', FALSE),
(3, 'Фоліо', FALSE),
(4, 'Клуб Сімейного Дозвілля', FALSE),
(5, 'Віват', FALSE),
(6, 'Наш Формат', FALSE),
(7, 'Фабула', FALSE),
(8, 'Смолоскип', FALSE),
(9, 'Ранок', FALSE),
(10, 'Meridian Czernowitz', FALSE),
(11, 'Видавництво Жупанського', FALSE),
(12, 'Комора', FALSE),
(13, 'Лабораторія', FALSE),
(14, 'Основи', FALSE),
(15, 'Темпора', FALSE)
ON CONFLICT (name) DO NOTHING;

-- 4. Автори (28 записів)
INSERT INTO authors (id, last_name, first_name, middle_name, pseudonym, is_archived) VALUES
(1, 'Шевченко', 'Тарас', 'Григорович', NULL, FALSE),
(2, 'Франко', 'Іван', 'Якович', NULL, FALSE),
(3, 'Костенко', 'Ліна', 'Василівна', NULL, FALSE),
(4, 'Жадан', 'Сергій', 'Вікторович', NULL, FALSE),
(5, 'Андрухович', 'Юрій', 'Ігорович', NULL, FALSE),
(6, 'Забужко', 'Оксана', 'Стефанівна', NULL, FALSE),
(7, 'Кідрук', 'Макс', 'Іванович', NULL, FALSE),
(8, 'Дереш', 'Любомир', 'Мирославович', 'Любко Дереш', FALSE),
(9, 'Матіос', 'Марія', 'Василівна', NULL, FALSE),
(10, 'Коцюбинський', 'Михайло', 'Михайлович', NULL, FALSE),
(11, 'Крісті', 'Агата', NULL, NULL, FALSE),
(12, 'Кокотюха', 'Андрій', 'Анатолійович', NULL, FALSE),
(13, 'Шкляр', 'Василь', 'Миколайович', NULL, FALSE),
(14, 'Винничук', 'Юрій', 'Павлович', NULL, FALSE),
(15, 'Орвелл', 'Джордж', NULL, NULL, FALSE),
(16, 'Косач-Квітка', 'Лариса', 'Петрівна', 'Леся Українка', FALSE),
(17, 'Підмогильний', 'Валер''ян', 'Петрович', NULL, FALSE),
(18, 'Лозов''яга', 'Іван', 'Павлович', 'Іван Багряний', FALSE),
(19, 'Нечуй-Левицький', 'Іван', 'Семенович', NULL, FALSE),
(20, 'Кобилянська', 'Ольга', 'Юліанівна', NULL, FALSE),
(21, 'Кузнєцова', 'Євгенія', 'Володимирівна', NULL, FALSE),
(22, 'Курков', 'Андрій', 'Юрійович', NULL, FALSE),
(23, 'Плохій', 'Сергій', 'Миколайович', NULL, FALSE),
(24, 'Павлюк', 'Ілларіон', 'Станіславович', NULL, FALSE),
(25, 'Андрухович', 'Софія', 'Юріївна', NULL, FALSE),
(26, 'Іздрик', 'Юрій', 'Романович', NULL, FALSE),
(27, 'Фітільов', 'Микола', 'Григорович', 'Микола Хвильовий', FALSE),
(28, 'Бредбері', 'Рей', NULL, NULL, FALSE)
ON CONFLICT DO NOTHING;

-- 5. Жанри / Теги (15 записів)
INSERT INTO tags (id, name, is_archived) VALUES
(1, 'Класична література', FALSE),
(2, 'Сучасна українська проза', FALSE),
(3, 'Поезія', FALSE),
(4, 'Фантастика', FALSE),
(5, 'Детектив', FALSE),
(6, 'Історичний роман', FALSE),
(7, 'Трилер', FALSE),
(8, 'Публіцистика', FALSE),
(9, 'Антиутопія', FALSE),
(10, 'Психологічна драма', FALSE),
(11, 'Сатира і гумор', FALSE),
(12, 'Пригоди', FALSE),
(13, 'Філософія та есеїстика', FALSE),
(14, 'Біографія та мемуари', FALSE),
(15, 'Містика та горор', FALSE)
ON CONFLICT (name) DO NOTHING;

-- 6. Книги каталогу (39 записів: 36 активних + 3 архівованих)
INSERT INTO books (id, title, publication_year, price, publisher_id, is_archived) VALUES
(1, 'Інтернат', 2017, 360.00, 10, FALSE),
(2, 'Бот', 2012, 320.00, 4, FALSE),
(3, 'Депеш Мод', 2004, 290.00, 3, FALSE),
(4, 'Культ', 2002, 260.00, 2, FALSE),
(5, 'Цукровий півник', 2019, 410.00, 1, FALSE),
(6, 'Захар Беркут', 2020, 280.00, 7, FALSE),
(7, 'Кобзар', 2023, 520.00, 1, FALSE),
(8, 'Маруся Чурай', 2018, 350.00, 1, FALSE),
(9, 'Музей покинутих секретів', 2015, 490.00, 5, FALSE),
(10, 'Не озирайся і мовчи', 2017, 390.00, 4, FALSE),
(11, 'Солодка Даруся', 2016, 310.00, 1, FALSE),
(12, 'Колгосп тварин', 2013, 340.00, 6, FALSE),
(13, 'Тіні забутих предків', 2021, 270.00, 2, FALSE),
(14, 'Чорний ворон', 2014, 380.00, 4, FALSE),
(15, 'Московіада', 2006, 250.00, 8, FALSE),
(16, '1984', 2025, 420.00, 5, FALSE),
(17, 'Вигнанець і перевертень', 2018, 330.00, 5, FALSE),
(18, 'Нові темні віки. Колонія', 2026, 650.00, 6, FALSE),
(19, 'Лісова пісня', 2022, 340.00, 14, FALSE),
(20, 'Як рубали вишневий сад, або Довга дорога з Бад-Емса', 2021, 375.00, 12, FALSE),
(21, 'Місто', 2023, 395.00, 14, FALSE),
(22, 'Тигролови', 2024, 370.00, 1, FALSE),
(23, 'Вілла Деккера', 2020, 440.00, 7, FALSE),
(24, 'Кайдашева сім''я', 2022, 245.00, 9, FALSE),
(25, 'У неділю рано зілля копала', 2021, 295.00, 9, FALSE),
(26, 'Брама Європи', 2023, 410.00, 8, FALSE),
(27, 'Спитайте Мієчку', 2024, 315.00, 2, FALSE),
(28, 'Смерть стороннього', 2021, 330.00, 3, FALSE),
(29, 'Я бачу, вас цікавить пітьма', 2023, 510.00, 2, FALSE),
(30, 'Танець недоумка', 2022, 460.00, 2, FALSE),
(31, 'Катананхе', 2020, 385.00, 2, FALSE),
(32, 'Амадока', 2022, 590.00, 2, FALSE),
(33, 'Воццек', 2019, 285.00, 11, FALSE),
(34, 'Я (Романтика)', 2021, 275.00, 15, FALSE),
(35, '451° за Фаренгейтом', 2025, 430.00, 13, FALSE),
(36, 'Вбивство у «Східному експресі»', 2024, 480.00, 4, FALSE),
(37, 'Чорний ворон (раннє вид. 2009)', 2009, 210.00, 3, TRUE),
(38, 'Польові дослідження з українського сексу (архівне вид.)', 2005, 195.00, 12, TRUE),
(39, 'Ворошиловград (вид. 2010)', 2010, 230.00, 3, TRUE)
ON CONFLICT DO NOTHING;

-- 7. Зв'язки Книга - Автор
INSERT INTO book_authors (book_id, author_id) VALUES
(1, 4), (2, 7), (3, 4), (4, 8), (5, 14),
(6, 2), (7, 1), (8, 3), (9, 6), (10, 7),
(11, 9), (12, 15), (13, 10), (14, 13), (15, 5),
(16, 15), (17, 12), (18, 7), (19, 16), (20, 6),
(21, 17), (22, 18), (23, 14), (24, 19), (25, 20),
(26, 23), (27, 21), (28, 22), (29, 24), (30, 24),
(31, 25), (32, 25), (33, 26), (34, 27), (35, 28),
(36, 11),
(37, 13), (38, 6), (39, 4)
ON CONFLICT DO NOTHING;

-- 8. Зв'язки Книга - Тег
INSERT INTO book_tags (book_id, tag_id) VALUES
(1, 2), (1, 10),
(2, 4), (2, 7),
(3, 2), (3, 11),
(4, 2), (4, 10), (4, 15),
(5, 2), (5, 11), (5, 12),
(6, 1), (6, 6),
(7, 1), (7, 3),
(8, 1), (8, 3), (8, 6),
(9, 2), (9, 6),
(10, 4), (10, 7),
(11, 2), (11, 10),
(12, 9), (12, 11),
(13, 1), (13, 10),
(14, 6), (14, 2),
(15, 2), (15, 11),
(16, 4), (16, 9),
(17, 5), (17, 7),
(18, 4), (18, 2),
(19, 1), (19, 3),
(20, 2), (20, 8), (20, 13), (20, 14),
(21, 1), (21, 10),
(22, 1), (22, 12), (22, 10),
(23, 2), (23, 5), (23, 6), (23, 15),
(24, 1), (24, 11),
(25, 1), (25, 10),
(26, 8), (26, 13), (26, 14),
(27, 2), (27, 10),
(28, 2), (28, 5), (28, 11),
(29, 2), (29, 5), (29, 7), (29, 15),
(30, 2), (30, 4), (30, 7),
(31, 2), (31, 10),
(32, 2), (32, 6), (32, 10),
(33, 2), (33, 13),
(34, 1), (34, 10),
(35, 4), (35, 9),
(36, 5), (36, 12),
(37, 6), (37, 2),
(38, 2), (38, 10),
(39, 2), (39, 12)
ON CONFLICT DO NOTHING;

-- 9. Інвентарні примірники книг (66 записів: 44 доступних, 12 на руках, 3 втрачених, 7 списаних)
INSERT INTO book_copies (id, book_id, arrival_date, state_score, status) VALUES
(1, 1, '2024-03-10', 95, 'available'),
(2, 1, '2024-03-10', 88, 'loaned'),
(3, 1, '2025-01-15', 98, 'available'),
(4, 2, '2023-11-20', 78, 'available'),
(5, 2, '2023-11-20', 64, 'loaned'),
(6, 3, '2024-05-08', 90, 'available'),
(7, 4, '2023-09-14', 82, 'available'),
(8, 5, '2024-02-01', 96, 'available'),
(9, 5, '2024-02-01', 92, 'loaned'),
(10, 6, '2023-06-18', 85, 'available'),
(11, 7, '2024-08-22', 100, 'available'),
(12, 7, '2024-08-22', 94, 'loaned'),
(13, 7, '2024-08-22', 69, 'available'),
(14, 8, '2023-12-03', 89, 'available'),
(15, 9, '2024-04-12', 91, 'available'),
(16, 10, '2025-02-19', 97, 'loaned'),
(17, 10, '2025-02-19', 95, 'available'),
(18, 11, '2023-10-10', 74, 'lost'),
(19, 11, '2024-07-07', 93, 'available'),
(20, 12, '2024-09-15', 86, 'available'),
(21, 13, '2023-05-25', 67, 'available'),
(22, 13, '2023-05-25', 45, 'written_off'),
(23, 14, '2024-06-30', 88, 'available'),
(24, 15, '2024-01-11', 80, 'available'),
(25, 16, '2025-09-01', 99, 'available'),
(26, 16, '2025-09-01', 98, 'loaned'),
(27, 17, '2024-11-12', 84, 'available'),
(28, 18, (CURRENT_DATE - INTERVAL '120 days')::date, 100, 'available'),
(29, 18, (CURRENT_DATE - INTERVAL '120 days')::date, 100, 'available'),
(30, 18, (CURRENT_DATE - INTERVAL '120 days')::date, 98, 'loaned'),
(31, 19, '2024-05-14', 94, 'available'),
(32, 19, '2024-05-14', 88, 'available'),
(33, 19, '2025-03-04', 91, 'loaned'),
(34, 20, '2023-08-19', 92, 'available'),
(35, 20, '2024-10-02', 85, 'available'),
(36, 21, '2024-06-11', 87, 'loaned'),
(37, 21, '2024-06-11', 81, 'available'),
(38, 22, '2025-01-20', 96, 'available'),
(39, 22, '2024-02-28', 70, 'lost'),
(40, 23, '2023-09-09', 90, 'available'),
(41, 24, '2022-11-15', 42, 'written_off'),
(42, 24, '2025-04-05', 95, 'available'),
(43, 25, '2024-03-22', 89, 'available'),
(44, 26, '2024-12-10', 93, 'loaned'),
(45, 26, '2024-12-10', 97, 'available'),
(46, 27, '2024-07-18', 75, 'lost'),
(47, 27, '2025-05-12', 98, 'available'),
(48, 28, '2024-04-27', 87, 'available'),
(49, 29, '2025-02-10', 100, 'available'),
(50, 29, '2023-12-14', 38, 'written_off'),
(51, 29, '2025-02-10', 92, 'loaned'),
(52, 30, '2024-08-05', 95, 'available'),
(53, 30, '2024-08-05', 91, 'available'),
(54, 31, '2023-10-29', 88, 'available'),
(55, 32, '2024-11-03', 99, 'available'),
(56, 32, '2024-11-03', 96, 'available'),
(57, 33, '2023-07-21', 83, 'available'),
(58, 34, '2024-09-08', 90, 'available'),
(59, 35, (CURRENT_DATE - INTERVAL '110 days')::date, 97, 'loaned'),
(60, 35, (CURRENT_DATE - INTERVAL '110 days')::date, 100, 'available'),
(61, 36, '2025-06-15', 98, 'available'),
(62, 36, '2025-06-15', 95, 'available'),
(63, 37, '2021-04-12', 55, 'written_off'),
(64, 38, '2020-09-18', 48, 'written_off'),
(65, 38, '2020-09-18', 50, 'written_off'),
(66, 39, '2021-10-05', 52, 'written_off')
ON CONFLICT DO NOTHING;

-- 10. Читачі бібліотеки (22 записи; усім читачам суворо 14+ років)
INSERT INTO readers (id, last_name, first_name, middle_name, passport_number, phone, email, birth_date) VALUES
(1, 'Гончар', 'Михайло', 'Олексійович', '711042306', '+380505296199', 'm.honchar@example.com', '2004-07-09'),
(2, 'Ткаченко', 'Ірина', 'Михайлівна', '240091832', '+380672788916', 'ahkp1995@example.com', '1995-10-11'),
(3, 'Мельник', 'Наталія', 'Дмитрівна', '730804629', '+380939160972', 'n.melnyk@example.com', '2001-02-05'),
(4, 'Козловський', 'Роман', 'Юрійович', '560763898', '+380932320403', NULL, '1990-05-11'),
(5, 'Лисенко', 'Наталія', 'Андріївна', '850306709', '+380507571801', 'lysenko.n@example.com', '2004-09-06'),
(6, 'Кравченко', 'Максим', 'Васильович', '198199432', '+380731990994', 'znquv1989@example.com', '1989-07-31'),
(7, 'Коваленко', 'Дарина', 'Юріївна', '277301865', '+380506920150', 'd.kovalenko@example.com', '2002-06-03'),
(8, 'Бойко', 'Олександр', 'Васильович', '464586407', '+380536407494', 'oxxa2005@example.com', '2005-01-17'),
(9, 'Шевчук', 'Світлана', 'Тарасівна', '991923289', '+380796889426', 'shevchuk.s@example.com', '1998-08-24'),
(10, 'Савченко', 'Андрій', 'Петрович', '348812904', '+380673341122', 'savchenko.a@example.com', '1997-03-19'),
(11, 'Бондаренко', 'Тарас', 'Ігорович', '412905618', '+380671148821', 't.bondarenko@example.com', '1996-11-14'),
(12, 'Поліщук', 'Оксана', 'Володимирівна', '638291045', '+380974521033', 'o.polishchuk@example.com', '1992-04-27'),
(13, 'Мороз', 'Денис', 'Сергійович', '529184730', '+380638901244', 'd.moroz@example.com', '2003-09-12'),
(14, 'Марченко', 'Вікторія', 'Олегівна', '804512396', '+380509234177', 'v.marchenko@example.com', '2000-12-08'),
(15, 'Руденко', 'Богдан', 'Миколайович', '376409182', '+380687712095', 'b.rudenko@example.com', '1987-01-23'),
(16, 'Гаврилюк', 'Соломія', 'Ярославівна', '915273640', '+380956120488', 's.havryliuk@example.com', '2006-03-30'),
(17, 'Петренко', 'Євген', 'Анатолійович', '142857390', '+380663409152', 'y.petrenko@example.com', '1994-06-18'),
(18, 'Климчук', 'Юлія', 'Богданівна', '680139472', '+380992847510', 'y.klymchuk@example.com', '1999-08-05'),
(19, 'Сидоренко', 'Артем', 'Віталійович', '759204813', '+380735581920', 'a.sydorenko@example.com', '2001-10-29'),
(20, 'Павленко', 'Марина', 'Іванівна', '294817506', '+380678043211', 'm.pavlenko@example.com', '1993-02-15'),
(21, 'Данилюк', 'Остап', 'Романович', '503728194', '+380961239845', 'o.danyliuk@example.com', '1985-12-01'),
(22, 'Захарченко', 'Аліна', 'Дмитрівна', '837195264', '+380934120789', NULL, '2009-05-22')
ON CONFLICT (passport_number) DO NOTHING;

-- 11. Видачі (30 записів: активні вчасні, прострочені, вчасно повернені, із запізненням, втрачені оплачені та неоплачені)
-- Години тестових операцій задано за київським часом.
DO $seed$
DECLARE
    seeded_loan_ids integer[];
BEGIN
    WITH inserted_loans AS (
        INSERT INTO loans (
            id, reader_id, book_copy_id, staff_user_id,
            issue_date, expected_return_date, actual_return_date,
            is_lost, payment_date, is_loss_paid,
            fixed_price, fixed_penalty_base, fixed_penalty_percent
        ) VALUES
        -- Повернута вчасно
        (1, 1, 1, 2, (CURRENT_DATE - 40 + TIME '09:22') AT TIME ZONE 'Europe/Kyiv', (CURRENT_DATE - INTERVAL '12 days')::date, (CURRENT_DATE - 15 + TIME '11:13') AT TIME ZONE 'Europe/Kyiv', FALSE, NULL, TRUE, 360.00, 1.00, 0.0300),
        -- Втрачена книга з несплаченим боргом
        (2, 1, 18, 2, (CURRENT_DATE - 35 + TIME '09:59') AT TIME ZONE 'Europe/Kyiv', (CURRENT_DATE - INTERVAL '7 days')::date, NULL, TRUE, NULL, FALSE, 310.00, 1.00, 0.0300),
        -- Повернута із запізненням, несплачений штраф (3 дні прострочки)
        (3, 1, 20, 2, (CURRENT_DATE - 45 + TIME '10:36') AT TIME ZONE 'Europe/Kyiv', (CURRENT_DATE - INTERVAL '17 days')::date, (CURRENT_DATE - 14 + TIME '12:59') AT TIME ZONE 'Europe/Kyiv', FALSE, NULL, FALSE, 340.00, 1.00, 0.0300),
        -- Активні видачі (на руках в межах строку)
        (4, 2, 2, 2, (CURRENT_DATE - 5 + TIME '11:13') AT TIME ZONE 'Europe/Kyiv', (CURRENT_DATE + INTERVAL '23 days')::date, NULL, FALSE, NULL, TRUE, 360.00, 1.00, 0.0300),
        (5, 3, 9, 2, (CURRENT_DATE - 8 + TIME '11:50') AT TIME ZONE 'Europe/Kyiv', (CURRENT_DATE + INTERVAL '20 days')::date, NULL, FALSE, NULL, TRUE, 410.00, 1.00, 0.0300),
        (6, 4, 12, 1, (CURRENT_DATE - 3 + TIME '12:27') AT TIME ZONE 'Europe/Kyiv', (CURRENT_DATE + INTERVAL '25 days')::date, NULL, FALSE, NULL, TRUE, 520.00, 1.00, 0.0300),
        (7, 5, 30, 1, (CURRENT_DATE - 2 + TIME '13:04') AT TIME ZONE 'Europe/Kyiv', (CURRENT_DATE + INTERVAL '12 days')::date, NULL, FALSE, NULL, TRUE, 650.00, 1.00, 0.0300),
        -- Прострочені активні видачі (на руках із прострочкою -> пеня зростає)
        (8, 6, 5, 2, (CURRENT_DATE - 38 + TIME '13:41') AT TIME ZONE 'Europe/Kyiv', (CURRENT_DATE - INTERVAL '10 days')::date, NULL, FALSE, NULL, FALSE, 320.00, 1.00, 0.0300),
        (9, 7, 16, 2, (CURRENT_DATE - 34 + TIME '14:18') AT TIME ZONE 'Europe/Kyiv', (CURRENT_DATE - INTERVAL '6 days')::date, NULL, FALSE, NULL, FALSE, 390.00, 1.00, 0.0300),
        -- Активна видача в межах строку (короткий строк для нового видання)
        (10, 8, 26, 1, (CURRENT_DATE - 4 + TIME '14:55') AT TIME ZONE 'Europe/Kyiv', (CURRENT_DATE + INTERVAL '10 days')::date, NULL, FALSE, NULL, TRUE, 420.00, 1.00, 0.0300),
        -- Додаткові активні видачі в межах строку
        (11, 9, 33, 2, (CURRENT_DATE - 6 + TIME '15:32') AT TIME ZONE 'Europe/Kyiv', (CURRENT_DATE + INTERVAL '22 days')::date, NULL, FALSE, NULL, TRUE, 340.00, 1.00, 0.0300),
        (12, 10, 44, 1, (CURRENT_DATE - 9 + TIME '16:09') AT TIME ZONE 'Europe/Kyiv', (CURRENT_DATE + INTERVAL '19 days')::date, NULL, FALSE, NULL, TRUE, 410.00, 1.00, 0.0300),
        (13, 22, 59, 2, (CURRENT_DATE - 1 + TIME '16:46') AT TIME ZONE 'Europe/Kyiv', (CURRENT_DATE + INTERVAL '13 days')::date, NULL, FALSE, NULL, TRUE, 430.00, 1.00, 0.0300),
        -- Додаткові прострочені активні видачі
        (14, 11, 36, 2, (CURRENT_DATE - 35 + TIME '17:23') AT TIME ZONE 'Europe/Kyiv', (CURRENT_DATE - INTERVAL '7 days')::date, NULL, FALSE, NULL, FALSE, 395.00, 1.00, 0.0300),
        (15, 12, 51, 1, (CURRENT_DATE - 31 + TIME '09:20') AT TIME ZONE 'Europe/Kyiv', (CURRENT_DATE - INTERVAL '3 days')::date, NULL, FALSE, NULL, FALSE, 510.00, 1.00, 0.0300),
        -- Втрачена книга з несплаченим боргом
        (16, 20, 39, 2, (CURRENT_DATE - 39 + TIME '09:57') AT TIME ZONE 'Europe/Kyiv', (CURRENT_DATE - INTERVAL '11 days')::date, NULL, TRUE, NULL, FALSE, 370.00, 1.00, 0.0300),
        -- Втрачена книга з повністю оплаченим боргом
        (17, 21, 46, 1, (CURRENT_DATE - 46 + TIME '10:34') AT TIME ZONE 'Europe/Kyiv', (CURRENT_DATE - INTERVAL '18 days')::date, (CURRENT_DATE - 15 + TIME '12:01') AT TIME ZONE 'Europe/Kyiv', TRUE, (CURRENT_DATE - 15 + TIME '15:28') AT TIME ZONE 'Europe/Kyiv', TRUE, 315.00, 1.00, 0.0300),
        -- Повернута із запізненням, несплачений штраф (4 дні прострочки)
        (18, 18, 37, 2, (CURRENT_DATE - 41 + TIME '11:11') AT TIME ZONE 'Europe/Kyiv', (CURRENT_DATE - INTERVAL '13 days')::date, (CURRENT_DATE - 9 + TIME '12:54') AT TIME ZONE 'Europe/Kyiv', FALSE, NULL, FALSE, 395.00, 1.00, 0.0300),
        -- Повернута із запізненням, штраф вже оплачено
        (19, 19, 48, 2, (CURRENT_DATE - 50 + TIME '11:48') AT TIME ZONE 'Europe/Kyiv', (CURRENT_DATE - INTERVAL '22 days')::date, (CURRENT_DATE - 18 + TIME '13:47') AT TIME ZONE 'Europe/Kyiv', FALSE, (CURRENT_DATE - 16 + TIME '16:26') AT TIME ZONE 'Europe/Kyiv', TRUE, 330.00, 1.00, 0.0300),
        -- Вчасно повернені книги (історія операцій)
        (20, 9, 4, 2, (CURRENT_DATE - 52 + TIME '12:25') AT TIME ZONE 'Europe/Kyiv', (CURRENT_DATE - INTERVAL '24 days')::date, (CURRENT_DATE - 28 + TIME '14:40') AT TIME ZONE 'Europe/Kyiv', FALSE, NULL, TRUE, 320.00, 1.00, 0.0300),
        (21, 10, 6, 1, (CURRENT_DATE - 48 + TIME '13:02') AT TIME ZONE 'Europe/Kyiv', (CURRENT_DATE - INTERVAL '20 days')::date, (CURRENT_DATE - 22 + TIME '15:33') AT TIME ZONE 'Europe/Kyiv', FALSE, NULL, TRUE, 290.00, 1.00, 0.0300),
        (22, 13, 8, 2, (CURRENT_DATE - 32 + TIME '13:39') AT TIME ZONE 'Europe/Kyiv', (CURRENT_DATE - INTERVAL '4 days')::date, (CURRENT_DATE - 7 + TIME '16:26') AT TIME ZONE 'Europe/Kyiv', FALSE, NULL, TRUE, 410.00, 1.00, 0.0300),
        (23, 14, 11, 1, (CURRENT_DATE - 29 + TIME '14:16') AT TIME ZONE 'Europe/Kyiv', (CURRENT_DATE - INTERVAL '1 day')::date, (CURRENT_DATE - 5 + TIME '10:39') AT TIME ZONE 'Europe/Kyiv', FALSE, NULL, TRUE, 520.00, 1.00, 0.0300),
        (24, 15, 13, 2, (CURRENT_DATE - 25 + TIME '14:53') AT TIME ZONE 'Europe/Kyiv', (CURRENT_DATE + INTERVAL '3 days')::date, (CURRENT_DATE - 3 + TIME '11:32') AT TIME ZONE 'Europe/Kyiv', FALSE, NULL, TRUE, 520.00, 1.00, 0.0300),
        (25, 16, 3, 1, (CURRENT_DATE - 27 + TIME '15:30') AT TIME ZONE 'Europe/Kyiv', (CURRENT_DATE + INTERVAL '1 day')::date, (CURRENT_DATE - 6 + TIME '12:25') AT TIME ZONE 'Europe/Kyiv', FALSE, NULL, TRUE, 360.00, 1.00, 0.0300),
        (26, 17, 14, 2, (CURRENT_DATE - 36 + TIME '16:07') AT TIME ZONE 'Europe/Kyiv', (CURRENT_DATE - INTERVAL '8 days')::date, (CURRENT_DATE - 10 + TIME '13:18') AT TIME ZONE 'Europe/Kyiv', FALSE, NULL, TRUE, 350.00, 1.00, 0.0300),
        (27, 13, 19, 2, (CURRENT_DATE - 24 + TIME '16:44') AT TIME ZONE 'Europe/Kyiv', (CURRENT_DATE + INTERVAL '4 days')::date, (CURRENT_DATE - 2 + TIME '14:11') AT TIME ZONE 'Europe/Kyiv', FALSE, NULL, TRUE, 310.00, 1.00, 0.0300),
        (28, 14, 23, 1, (CURRENT_DATE - 21 + TIME '17:21') AT TIME ZONE 'Europe/Kyiv', (CURRENT_DATE + INTERVAL '7 days')::date, (CURRENT_DATE - 1 + TIME '15:04') AT TIME ZONE 'Europe/Kyiv', FALSE, NULL, TRUE, 380.00, 1.00, 0.0300),
        (29, 16, 28, 1, (CURRENT_DATE - 20 + TIME '09:18') AT TIME ZONE 'Europe/Kyiv', (CURRENT_DATE - INTERVAL '6 days')::date, (CURRENT_DATE - 8 + TIME '15:57') AT TIME ZONE 'Europe/Kyiv', FALSE, NULL, TRUE, 650.00, 1.00, 0.0300),
        (30, 17, 32, 2, (CURRENT_DATE - 30 + TIME '09:55') AT TIME ZONE 'Europe/Kyiv', (CURRENT_DATE - INTERVAL '2 days')::date, (CURRENT_DATE - 4 + TIME '16:50') AT TIME ZONE 'Europe/Kyiv', FALSE, NULL, TRUE, 340.00, 1.00, 0.0300)
        ON CONFLICT DO NOTHING
        RETURNING id
    )
    SELECT array_agg(id) INTO seeded_loan_ids
    FROM inserted_loans;

    -- Час записів аудиту відповідає часу щойно доданих тестових видач.
    UPDATE audit_logs AS audit
    SET created_at = loan.issue_date
    FROM loans AS loan
    WHERE loan.id = ANY (seeded_loan_ids)
      AND audit.table_name = 'loans'
      AND audit.record_id = loan.id
      AND audit.action = 'ISSUE'
      AND audit.created_at = CURRENT_TIMESTAMP;
END;
$seed$;

-- Синхронізація послідовностей SERIAL (щоб нові INSERT не конфліктували з явно заданими ID)
SELECT setval(pg_get_serial_sequence('staff_users', 'id'), COALESCE((SELECT MAX(id) FROM staff_users), 1));
SELECT setval(pg_get_serial_sequence('publishers', 'id'), COALESCE((SELECT MAX(id) FROM publishers), 1));
SELECT setval(pg_get_serial_sequence('authors', 'id'), COALESCE((SELECT MAX(id) FROM authors), 1));
SELECT setval(pg_get_serial_sequence('tags', 'id'), COALESCE((SELECT MAX(id) FROM tags), 1));
SELECT setval(pg_get_serial_sequence('books', 'id'), COALESCE((SELECT MAX(id) FROM books), 1));
SELECT setval(pg_get_serial_sequence('book_copies', 'id'), COALESCE((SELECT MAX(id) FROM book_copies), 1));
SELECT setval(pg_get_serial_sequence('readers', 'id'), COALESCE((SELECT MAX(id) FROM readers), 1));
SELECT setval(pg_get_serial_sequence('loans', 'id'), COALESCE((SELECT MAX(id) FROM loans), 1));
SELECT setval(pg_get_serial_sequence('audit_logs', 'id'), COALESCE((SELECT MAX(id) FROM audit_logs), 1));

-- Оновлення статистики планувальника та pg_stat_user_tables після заповнення БД
SELECT pg_stat_force_next_flush();
ANALYZE;
