# «ОСТРИЁ» — информационная система барбершопа

[![CI](https://github.com/Ali77707/barberpro-plus/actions/workflows/ci.yml/badge.svg)](https://github.com/Ali77707/barberpro-plus/actions/workflows/ci.yml)

Курсовой проект по МДК 11.01 «Технология разработки и защиты баз данных».
Автор: Машезов Алибек Муаедович, группа П-3-23.

Система для сети барбершопов. Что в ней есть:
- прайс услуг по категориям, запись на приём без регистрации и проверка статуса визита по номеру и телефону;
- запись клиента на приём с выбором услуги и барбера;
- открытие визита по записи и назначение барбера;
- услуги и товары в визите;
- склад расходных материалов и товаров;
- счёт и оплата;
- отзывы клиентов;
- журнал аудита.

## Ссылки

| Что | Адрес |
|---|---|
| Сайт (клиенты и сотрудники) | https://barberpro-plus-web.onrender.com |
| Админ-панель | https://barberpro-plus-admin.onrender.com |
| Api (Swagger) | https://barberpro-plus-api.onrender.com/swagger |
| Сервис статистики | https://barberpro-plus-stats.onrender.com/api/health |

> Сервисы стоят на бесплатном тарифе Render и засыпают через 15 минут без запросов.
> Первый заход после сна ждёт около минуты. Если сайт показал «Сервер ответил 502/503»,
> значит Api ещё просыпается: подождите полминуты и нажмите «Повторить».

## Учётные записи для проверки

У всех пароль `BarberPro2026!`.

| Роль | Сотрудник | Email | Где работает |
|---|---|---|---|
| Администратор БД | Дорохов Виктор Станиславович | `dorohov@barberpro.ru` | админ-панель |
| Приёмщик | Романова Ирина Павловна | `romanova@barberpro.ru` | сайт → «Заявки», «Записи», «Клиенты» |
| Приёмщик | Ковалёв Тимур Русланович | `kovalev@barberpro.ru` | сайт → «Заявки», «Записи», «Клиенты» |
| Закупщик | Захаров Руслан Маратович | `zaharov@barberpro.ru` | сайт → «Склад» |
| Барбер | Гумеров Азат Ильдарович | `gumerov@barberpro.ru` | сайт → «Мои визиты» |
| Барбер | Данилов Матвей Сергеевич | `danilov@barberpro.ru` | сайт → «Мои визиты» |
| Барбер | Сафина Алина Рустамовна | `safina@barberpro.ru` | сайт → «Мои визиты» |
| Клиент | Тихонов Артур Эдуардович | `tikhonov.ae@mail.ru` | сайт → «Личный кабинет» |
| Клиент | Юсупова Камила Артёмовна | `yusupova.ka@yandex.ru` | сайт → «Личный кабинет» |

Новый клиент может зарегистрироваться на сайте сам или оставить заявку без регистрации — её обработает приёмщик. Сотрудников заводит администратор в админ-панели.

Статус визита на главной без входа: номер визита и 4 последние цифры телефона клиента, например `ВЗ-2026-00002` и `5678`.
После 5 неверных попыток номер закрывается на 15 минут, а открытые формы ограничены по частоте запросов с одного IP.

У сайта и админ-панели есть светлая и тёмная тема: по умолчанию как в системе, переключатель в шапке (в админке — внизу меню).

## Схема

```
Клиент, сотрудник ──► Web   (ASP.NET Core MVC) ───┐
                                                  ├──► Api (ASP.NET Core Web API) ──► PostgreSQL (Supabase)
Администратор ─────► Admin (ASP.NET Core MVC) ────┤                                        ▲
                                                  └──► Stats (микросервис статистики) ─────┘ только чтение
```

- **К базе подключается только Api.** Web и Admin получают данные от него по HTTP через типизированный `ApiClient`.
- **Stats** читает базу под отдельной ролью `barberpro_stats`. Ей видны только представления статистики, таблицы нет.
- **Вход.** Api выдаёт JWT, который живёт 15 минут, и refresh-токен на 7 дней. Web и Admin кладут оба токена в свою cookie: HttpOnly, Secure, SameSite=Lax. `TokenHandler` подставляет `Bearer` в каждый запрос к Api, а на ответ 401 один раз обновляет токен.

### Проекты

```
ОСТРИЁ.sln
├─ src/BarberPro.Shared   DTO, роли, подписи статусов, правила переходов (без EF и без БД)
├─ src/BarberPro.Api      Web API: EF Core + Npgsql, JWT, сервисы с бизнес-правилами, Swagger
├─ src/BarberPro.Admin    админ-панель: CRUD, корзина, пользователи, журнал, статистика
├─ src/BarberPro.Web      сайт: прайс, кабинет клиента, места приёмщика, барбера, закупщика
├─ src/BarberPro.Stats    микросервис статистики для графиков админ-панели
├─ tests/BarberPro.Api.Tests   xUnit: модульные и интеграционные тесты (Testcontainers)
└─ db/                     schema.sql (из миграций) и roles.sql (роли БД)
```

### База данных

Таблиц 16:
- `roles`, `users`, `refresh_tokens`;
- `clients`, `appointments`, `booking_requests` (заявки с сайта);
- `services`, `products`, `visits`, `visit_services`, `visit_products`;
- `invoices`, `payments`, `reviews`, `stock_moves`;
- `audit_log`.

Что ещё есть в схеме:
- **Ограничения:** внешние ключи, уникальные индексы, CHECK.
- **Логика на PL/pgSQL:** триггеры переходов статусов, аудита и складских остатков, процедуры `sp_*`, представления `v_*`.
- **Корзина** у клиентов, услуг, товаров и пользователей: поле `deleted_at` и глобальный фильтр EF.
- **RLS** включён на всех таблицах без правил. Владельцу (Api) он не мешает, а всем остальным закрывает доступ.

Схема создаётся **миграциями EF Core**. Первая миграция `Initial` выполняет SQL-скрипты из `src/BarberPro.Api/Data/Sql`.

**Api сам применяет миграции при старте** (`Database.Migrate()`). Если база пустая, он заливает тестовые данные из `seed.sql`. Поэтому на новой базе ничего вручную запускать не нужно.

Скрипт для отчёта пересобирается после каждой миграции. Инструмент `dotnet-ef` закреплён в `dotnet-tools.json`, поэтому сначала выполните `dotnet tool restore`:
```bash
dotnet tool restore
dotnet ef migrations script --idempotent --project src/BarberPro.Api -o db/schema.sql
```

## Запуск на своём ПК

Что нужно установить:
- .NET SDK 10;
- PostgreSQL 17, локально или в Docker;
- Docker Desktop — только для тестов.

### 1. База

Подойдёт любой PostgreSQL 17. Например, в Docker:
```bash
docker run -d --name barberpro-db -e POSTGRES_PASSWORD=<пароль> -p 5433:5432 postgres:17
```
Создавать базу и таблицы не нужно: Api сделает это при первом запуске.

### 2. Секреты

Пароли и ключи в репозиторий не попадают. В `appsettings.json` для них только пустые заглушки, а настоящие значения задаются через `dotnet user-secrets`:

| Проект | Ключ | Что это |
|---|---|---|
| BarberPro.Api | `ConnectionStrings:Default` | строка подключения владельца БД |
| BarberPro.Api | `Jwt:Key` | ключ подписи JWT, не короче 32 символов |
| BarberPro.Stats | `ConnectionStrings:Stats` | строка подключения под ролью `barberpro_stats` |
| BarberPro.Stats | `Jwt:Key` | тот же ключ, что у Api |

Пример команд (значения свои):
```bash
dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5433;Database=barberpro_dev;Username=postgres;Password=<пароль>" --project src/BarberPro.Api
dotnet user-secrets set "Jwt:Key" "<длинный случайный ключ>" --project src/BarberPro.Api
```

Роль `barberpro_stats` создаётся скриптом `db/roles.sql`. Запускать его нужно после первого запуска Api, когда в базе уже есть представления статистики. Перед запуском замените в скрипте пароль-заглушку:
```bash
psql -h localhost -p 5433 -U postgres -d barberpro_dev -f db/roles.sql
```

Адреса Api и Stats для Web и Admin уже прописаны в `appsettings.Development.json` (`Api:BaseUrl`, `Stats:BaseUrl`).

### 3. Запуск

В Rider или Visual Studio сделайте конфигурацию, которая запускает несколько проектов сразу: в Rider это Compound, в Visual Studio — Multiple startup projects. Добавьте в неё Api, Stats, Web и Admin. Либо запустите каждый проект в своём терминале:
```bash
dotnet run --project src/BarberPro.Api
dotnet run --project src/BarberPro.Stats
dotnet run --project src/BarberPro.Web
dotnet run --project src/BarberPro.Admin
```

| Проект | Адрес |
|---|---|
| Api | http://localhost:5146/swagger |
| Stats | http://localhost:5110/api/health |
| Web | http://localhost:5277 |
| Admin | http://localhost:5090 |

### 4. Тесты

```bash
dotnet test
```
Всего 90 тестов:
- **Модульные** (`RulesTests`): бизнес-правила без базы. Переходы статусов по ролям, запись на приём, сортировка, формат ошибок.
- **Интеграционные:** `WebApplicationFactory` и настоящий PostgreSQL 17 в Docker (Testcontainers). Вход, 401/403 по ролям, 422 по полям, 409 при конфликтах, фильтры и страницы списков, полный путь визита от записи до оплаты, заявка с сайта и проверка статуса визита по номеру.

Для интеграционных тестов должен быть запущен Docker Desktop.

## Публикация

Сервисы — на **Render** (4 Web Service, Runtime: Docker), база — в **Supabase** (PostgreSQL).

### Supabase

1. **Проект:** регион Central EU (Frankfurt), **Data API выключен**: в базу ходит только наш Api.
2. **Подключение** — через **Session pooler** (порт 5432). Прямое подключение работает только по IPv6.
   ```
   Host=<host>.pooler.supabase.com;Port=5432;Database=postgres;Username=postgres.<id>;Password=<пароль>;SSL Mode=Require
   ```
3. **Роль для Stats:** после первого запуска Api выполнить `db/roles.sql` в SQL Editor, подставив свой пароль. Скрипт ещё и забирает права у служебных ролей Supabase `anon` и `authenticated`.

### Render

У каждого сервиса: Root Directory — корень репозитория, Dockerfile Path — `./src/<Проект>/Dockerfile`. Dockerfile многоэтапные: сборка на `sdk:10.0`, запуск на `aspnet:10.0` не от root. Порт приходит в переменной `PORT`.

| Сервис | Dockerfile Path | Переменные окружения | Health Check |
|---|---|---|---|
| barberpro-plus-api | `./src/BarberPro.Api/Dockerfile` | `ConnectionStrings__Default`, `Jwt__Key` | `/api/health` |
| barberpro-plus-stats | `./src/BarberPro.Stats/Dockerfile` | `ConnectionStrings__Stats`, `Jwt__Key` | `/api/health` |
| barberpro-plus-web | `./src/BarberPro.Web/Dockerfile` | `Api__BaseUrl` | `/Account/Login` |
| barberpro-plus-admin | `./src/BarberPro.Admin/Dockerfile` | `Api__BaseUrl`, `Stats__BaseUrl` | `/Account/Login` |

- `ASPNETCORE_ENVIRONMENT=Production` уже задан в Dockerfile.
- За прокси Render включены `ForwardedHeaders`: приложение видит, что запрос пришёл по HTTPS, поэтому cookie получает флаг Secure.
- Render сам пересобирает сервисы после push в `main` (Auto-Deploy).

Образ можно собрать и у себя, из корня репозитория:
```bash
docker build -f src/BarberPro.Api/Dockerfile -t barberpro-api .
```

### Ограничения бесплатных тарифов

- **Render** усыпляет сервис через 15 минут без запросов, и первый заход ждёт около минуты. После сна или передеплоя нужно войти заново: ключи шифрования cookie живут внутри контейнера.
- **Supabase** ставит проект на паузу после 7 дней без активности. Возобновляется он кнопкой в панели, данные сохраняются.

## Роли БД и резервное копирование

Подробно описано в [db/README.md](db/README.md):
- **Роли и права:** роли PostgreSQL и приложения, RLS.
- **Регламент:** ночная полная копия, хранение 14 дней, еженедельная проверка восстановления.
- **Скрипты:** `db/backup.ps1` и `db/restore-test.ps1`.
- **Порядок восстановления** после сбоя и протокол проверок.

## CI

`.github/workflows/ci.yml` запускается на push и pull request в `main`:

restore → build `-warnaserror` → `dotnet format --verify-no-changes` → `dotnet test`

Секреты в CI не нужны: тесты поднимают свою базу в Docker.
