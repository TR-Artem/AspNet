# Отчёт о проверке требований итогового ТЗ

Окружение проверки: macOS (arm64), .NET SDK 8.0.428, SQLite, Kestrel.
Дата: 11.12.2026.

## Как воспроизвести

```bash
dotnet build
dotnet ef database update --project src/MedCenter
dotnet run --project src/MedCenter
```

Приложение: `http://localhost:5080`, Swagger: `http://localhost:5080/swagger`.

```bash
python3 tests/smoke/smoke.py http://localhost:5080
dotnet run --project tests/RealtimeProbe -- http://localhost:5080 17
```

## Итог

| Блок ТЗ | Статус |
|---|---|
| 1. Razor Pages | ✅ выполнено |
| 2. AJAX | ✅ выполнено (5 действий) |
| 3. REST API + JWT + Swagger | ✅ выполнено |
| 4. SignalR | ✅ выполнено |
| 5. EF Core | ✅ выполнено |
| 6. Безопасность | ✅ выполнено |
| Сдача: `.http`, Swagger, README, презентация | ✅ `.http`, Swagger, README, `docs/PRESENTATION.md`, `.pptx`, `.pdf` |

Автоматические проверки: **48/48** (`tests/smoke/smoke.py`), **11/11**
(`tests/smoke/pages.py`) и **PASS** real-time probe.

---

## Блок 1. Razor Pages

| Требование | Доказательство |
|---|---|
| ≥5 страниц с разными маршрутами | `/`, `/Doctors`, `/Doctors/Slots/1`, `/Booking/3`, `/MyAppointments`, `/Doctor/Dashboard`, `/Admin/Dashboard`, `/Admin/Users`, `/Admin/Schedule`, `/Account/Login`, `/Account/Register`, `/Account/Profile` |
| ≥2 формы с Data Annotations и выводом ошибок | `Pages/Account/Register.cshtml.cs` (`[Required]`, `[EmailAddress]`, `[MinLength]`, `[Compare]`), `Pages/Booking/Index.cshtml.cs` (`[Required]`, `[StringLength]`), `Pages/Admin/Users.cshtml.cs`, `Pages/Admin/Schedule.cshtml.cs` |
| Серверный рендеринг из БД | `Pages/Doctors/Index.cshtml`, `Pages/Doctors/Slots.cshtml`, `Pages/MyAppointments/Index.cshtml`, `Pages/Admin/Dashboard.cshtml` |
| Общий layout, навигация по роли | `Pages/Shared/_Layout.cshtml` |
| Tag Helpers | `asp-page`, `asp-route-*`, `asp-for`, `asp-validation-for`, `asp-validation-summary` |

Проверено вручную: ошибки формы регистрации отображаются после POST без перезагрузки
JavaScript-валидации (клиентская валидация не подключена специально, чтобы показать
серверную).

## Блок 2. AJAX

| Требование | Доказательство |
|---|---|
| ≥3 действия | отмена записи, подтверждение, явка/неявка, блокировка слота, блокировка пользователя |
| Частичное обновление DOM | `wwwroot/js/app.js`: обновляются бейдж статуса, строка слота, кнопка |
| Обработка ошибок | 401 → сообщение + редирект, 403 → сообщение, 400 → текст ошибки, сеть → сообщение |
| Изменение данных в БД | все обработчики вызывают `AppointmentManager` / `UserManager` |
| Антифоргери-токен | `<meta name="csrf-token">` + заголовок `X-CSRF-TOKEN` |
| Без заголовка → 400 | проверка `AJAX without CSRF -> 400` в smoke-тесте |

## Блок 3. REST API

| Требование | Доказательство |
|---|---|
| API-контроллеры | `Controllers/Api/AuthController.cs`, `Controllers/Api/V1/AppointmentsV1Controller.cs`, `Controllers/Api/V2/AppointmentsV2Controller.cs` |
| CRUD | GET / GET by id / POST / PUT / DELETE |
| Статусы | 200, 201 + `Location`, 204, 400 + `ProblemDetails`, 401, 403, 404 |
| DTO | `Dtos/AppointmentDtos.cs`, `Services/AppointmentMapper.cs` |
| Версии | `/api/v1/appointments`, `/api/v2/appointments`; v2 добавляет `roomNumber`, `durationMinutes`, `totalPrice`, `services` |
| JWT | `JwtTokenService`, 60 минут, claims ID/e-mail/роли |
| Логин | `POST /api/auth/login`, `CheckPasswordSignInAsync`, блокировка при переборе |
| Авторизация | `UserId` из claims; пациент — только свои, админ — все |
| Swagger | `/swagger`, Bearer-схема |
| `.http` | `MedCenter.http` |

Проверенные ответы:

- без токена → `401 application/problem+json`;
- создание → `201`, `Location: /api/v1/appointments/{id}`;
- валидация (жалоба > 1000) → `400` с `errors.Complaint`;
- чужой ID → `403`; несуществующий → `404`; удаление → `204`.

