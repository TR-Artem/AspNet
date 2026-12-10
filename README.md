# МедЦентр — веб-приложение полного цикла на ASP.NET Core

Онлайн-запись в медицинский центр: расписание врачей, свободные слоты, бронирование,
кабинеты пациента / врача / администратора, уведомления в реальном времени и REST API.

Проект полностью закрывает шесть технологических блоков итогового ТЗ:
**Razor Pages, AJAX, REST API + JWT + Swagger, SignalR, EF Core, безопасность (Identity, роли,
политики, CSRF, CSP, security headers)**.

## Стек

- .NET 8, ASP.NET Core (Razor Pages + Web API)
- EF Core 8 + SQLite (миграции, Fluent API, seed в коде)
- ASP.NET Core Identity (cookie) + JWT (Bearer) для API
- SignalR (WebSocket с автоматическим переподключением)
- Swagger / Swashbuckle
- Собственные CSS и JavaScript, без фронтенд-сборки

## Быстрый старт

Требуется [.NET SDK 8](https://dotnet.microsoft.com/download) и инструмент EF Core:

```bash
dotnet tool install --global dotnet-ef --version 8.0.11
dotnet restore
dotnet ef database update --project src/MedCenter
dotnet run --project src/MedCenter
```

Открыть: **http://localhost:5080**<br>
Swagger: **http://localhost:5080/swagger**<br>
База: `src/MedCenter/medcenter.db` (создаётся автоматически, seed выполняется при старте).

Можно не выполнять `dotnet ef database update` вручную: приложение применяет миграции
при запуске. Команда выше нужна, чтобы показать требование ТЗ «база разворачивается
одной командой».

## Демо-доступы

Пароли создаются командой seed (выполняется при первом запуске).

| Роль | Логин | Пароль | Куда попадает |
|---|---|---|---|
| Администратор | `admin@medcenter.local` | `Admin123!` | `/Admin/Dashboard` |
| Врач | `doctor@medcenter.local` | `Doctor123!` | `/Doctor/Dashboard` |
| Пациент | `patient@medcenter.local` | `Patient123!` | `/MyAppointments` |
| Второй пациент | `patient2@medcenter.local` | `Patient123!` | `/MyAppointments` |

Seed создаёт 5 специальностей, 4 кабинета, 4 услуги, 3 врачей с профилями,
расписание на неделю, слоты и демонстрационные записи.

## Реализация требований ТЗ

### Блок 1. Razor Pages — основа приложения

| Требование | Где реализовано |
|---|---|
| ≥5 страниц с разными маршрутами | `/`, `/Doctors`, `/Doctors/Slots/{id}`, `/Booking/{slotId}`, `/MyAppointments`, `/Doctor/Dashboard`, `/Admin/Dashboard`, `/Admin/Users`, `/Admin/Schedule`, `/Account/*` |
| ≥2 формы с серверной валидацией (Data Annotations) | `Pages/Account/Register.cshtml.cs`, `Pages/Booking/Index.cshtml.cs`, `Pages/Admin/Users.cshtml.cs`, `Pages/Admin/Schedule.cshtml.cs` |
| Серверный рендеринг данных из БД | `Pages/Doctors/Index`, `Pages/Doctors/Slots`, `Pages/MyAppointments`, дашборды |
| Layout с навигацией по ролям | `Pages/Shared/_Layout.cshtml` |
| Tag Helpers | `asp-page`, `asp-route-*`, `asp-for`, `asp-validation-for`, `asp-validation-summary` |

### Блок 2. AJAX

Реализовано 5 действий без перезагрузки страницы (`wwwroot/js/app.js`):

1. Отмена записи пациентом (`/MyAppointments?handler=Cancel`).
2. Подтверждение записи врачом (`/Doctor/Dashboard?handler=Confirm`).
3. Отметка явки / неявки (`/Doctor/Dashboard?handler=Attendance`).
4. Блокировка / разблокировка слота (`/Doctor/Dashboard?handler=BlockSlot`).
5. Блокировка пользователя администратором (`/Admin/Users?handler=ToggleLock`).

Все запросы:
- отправляют антифоргери-токен в заголовке `X-CSRF-TOKEN`, взятый из
  `<meta name="csrf-token">`;
- обновляют только нужный фрагмент DOM (бейдж статуса, строку слота, кнопку);
- обрабатывают ошибки: 401 → сообщение и редирект на вход, 403 → «недостаточно прав»,
  400 → сообщение сервера, сеть → «ошибка сети».
- AJAX-запрос без токена возвращает **400 Bad Request**.

### Блок 3. REST API

| Требование | Реализация |
|---|---|
| API-контроллеры | `Controllers/Api/AuthController.cs`, `Controllers/Api/V1/AppointmentsV1Controller.cs`, `Controllers/Api/V2/AppointmentsV2Controller.cs` |
| Полный CRUD | GET список, GET по ID, POST, PUT, DELETE для `/api/v1/appointments` и `/api/v2/appointments` |
| HTTP-статусы | 200, 201 + `Location`, 204, 400 (`ProblemDetails`), 401, 403, 404 |
| DTO | `Dtos/AppointmentDtos.cs`, маппинг в `Services/AppointmentMapper.cs` |
| Версионирование | `/api/v1/...` и `/api/v2/...`; v2 добавляет `roomNumber`, `durationMinutes`, `totalPrice`, `services` |
| JWT | `Services/JwtTokenService.cs`, срок жизни 60 минут |
| Логин | `POST /api/auth/login` → `SignInManager.CheckPasswordSignInAsync` + claims (ID, e-mail, роли) |
| Авторизация | `[Authorize(AuthenticationSchemes = Bearer)]`, `UserId` из claims, пациент видит только свои, админ — все |
| Swagger | `/swagger`, схема Bearer JWT подключена |
| `.http` | `MedCenter.http` — все эндпоинты, логин и запросы с токеном |

Пример:

```bash
curl -X POST http://localhost:5080/api/auth/login \
  -H "Content-Type: application/json" \
  -d '{"email":"patient@medcenter.local","password":"Patient123!"}'

curl http://localhost:5080/api/v1/appointments \
  -H "Authorization: Bearer <token>"
```

### Блок 4. SignalR

- Хаб: `Hubs/NotificationHub.cs`, маршрут `/hubs/notifications`, защищён `[Authorize]`.
- Группы: `user:{id}`, `role:Admin`, `role:Doctor`.
- События: `AppointmentCreated`, `AppointmentStatusChanged`, `SlotBlocked`, `PresenceChanged`.
- Отправка из бизнес-сервиса через `IHubContext<NotificationHub>` — `Services/AppointmentManager.cs`.
- Жизненный цикл: `OnConnectedAsync` / `OnDisconnectedAsync`, счётчик онлайн-пользователей
  (`Hubs/PresenceTracker.cs`), логирование.
- Переподключение: клиент `withAutomaticReconnect`, после восстановления вызывает
  `RejoinGroups` и заново вступает в группы (`wwwroot/js/realtime.js`).
- Интерфейс: бейджи статусов и лента событий обновляются мгновенно на страницах
  пациента, врача и администратора.

### Блок 5. EF Core — база данных

Таблицы: `AspNetUsers`, `AspNetRoles`, `Specialties`, `DoctorProfiles`, `DoctorSpecialties`,
`Rooms`, `Schedules`, `TimeSlots`, `Appointments`, `MedicalServices`, `AppointmentServices`.

| Требование | Где |
|---|---|
| ≥5 таблиц со связями | `Models/*`, `Data/AppDbContext.cs` |
| 1:M | врач → расписания, расписание → слоты, слот → записи, пациент → записи |
| M:N через явную сущность | `DoctorSpecialty` (врач ↔ специальность), `AppointmentService` (запись ↔ услуга) |
| Составной PK | `DoctorSpecialty(DoctorProfileId, SpecialtyId)`, `AppointmentService(AppointmentId, MedicalServiceId)` |
| Миграции | `Migrations/*`, `dotnet ef database update` |
| Seed в коде, не в миграции | `Data/DbSeeder.cs` |
| ≥2 индекса | `Appointment.Status`, `Appointment.CreatedAt`, `Appointment(PatientId, CreatedAt)`, `TimeSlot(DoctorProfileId, StartAt)` |
| Fluent API (≥3 настройки) | `OnModelCreating`: `HasMaxLength`, `HasPrecision(10,2)`, `OnDelete`, `HasIndex`, `HasKey` |
| Навигационные свойства в обе стороны | `DoctorProfile.Schedules/Slots`, `TimeSlot.Appointments`, `ApplicationUser.Appointments` и т.д. |

### Блок 6. Безопасность

**6.1 Identity**
- `ApplicationUser : IdentityUser` с `FullName`, `Phone`, `CreatedAt`.
- Пароль: минимум 6 символов, обязательна цифра.
- Блокировка после 5 неудачных попыток на 15 минут (`Lockout`).
- `Register` / `Login` с серверной валидацией; после регистрации — автоматический вход
  и редирект на главную.
- `Logout` — только POST; GET не разлогинивает (`Pages/Account/Logout.cshtml.cs`).
- На главной и во всех страницах — имя пользователя и кнопка «Выйти».

**6.2 Роли**
- Роли `Admin`, `Doctor`, `Patient` создаются при старте.
- Новому пользователю назначается `Patient`.
- Seed-админ создаётся идемпотентно (`DbSeeder.EnsureUserAsync`).
- Страницы `/Admin/*` закрыты `[Authorize(Roles = "Admin")]`.
- Аноним → редирект на логин, авторизованный без роли → **403**.

**6.3 Политики**
- `Authorization/AppointmentOwnerHandler.cs` — custom policy `CanManageAppointment`.
- Владелец определяется по `PatientId` из claims, админ может всё.
- `IAuthorizationService.AuthorizeAsync(User, appointment, "CanManageAppointment")`
  используется на странице «Мои записи»; кнопка «Отменить» показывается только при успехе.

**6.4 JWT**
- Две схемы: cookie (Razor Pages) и JWT (API).
- Секрет в `appsettings.json`, длина > 32 символов.
- Claims: ID пользователя, e-mail, роли; срок жизни 60 минут.
- Все API-эндпоинты защищены; без токена — 401 + ProblemDetails.
- `PatientId` при создании берётся из claims, а не из тела.
- Swagger принимает JWT.

**6.5 CSRF**
- Razor Pages валидируют антифоргери-токен автоматически.
- Глобальный `AutoValidateAntiforgeryTokenAttribute` для MVC-контроллеров.
- AJAX отправляет `X-CSRF-TOKEN` из `<meta name="csrf-token">`.
- Сервер читает токен из этого заголовка (`AddAntiforgery(o => o.HeaderName = ...)`).
- POST без токена → **400**.

**6.6 XSS и заголовки**
- Razor экранирует пользовательский ввод; проверено на `<script>alert('XSS')</script>`.
- CSP без inline-скриптов: `script-src 'self'`, `style-src 'self'`; SignalR-клиент
  лежит в `wwwroot/lib`, внешние CDN не используются.
- Заголовки: `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`,
  `Referrer-Policy: strict-origin-when-cross-origin`, `Strict-Transport-Security`,
  `Permissions-Policy`.
- CSP для Swagger UI ослаблен только на `/swagger` (его UI использует inline-скрипты).

## Структура

```text
AspNet/
├── MedCenter.http                  # все запросы к API
├── MedCenter.sln
├── src/MedCenter/
│   ├── Authorization/              # custom policy + handler
│   ├── Controllers/Api/            # Auth, V1, V2
│   ├── Data/                       # DbContext + seed
│   ├── Dtos/                       # контракты API
│   ├── Hubs/                       # SignalR хаб и presence tracker
│   ├── Middleware/                 # security headers + CSP
│   ├── Migrations/                 # EF Core миграции
│   ├── Models/                     # сущности
│   ├── Pages/                      # Razor Pages
│   ├── Services/                   # бизнес-логика, JWT, маппинг
│   └── wwwroot/                    # CSS, JS
├── tests/RealtimeProbe/            # проверка SignalR end-to-end
└── docs/VERIFICATION.md            # отчёт о проверке требований
```

## Документация

- [`docs/VERIFICATION.md`](docs/VERIFICATION.md) — отчёт о проверке требований ТЗ.
- [`docs/PRESENTATION.md`](docs/PRESENTATION.md) — тезисы презентации, сценарий демонстрации и ответы на 20 вопросов.
- [`docs/MedCenter-Presentation.pptx`](docs/MedCenter-Presentation.pptx) — готовая презентация на 15 слайдов.
- [`docs/MedCenter-Presentation.pdf`](docs/MedCenter-Presentation.pdf) — та же презентация в PDF.

## Скриншоты

| Главная | Кабинет врача и SignalR |
|---|---|
| ![Главная](docs/screenshots/01-home.png) | ![Кабинет врача](docs/screenshots/08-doctor-live.png) |

| Панель администратора | Swagger |
|---|---|
| ![Админ-панель](docs/screenshots/03-admin-dashboard.png) | ![Swagger](docs/screenshots/02-swagger.png) |

## Проверка

```bash
dotnet build
dotnet ef database update --project src/MedCenter
dotnet run --project src/MedCenter

# в другом терминале
python3 tests/smoke/smoke.py http://localhost:5080
python3 tests/smoke/pages.py http://localhost:5080
dotnet run --project tests/RealtimeProbe -- http://localhost:5080 17
```

Подробный отчёт: [`docs/VERIFICATION.md`](docs/VERIFICATION.md).

## Примечания

- SQLite выбран для простого запуска без внешней СУБД; EF Core-код и миграции
  переносимы на PostgreSQL заменой провайдера.
- Демо-расписание создаётся на 7 дней от даты первого запуска. Если база
  устарела, удалите `src/MedCenter/medcenter.db` и перезапустите приложение —
  seed создаст актуальные слоты.
- `Jwt:Key` в `appsettings.json` — демонстрационный. На реальном стенде задайте
  свой секрет через переменную окружения `Jwt__Key`.
- Swagger доступен всегда, чтобы его можно было показать на защите.
