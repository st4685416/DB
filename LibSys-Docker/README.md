# LibSys (PostgreSQL 19 + Docker + ASP.NET Core 11)

Інформаційна система обліку книжкового фонду та адміністрування бази даних бібліотеки.

## Стек технологій
- **СУБД:** PostgreSQL 19 (`postgres:19-alpine`, том `/var/lib/postgresql`) — нормалізована схема (3НФ, 12 таблиць), 3 ENUM-типи, 28 індексів (уключно з частковим `idx_loans_unpaid`), 4 представлення (`VIEW`), функція PL/pgSQL `fn_calculate_loan_debt`, 7 тригерів і роль `libsys_readonly`.
- **Бекенд:** C# 15 / ASP.NET Core 11 Web API + Entity Framework Core 11 + Npgsql 11.0.0.
- **Фронтенд:** HTML5, CSS3 та Vanilla JavaScript (SPA зі світлою/темною темою і Read-Only SQL-консоллю).
- **Контейнеризація:** Docker та Docker Compose (`libsys_postgres` + `libsys_web`).

## Структура БД
- `db/init.sql` — DDL-скрипт створення типів ENUM, таблиць, індексів, функцій, тригерів, VIEW і ролі `libsys_readonly`.
- `db/seed.sql` — стартове заповнення довідників, книг, примірників, читачів та операцій.
- `db/queries.sql` — набір контрольних інформаційно-пошукових SQL-запитів та перевірки `EXPLAIN ANALYZE` і ролі `libsys_readonly`.

## Швидкий запуск
```bash
docker compose up -d --build
```
Веб-застосунок доступний за адресою: `http://localhost:5000`

### Демо-облікові записи
- **Адміністратор БД:** `admin` / `admin123`
- **Бібліотекар:** `librarian` / `librarian123`