## Блок 4. SignalR

| Требование | Доказательство |
|---|---|
| Хаб с бизнес-логикой | `Hubs/NotificationHub.cs`, маршрут `/hubs/notifications` |
| ≥2 события | `AppointmentCreated`, `AppointmentStatusChanged`, `SlotBlocked`, `PresenceChanged` |
| Группы | `user:{id}`, `role:Admin`, `role:Doctor` |
| Переподключение | `withAutomaticReconnect`, `onreconnected` → `RejoinGroups` |
| Отправка через `IHubContext` | `Services/AppointmentManager.cs` |
| Жизненный цикл | `OnConnectedAsync` / `OnDisconnectedAsync`, `PresenceTracker`, логи |
| `[Authorize]` | анонимный `/hubs/notifications/negotiate` → 401 |

RealtimeProbe подтвердил доставку события:

```text
hub connected: Connected
appointment created: 9
admin confirm: 200
PASS: AppointmentStatusChanged received:
{"id":9,"status":"confirmed","statusText":"Подтверждено", ...}
PASS: второй врач не получил чужое событие
```

## Дополнительные проверки

- Страницы `/Booking/{id}` и `/Admin/Schedule` открываются без 500 (исправлены
  ограничения SQLite на `ORDER BY` по `decimal` и `TimeSpan`).
- Создание записи через форму с услугой: `Appointments` + `AppointmentServices` = 1 строка.
- Невалидная услуга в API v2 → `400`; занятый слот → `400`; несуществующий слот → `404`.
- Частичный уникальный индекс не даёт вставить две активные записи на один слот
  (`UNIQUE constraint failed`).
- Конфликт кабинета при создании расписания → сообщение «Кабинет уже занят».
- Создание врача администратором создаёт `DoctorProfile` и `DoctorSpecialties`;
  новый врач входит и открывает свой кабинет.
- Явка на будущую/отменённую запись → `400`; подтверждение завершённой → `400`.
- Смена имени в профиле сразу обновляет имя в шапке (refresh claims).
- Мобильная версия 390×844: 7 ключевых страниц, `scrollWidth == innerWidth`,
  горизонтального переполнения нет; таблицы превращаются в карточки.
- Заголовки: `CSP script-src 'self'`, `X-Frame-Options: DENY`,
  `X-Content-Type-Options: nosniff`, `Referrer-Policy`,
  `Strict-Transport-Security`.


## Блок 5. EF Core

| Требование | Доказательство |
|---|---|
| ≥5 таблиц | 11 таблиц (пользователи, роли, специальности, врачи, связка, кабинеты, расписания, слоты, записи, услуги, связка) |
| 1:M | `DoctorProfile → Schedule → TimeSlot → Appointment` |
| M:N через явную сущность | `DoctorSpecialty`, `AppointmentService` |
| Составной PK | оба класса M:N |
| Миграции | `Migrations/InitialCreate.cs` |
| Seed в коде | `Data/DbSeeder.cs`, идемпотентно, ≥3–5 записей на таблицу |
| ≥2 индекса | `Appointment.Status`, `Appointment.CreatedAt`, `(PatientId, CreatedAt)`, `TimeSlot(DoctorProfileId, StartAt)` |
| Fluent API ≥3 | `HasMaxLength`, `HasPrecision(10,2)`, `OnDelete`, `HasIndex`, `HasKey`, `HasOne/WithMany` |
| Навигации в обе стороны | `DoctorProfile.Schedules/Slots/Specialties`, `TimeSlot.Appointments`, `ApplicationUser.Appointments` |

Схема создаётся командой:

```bash
dotnet ef database update --project src/MedCenter
```

## Блок 6. Безопасность

| Требование | Статус |
|---|---|
| `AppUser : IdentityUser` c доп. полями | ✅ `FullName`, `Phone`, `CreatedAt` |
| `IdentityDbContext` | ✅ `AppDbContext : IdentityDbContext<ApplicationUser>` |
| Пароль ≥6 + цифра + lockout 5/15 | ✅ `Program.cs` |
| Register/Login, авто-вход, редирект на главную | ✅ `Pages/Account` |
| Logout только POST | ✅ `Pages/Account/Logout.cshtml.cs` |
| Имя и «Выйти» в шапке | ✅ `_Layout.cshtml` |
| ≥2 роли, seed, базовая роль | ✅ `Admin`, `Doctor`, `Patient` |
| Seed-админ без дублей | ✅ `EnsureUserAsync` |
| `[Authorize(Roles="Admin")]` | ✅ `Pages/Admin/*` |
| Аноним → логин, без роли → 403 | ✅ 403 отдаётся сразу, без промежуточного редиректа |
| Custom policy + handler | ✅ `Authorization/AppointmentOwnerHandler.cs` |
| Владелец по UserId из claims, админ — всё | ✅ |
| `IAuthorizationService` на странице | ✅ `Pages/MyAppointments/Index.cshtml.cs` |
| Кнопки по правам | ✅ «Отменить» только при `Succeeded` |
| Cookie + JWT схемы | ✅ `Program.cs` |
| Секрет ≥32 символов | ✅ `appsettings.json` (`Jwt:Key`) |
| `/api/auth/login` → claims ID/e-mail/роли | ✅ |
| Без токена → 401 | ✅ |
| UserId из claims при создании | ✅ |
| Свои данные / админ всё | ✅ |
| Swagger с JWT | ✅ |
| Глобальный antiforgery | ✅ MVC-фильтр + Razor Pages |
| Все формы с токеном | ✅ Tag Helpers |
| AJAX `X-CSRF-TOKEN` | ✅ |
| Без токена → 400 | ✅ |
| CSP | ✅ `Middleware/SecurityHeadersExtensions.cs` |
| ≥3 security headers | ✅ nosniff, DENY, referrer-policy, HSTS, permissions-policy |
| XSS не выполняется | ✅ `<script>` выводится как `&lt;script&gt;` |

Проверенные заголовки:

```text
X-Content-Type-Options: nosniff
X-Frame-Options: DENY
Referrer-Policy: strict-origin-when-cross-origin
Strict-Transport-Security: max-age=31536000; includeSubDomains
Content-Security-Policy: default-src 'self'; script-src 'self'; style-src 'self'; ...
```

## Сдача

| Пункт | Статус |
|---|---|
| Исходный код | ✅ |
| `.http` со всеми эндпоинтами | ✅ `MedCenter.http` |
| Swagger по `/swagger` с JWT | ✅ |
| README с описанием, запуском, функциями, seed-админом | ✅ `README.md` |
| Презентация (тезисы и сценарий демонстрации) | ✅ `docs/PRESENTATION.md`, `docs/MedCenter-Presentation.pptx`, `.pdf` |

## Ограничения

- База — SQLite для запуска без внешней СУБД. EF Core-модель и миграции переносимы
  на PostgreSQL/SQL Server заменой провайдера.
- `Jwt:Key` в репозитории демонстрационный; на реальном стенде задаётся через
  `Jwt__Key` в переменных окружения.
- CSP ослаблен только для `/swagger`, потому что Swagger UI использует inline-скрипты.
  Страницы приложения работают без inline-скриптов и inline-стилей.

## Дефекты, найденные при повторном аудите и исправленные

| Дефект | Причина | Исправление |
|---|---|---|
| `/Booking/{id}` падал с 500 | SQLite не поддерживает `ORDER BY` по `decimal` (`MedicalService.Price`) | сортировка услуг по названию |
| `/Admin/Schedule` падал с 500 | SQLite не поддерживает `ORDER BY` по `TimeSpan` | сортировка по дате и Id |
| Утечка данных врачам | `AppointmentCreated` уходил в группу `role:Doctor` (всем врачам) | событие уходит только в `user:{doctorUserId}` |
| Двойное бронирование при гонке | проверка `IsBooked` и вставка не были атомарны | частичный уникальный индекс `IX_Appointments_ActiveSlot` + обработка `DbUpdateException` |
| Старое имя в шапке после профиля | claims в cookie не обновлялись | `SignInManager.RefreshSignInAsync` |
| Выход из аккаунта не блокировал сессию | cookie жила до истечения | `UpdateSecurityStampAsync` + проверка штампа раз в минуту |
| Нельзя было создать врача админом | создавался пользователь без `DoctorProfile` | выбор специальности и создание профиля + M:N |
| Явку можно было отметить на будущую/отменённую запись | не было проверки статуса/даты | guard в `MarkAttendanceAsync` |
| Подтверждение завершённой записи | не было перехода статусов | guard в `ConfirmAsync` |
| Валидация на английском | стандартные сообщения Identity/ModelBinding | `RussianIdentityErrorDescriber` + русские `[Required]` |
| Админ-таблицы уезжали за экран на телефоне | `min-width: auto` у grid-элементов | `minmax(0, …)`, `min-width: 0`, мобильные карточки таблиц |
| Дубли `id="online-count"` | счётчик в layout и на странице | класс `.online-count-value` |
| Пустые блоки ошибок под полями | `display:block` у пустых span | `.field-error:empty { display:none }` |
| Низкий контраст текста в hero | `.muted` с тёмным цветом на тёмном фоне | отдельный цвет для hero |
| Ошибки в `.http` | примеры 403/404 ссылались не на те ID | исправлены ID и комментарии |
| Пустые действия в таблицах | не было заглушки | символ «—» |
| Некорректные селекты/пустые значения | non-nullable `int`/`TimeSpan` давали английские ошибки | nullable + `[Required]` |

