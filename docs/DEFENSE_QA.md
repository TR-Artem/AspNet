# Защита экзамена: 20 вопросов — что показать и что сказать

> Репозиторий: **https://github.com/TR-Artem/AspNet** (ветка `main`)
> Приложение: **http://localhost:5080**
> Swagger: **http://localhost:5080/swagger**
> Презентация: `docs/MedCenter-Presentation.pptx` / `.pdf`
> Отчёт о проверке: `docs/VERIFICATION.md`

## Как пользоваться этим файлом

Для каждого вопроса есть три слоя:

1. **Покажите** — что открыть на экране и какое действие выполнить.
2. **Где в коде** — файл, строки и ссылка на GitHub.
3. **Ответ** — что сказать вслух за 30–60 секунд.

Если времени мало, учите блоки «Ответ» и «Покажите». Пути и номера строк нужны, чтобы мгновенно открыть код на защите.

## Быстрая карта: вопрос → экран → файл

| № | Что показать | Основной файл |
|---|---|---|
| 1 | `/Doctors`, `/MyAppointments`, исходный код страницы | `Pages/Doctors/Index.cshtml.cs` |
| 2 | Кнопка «Отменить» на `/MyAppointments`, вкладка Network | `wwwroot/js/app.js`, `Pages/MyAppointments/Index.cshtml.cs` |
| 3 | Две вкладки: врач `/Doctor/Dashboard` и запись пациента | `Hubs/NotificationHub.cs`, `wwwroot/js/realtime.js` |
| 4 | Swagger: login → Authorize → GET v1/v2 | `Controllers/Api/AuthController.cs`, `Program.cs` |
| 5 | Переподключение SignalR / перезагрузка страницы | `wwwroot/js/realtime.js` |
| 6 | Цепочка «AJAX → Manager → БД → SignalR» | `Services/AppointmentManager.cs` |
| 7 | Swagger: `/api/v1/appointments` и `/api/v2/appointments` | `Controllers/Api/V1`, `Controllers/Api/V2` |
| 8 | Миграции и индексы в SQLite | `Migrations/20261210201705_InitialCreate.cs` |
| 9 | Повторный запуск приложения, count пользователей | `Data/DbSeeder.cs` |
| 10 | `AppDbContext.OnModelCreating` | `Data/AppDbContext.cs` |
| 11 | `Include(...)` в PageModel / API | `Pages/MyAppointments/Index.cshtml.cs` |
| 12 | Таблицы `DoctorSpecialties`, `AppointmentServices` | `Data/AppDbContext.cs`, миграция |
| 13 | Политика `CanManageAppointment` | `Authorization/AppointmentOwnerHandler.cs` |
| 14 | Подмена payload в JWT → 401 | `Services/JwtTokenService.cs`, `Program.cs` |
| 15 | Заголовок `X-CSRF-TOKEN` в DevTools | `Program.cs`, `_Layout.cshtml`, `app.js` |
| 16 | Заголовок CSP и экранированный `<script>` | `Middleware/SecurityHeadersExtensions.cs` |
| 17 | GET `/Account/Logout` не разлогинивает, POST — да | `Pages/Account/Logout.cshtml.cs` |
| 18 | Рестарт сервера и cookie-сессия | `Program.cs` (нет `PersistKeys...`) |
| 19 | Razor login и API login | `Pages/Account/Login.cshtml.cs`, `AuthController.cs` |
| 20 | Пациент открывает `/Admin/Dashboard` и чужой id | `AppAuthorizationResultHandler.cs`, контроллеры |

## Подготовка к демонстрации (5 минут до защиты)

```bash
# 1. База и запуск
dotnet ef database update --project src/MedCenter
dotnet run --project src/MedCenter

# 2. Проверка, что всё живо
python3 tests/smoke/smoke.py http://localhost:5080
python3 tests/smoke/pages.py http://localhost:5080
```

Логины:

| Роль | E-mail | Пароль |
|---|---|---|
| Администратор | `admin@medcenter.local` | `Admin123!` |
| Врач | `doctor@medcenter.local` | `Doctor123!` |
| Пациент | `patient@medcenter.local` | `Patient123!` |

Откройте заранее:

- `/MyAppointments` — пациент;
- `/Doctor/Dashboard` — врач (вторая вкладка или окно инкогнито);
- `/Admin/Dashboard` — администратор;
- `/swagger` — API;
- DevTools → Network и View Source (Ctrl+U / Cmd+U).

---

## 1. Страница с серверным рендерингом. Почему Razor, а не AJAX?

**Покажите**

1. Откройте `/Doctors` (или `/MyAppointments`).
2. Нажмите `Cmd+U` / `Ctrl+U` — в исходном HTML уже есть имена врачей, специальности, стаж.
3. В DevTools → Network выберите документ `/Doctors`: Response — полный HTML, а не пустой каркас.
4. Можно отключить JavaScript в DevTools и обновить страницу — список всё равно отображается.

**Где в коде**

- [`Pages/Doctors/Index.cshtml.cs`, `OnGetAsync`, строки 27–57](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Pages/Doctors/Index.cshtml.cs#L27-L57) — запрос к БД и заполнение `Doctors`.
- [`Pages/Doctors/Index.cshtml`, строки 47–61](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Pages/Doctors/Index.cshtml#L47-L61) — `@foreach` по `Model.Doctors`.
- [`Pages/MyAppointments/Index.cshtml.cs`, строки 32–52](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Pages/MyAppointments/Index.cshtml.cs#L32-L52) — список записей загружается до рендера.
- [`Pages/MyAppointments/Index.cshtml`, строки 26–64](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Pages/MyAppointments/Index.cshtml#L26-L64) — Razor выводит карточки.

**Ответ**

> Это страница просмотра: пользователю нужно сразу увидеть список врачей или своих записей. Данные загружаются в `OnGetAsync` через EF Core, Razor встраивает их в HTML, браузер получает готовую страницу за один запрос. Здесь AJAX не нужен: он добавил бы второй запрос, состояние загрузки, клиентский шаблон и ухудшил бы первый рендер. Плюс страница работает без JavaScript и с ней проще SEO и доступность. AJAX я использую точечно — там, где меняется небольшой фрагмент, например отмена записи. SignalR — только там, где сервер должен сам толкнуть событие.

**Если спросят «а если фильтр?»**

> Фильтр по специальности и поиску — это обычный GET-запрос с параметрами `SpecialtyId` и `Q`: страница перезагружается, сервер снова фильтрует в SQL. Для такого объёма это проще и надёжнее. AJAX был бы оправдан для «поиска по мере ввода» с debounce, но это уже другой UX.

---

## 2. AJAX-действие. Почему AJAX, а не SignalR? Где антифоргери-токен?

**Покажите**

1. Войдите пациентом, откройте `/MyAppointments`.
2. Нажмите «Отменить» у активной записи.
3. В DevTools → Network появится `POST /MyAppointments?handler=Cancel&id=N`.
4. Откройте Request Headers: там `X-CSRF-TOKEN: ...` и `X-Requested-With: XMLHttpRequest`.
5. Response: JSON `{"ok":true,"id":N,"status":"cancelled",...}`.
6. Карточка обновилась без перезагрузки, появился toast.

**Где в коде**

- Кнопка: [`Pages/MyAppointments/Index.cshtml`, строки 55–60](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Pages/MyAppointments/Index.cshtml#L55-L60) — `data-action="cancel-appointment"`.
- JS: [`wwwroot/js/app.js`, строки 26–75](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/wwwroot/js/app.js#L26-L75) — `postForm`, заголовки и обработка 400/401/403.
- Вызов: [`wwwroot/js/app.js`, строки 145–148](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/wwwroot/js/app.js#L145-L148).
- Серверный handler: [`Pages/MyAppointments/Index.cshtml.cs`, строки 55–76](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Pages/MyAppointments/Index.cshtml.cs#L55-L76) — `OnPostCancelAsync`.
- Токен в HTML: [`Pages/Shared/_Layout.cshtml`, строки 1–12](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Pages/Shared/_Layout.cshtml#L1-L12) — `IAntiforgery.GetAndStoreTokens(...)` и `<meta name="csrf-token">`.
- Имя заголовка на сервере: [`Program.cs`, строка 176](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Program.cs#L176) — `options.HeaderName = "X-CSRF-TOKEN"`.
- Проверка: [`tests/smoke/smoke.py`, строки 198–203](https://github.com/TR-Artem/AspNet/blob/main/tests/smoke/smoke.py#L198-L203) — без CSRF `400`, анонимно `401`.

**Ответ**

> Отмена — это команда от пользователя. Клиенту нужен немедленный результат: успех, текст ошибки, обновление одной карточки. Это классический request/response, поэтому AJAX. SignalR — канал доставки событий от сервера к клиенту, а не замена командам: для команд пришлось бы делать корреляцию запросов, подтверждения и обработку ошибок. После отмены сервер сам рассылает `AppointmentStatusChanged` через SignalR — то есть AJAX инициирует действие, а SignalR уведомляет остальных.

> Антифоргери-токен лежит в `<meta name="csrf-token">`, JS читает его при загрузке и добавляет заголовком `X-CSRF-TOKEN` в каждый POST. На сервере для antiforgery настроено это имя заголовка. Razor Pages валидируют токен автоматически. Если заголовка нет — сервер вернёт `400`, что и проверяется в smoke-тесте.

**Если спросят «почему не форма?»**

> Форма тоже сработала бы, но тогда была бы полная перезагрузка страницы. AJAX даёт точечное обновление DOM и понятные ошибки без потери контекста. При этом серверный handler тот же, antiforgery тот же — меняется только транспорт.

---

## 3. SignalR-событие. Почему SignalR, а не AJAX? Как защищён хаб?

**Покажите**

1. В одном окне войдите врачом и откройте `/Doctor/Dashboard` — видна лента событий.
2. В другом окне (инкогнито) войдите пациентом, запишитесь на свободный слот через `/Doctors`.
3. У врача без перезагрузки появляется событие «Новая запись...», обновляется счётчик.
4. Можно показать обратное: врач подтверждает запись, у пациента меняется статус.
5. В DevTools → Network → WS видно подключение `/hubs/notifications`.

**Где в коде**

- Хаб и защита: [`Hubs/NotificationHub.cs`, строки 11–12](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Hubs/NotificationHub.cs#L11-L12) — `[Authorize]`.
- Проверка пользователя: [`Hubs/NotificationHub.cs`, строки 23–40](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Hubs/NotificationHub.cs#L23-L40) — `Context.UserIdentifier`, `Abort()`.
- Группы: [`Hubs/NotificationHub.cs`, строки 76–89](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Hubs/NotificationHub.cs#L76-L89) — `user:{id}`, `role:Admin`, `role:Doctor`.
- Клиент: [`wwwroot/js/realtime.js`, строки 47–73](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/wwwroot/js/realtime.js#L47-L73).
- Отправка: [`Services/AppointmentManager.cs`, строки 138–141](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Services/AppointmentManager.cs#L138-L141).
- Подключение хаба: [`Program.cs`, строка 241](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Program.cs#L241).
- Проверка: [`tests/smoke/smoke.py`, строки 225–233](https://github.com/TR-Artem/AspNet/blob/main/tests/smoke/smoke.py#L225-L233) — анонимный negotiate `401`, авторизованный `200`.

**Ответ**

> SignalR здесь потому, что событие рождается на сервере в момент действия другого пользователя, и его нужно доставить нескольким клиентам сразу. AJAX-поллинг дал бы задержку и лишнюю нагрузку, а SignalR держит соединение и сам управляет переподключением и группами. Врач видит новую запись мгновенно, без обновления страницы.

> Хаб защищён атрибутом `[Authorize]` на классе. Подключение идёт с той же cookie-аутентификацией, что и страницы. В `OnConnectedAsync` проверяется `Context.UserIdentifier`: если пользователя нет, соединение обрывается. Дальше клиент попадает в группы `user:{id}`, `role:Admin`, `role:Doctor`, поэтому чужой врач не получает событие. Анонимный `negotiate` возвращает `401` — это отдельная проверка в smoke-тесте.

**Если спросят «а если несколько серверов?»**

> Тогда нужен backplane для SignalR — Redis или Azure SignalR Service, иначе событие уйдёт только клиентам того инстанса, который его сгенерировал. В текущем демо один процесс, поэтому backplane не настроен; это ограничение.

**Важно:** `[Authorize]` защищает подключение, но не заменяет проверку прав на данные. Сами события отправляются только в конкретные группы, а не `Clients.All`.

---

## 4. REST API в Swagger. Чем отличается от AJAX? Как передаётся JWT?

**Покажите**

1. Откройте `/swagger`.
2. Покажите группы `v1` и `v2`, методы `GET/POST/PUT/DELETE /api/v1/appointments`.
3. Выполните `POST /api/auth/login` с пациентом, скопируйте `token`.
4. Нажмите **Authorize**, вставьте токен.
5. Выполните `GET /api/v1/appointments` — `200` и список.
6. Выполните `GET /api/v2/appointments` — те же записи, но с `roomNumber`, `durationMinutes`, `services`, `totalPrice`.
7. Без токена — `401`; чужой id — `403`.

**Где в коде**

- Логин и выдача JWT: [`Controllers/Api/AuthController.cs`, строки 36–76](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Controllers/Api/AuthController.cs#L36-L76).
- Swagger + Bearer: [`Program.cs`, строки 178–219](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Program.cs#L178-L219).
- Валидация JWT: [`Program.cs`, строки 113–148](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Program.cs#L113-L148).
- v1: [`Controllers/Api/V1/AppointmentsV1Controller.cs`, строки 17–22](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Controllers/Api/V1/AppointmentsV1Controller.cs#L17-L22).
- v2: [`Controllers/Api/V2/AppointmentsV2Controller.cs`, строки 17–22](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Controllers/Api/V2/AppointmentsV2Controller.cs#L17-L22).
- DTO: [`Dtos/AppointmentDtos.cs`, строки 8–63](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Dtos/AppointmentDtos.cs#L8-L63).

**Ответ**

> REST API — это публичный контракт для внешних клиентов: мобильного приложения, интеграций, Swagger. Он живёт в контроллерах, использует DTO, версии `/api/v1` и `/api/v2`, JWT и корректные HTTP-статусы: `201 Created` с `Location`, `400 ProblemDetails`, `401`, `403`, `404`. AJAX-обработчики — внутренние: они живут в Razor Page, используют cookie-аутентификацию, antiforgery и возвращают маленький JSON только для обновления DOM. У них нет версий и публичного контракта.

> JWT передаётся в заголовке `Authorization: Bearer <token>`. Токен выдаёт `POST /api/auth/login` после проверки пароля, внутри — id пользователя, e-mail и роли. Сервер проверяет подпись, issuer, audience и срок жизни. В Swagger кнопка Authorize подставляет этот заголовок во все запросы.

**Таблица для ответа**

| | REST API | AJAX на странице |
|---|---|---|
| Аутентификация | JWT Bearer | cookie |
| CSRF | не нужен, `[IgnoreAntiforgeryToken]` | обязателен `X-CSRF-TOKEN` |
| Контракт | DTO, `/api/v1`, `/api/v2`, Swagger | handler `?handler=...`, внутренний JSON |
| Клиенты | внешние, мобильные, интеграции | сама страница |
| Ошибки | `ProblemDetails` + HTTP-код | JSON + toast |

---

## 5. Пользователь был офлайн в момент SignalR-события. Получит ли он его позже?

**Покажите**

1. Откройте `/Doctor/Dashboard`, затем закройте вкладку или остановите соединение (DevTools → Network → Offline).
2. Создайте запись пациентом — событие в ленту врача не придёт.
3. Верните сеть / откройте страницу снова — список и статусы актуальны, потому что читаются из БД.
4. В коде покажите `onreconnected`: `RejoinGroups` и `location.reload()`.

**Где в коде**

- Переподключение и синхронизация: [`wwwroot/js/realtime.js`, строки 75–87](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/wwwroot/js/realtime.js#L75-L87).
- `withAutomaticReconnect`: [`wwwroot/js/realtime.js`, строки 47–51](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/wwwroot/js/realtime.js#L47-L51).
- Повторный вход в группы: [`Hubs/NotificationHub.cs`, строки 65–72](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Hubs/NotificationHub.cs#L65-L72).
- Источник истины — БД: [`Services/AppointmentManager.cs`, строки 107–141](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Services/AppointmentManager.cs#L107-L141).

**Ответ**

> Нет, позже он это событие не получит: SignalR не хранит очередь для офлайн-клиентов. `Clients.Group(...).SendAsync(...)` доставляет сообщение только текущим подключениям. Но бизнес-состояние не теряется, потому что источник истины — база: запись и статус уже сохранены. После переподключения клиент заново вступает в группы через `RejoinGroups`, а страница перезагружается и читает актуальные данные из БД. Поэтому врач увидит не само событие, а актуальный список записей.

> Если нужна гарантированная доставка уведомлений, нужна другая механика: таблица уведомлений/outbox, фоновая обработка, подтверждения и повторные попытки, либо внешняя очередь. В текущем проекте этого нет — это осознанное ограничение, я его проговариваю.

**Если спросят «а счётчик онлайн?»**

> `PresenceTracker` хранит подключения в памяти. При рестарте сервера он очищается, все клиенты переподключаются и заново присылают `PresenceChanged`. Для нескольких инстансов нужен общий store, например Redis.

---

## 6. Связь AJAX-действия и SignalR-уведомления. Кто кого вызывает?

**Покажите**

1. Нажмите «Отменить» у пациента.
2. В Network — AJAX POST.
3. У врача в другой вкладке — `AppointmentStatusChanged`.
4. В коде покажите цепочку вызовов.

**Где в коде**

- AJAX handler: [`Pages/MyAppointments/Index.cshtml.cs`, строки 55–76](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Pages/MyAppointments/Index.cshtml.cs#L55-L76).
- Бизнес-логика: [`Services/AppointmentManager.cs`, строки 146–167](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Services/AppointmentManager.cs#L146-L167).
- Уведомление: [`Services/AppointmentManager.cs`, строки 293–308](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Services/AppointmentManager.cs#L293-L308).
- Внедрение `IHubContext`: [`Services/AppointmentManager.cs`, строки 28–36](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Services/AppointmentManager.cs#L28-L36).

**Ответ**

> Цепочка такая: браузер → AJAX handler `OnPostCancelAsync` → `AppointmentManager.CancelAsync` → EF Core сохраняет статус в БД → manager через `IHubContext<NotificationHub>` отправляет `AppointmentStatusChanged` в группы пациента, врача и администраторов. То есть AJAX-действие вызывает менеджер, а менеджер вызывает SignalR. Хаб не вызывает AJAX и не работает с БД — он только принимает подключения и управляет группами.

> Это важно, потому что одна и та же бизнес-операция используется и из Razor Pages, и из REST API. Логика не дублируется: и страница, и контроллер вызывают `AppointmentManager`. Сначала коммит в БД, потом уведомление — чтобы клиент, который откроет страницу после события, увидел уже сохранённое состояние.

**Схема для доски**

```
Клик / HTTP
   ↓
Razor handler или API controller
   ↓
AppointmentManager
   ↓            ↘
EF Core → БД     IHubContext → SignalR → клиенты
```

**Если спросят «а если SignalR упал?»**

> Изменение в БД уже сохранено, поэтому данные не потеряются: клиент увидит их при следующей загрузке. Но уведомление может не дойти. Для гарантии нужен outbox: сохранять событие в таблицу в той же транзакции и отдельно доставлять его с ретраями. Это следующий шаг развития.

---

## 7. Зачем две версии API? В чём отличие?

**Покажите**

1. В Swagger откройте `GET /api/v1/appointments` — базовые поля.
2. Откройте `GET /api/v2/appointments` — добавлены `roomNumber`, `durationMinutes`, `services[]`, `totalPrice`.
3. В `POST /api/v2/appointments` можно передать `serviceIds`, в v1 — нет.

**Где в коде**

- v1: [`Controllers/Api/V1/AppointmentsV1Controller.cs`, строки 17–22](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Controllers/Api/V1/AppointmentsV1Controller.cs#L17-L22).
- v2: [`Controllers/Api/V2/AppointmentsV2Controller.cs`, строки 13–21](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Controllers/Api/V2/AppointmentsV2Controller.cs#L13-L21).
- DTO v2: [`Dtos/AppointmentDtos.cs`, строки 45–63](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Dtos/AppointmentDtos.cs#L45-L63).
- Маппинг: [`Services/AppointmentMapper.cs`, строки 28–52](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Services/AppointmentMapper.cs#L28-L52).

**Ответ**

> Версии нужны для обратной совместимости. v1 — стабильный минимальный контракт: id, слот, врач, специальность, время, статус, жалоба. v2 — расширение: кабинет, длительность, список услуг, итоговая стоимость; при создании можно передать `serviceIds`. Старые клиенты продолжают работать с v1 и не ломаются, а новые получают больше данных.

> Версии реализованы отдельными контроллерами с разными route-префиксами и разными DTO. Это простой и явный вариант URL-версионирования. В Swagger видны обе группы. Если бы я просто добавил поля в v1, клиенты, которые строго валидируют контракт, могли бы сломаться; версия — это управление контрактом.

**Если спросят «почему не Asp.Versioning?»**

> Для двух версий хватило явных маршрутов, без дополнительной библиотеки. При росте числа версий и необходимости заголовков `api-version`, deprecation-политик и Swagger-групп я бы подключил `Asp.Versioning`.

---

## 8. Миграция, где создаются таблицы. Где заданы индексы?

**Покажите**

```bash
dotnet ef migrations list --project src/MedCenter
dotnet ef database update --project src/MedCenter

sqlite3 src/MedCenter/medcenter.db ".tables"
sqlite3 src/MedCenter/medcenter.db ".indexes Appointments"
sqlite3 src/MedCenter/medcenter.db ".schema Appointments"
```

В выводе: `IX_Appointments_ActiveSlot`, `IX_Appointments_Status`, `IX_Appointments_CreatedAt`, `IX_Appointments_PatientId_CreatedAt`.

**Где в коде**

- Создание таблиц: [`Migrations/20261210201705_InitialCreate.cs`, строки 14–376](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Migrations/20261210201705_InitialCreate.cs#L14-L376).
- Индексы: [`Migrations/20261210201705_InitialCreate.cs`, строки 377–504](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Migrations/20261210201705_InitialCreate.cs#L377-L504).
- Частичный уникальный индекс: [`Migrations/20261210213732_ActiveAppointmentIndex.cs`](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Migrations/20261210213732_ActiveAppointmentIndex.cs).
- Настройка индексов в модели: [`Data/AppDbContext.cs`, строки 138–149](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Data/AppDbContext.cs#L138-L149).

**Ответ**

> В `InitialCreate` создаются таблицы Identity — `AspNetUsers`, `AspNetRoles` и связи — и таблицы предметной области: `DoctorProfiles`, `Specialties`, `DoctorSpecialties`, `Rooms`, `Schedules`, `TimeSlots`, `Appointments`, `MedicalServices`, `AppointmentServices`. Там же внешние ключи и индексы. Вторая миграция `ActiveAppointmentIndex` заменяет обычный индекс на частичный уникальный `IX_Appointments_ActiveSlot` по `TimeSlotId` с фильтром `"Status" IN (0, 1)`: только активные записи. Это защита от двойного бронирования на уровне БД: даже при гонке второй `INSERT` упадёт.

> Индексы заданы и в миграции, и в Fluent API. В модели: `Status`, `CreatedAt`, составной `(PatientId, CreatedAt)`, уникальные `Email`, `Room.Number`, `Specialty.Name`, `(DoctorProfileId, Date)` для расписания и `(DoctorProfileId, StartAt)` для слотов. Миграции применяются командой `dotnet ef database update` или автоматически при старте через `MigrateAsync` в сидере.

**Если спросят «зачем фильтр в индексе?»**

> Отменённые и завершённые записи остаются в истории, но не должны мешать записаться на тот же слот снова. Частичный индекс учитывает только `Booked` и `Confirmed`, поэтому история сохраняется, а уникальность действует только для активных записей.

---

## 9. Код Seed. Как проверяется, что данные загружены? Где роли и админ?

**Покажите**

1. Запустите приложение, затем остановите и запустите снова.
2. Выполните:

```bash
sqlite3 src/MedCenter/medcenter.db "select count(*) from AspNetUsers;"
sqlite3 src/MedCenter/medcenter.db "select count(*) from AspNetRoles;"
sqlite3 src/MedCenter/medcenter.db "select count(*) from Specialties;"
```

Числа не удваиваются.

**Где в коде**

- Точка входа: [`Data/DbSeeder.cs`, строки 24–49](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Data/DbSeeder.cs#L24-L49).
- Роли: [`Data/DbSeeder.cs`, строки 30–37](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Data/DbSeeder.cs#L30-L37).
- Админ: [`Data/DbSeeder.cs`, строки 41–44](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Data/DbSeeder.cs#L41-L44).
- Идемпотентная проверка пользователя: [`Data/DbSeeder.cs`, строки 243–279](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Data/DbSeeder.cs#L243-L279).
- Запуск после миграций: [`Program.cs`, строки 243–244](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Program.cs#L243-L244).

**Ответ**

> Seed находится в коде, а не в миграции, и идемпотентен. `InitializeAsync` сначала применяет миграции, затем проходит по ролям `Admin`, `Doctor`, `Patient` и создаёт только отсутствующие через `RoleExistsAsync`. После этого всегда создаётся seed-админ через `EnsureUserAsync`: `FindByEmailAsync` ищет пользователя, `CreateAsync` создаёт только если его нет, `IsInRoleAsync` добавляет роль только если её нет. Админ создаётся до раннего выхода, поэтому на существующей базе он тоже гарантированно есть.

> Дальше стоит проверка `if (await db.Specialties.AnyAsync()) return;` — если справочники уже загружены, демо-данные повторно не создаются. Если база пустая, создаются специальности, кабинеты, услуги, врачи, пациенты, расписание, слоты и демонстрационные записи. Повторный запуск не создаёт дубликатов.

**Если спросят «а если база частично заполнена?»**

> Ранний выход по `Specialties.AnyAsync()` может пропустить догрузку демо-данных, если специальности есть, а чего-то не хватает. Для демо это приемлемо; для продакшена я бы сделал версионируемые seed-скрипты или отдельные миграции данных с проверкой каждой сущности. Это честное ограничение текущей реализации.

---

## 10. Fluent API. Зачем именно эти настройки?

**Покажите**

`Data/AppDbContext.cs`, метод `OnModelCreating` — откройте и прокомментируйте 4–5 настроек.

**Где в коде**

- Весь `OnModelCreating`: [`Data/AppDbContext.cs`, строки 27–179](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Data/AppDbContext.cs#L27-L179).
- M:N и составные ключи: [`Data/AppDbContext.cs`, строки 69–83](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Data/AppDbContext.cs#L69-L83) и [`163–178`](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Data/AppDbContext.cs#L163-L178).
- Индексы записей: [`Data/AppDbContext.cs`, строки 138–149](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Data/AppDbContext.cs#L138-L149).
- Деньги: [`Data/AppDbContext.cs`, строки 153–167](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Data/AppDbContext.cs#L153-L167).

**Ответ**

> Fluent API — это единая конфигурация модели в одном месте, без атрибутов EF на доменных классах. Я задал несколько групп настроек.

| Настройка | Зачем |
|---|---|
| `HasMaxLength(120/1000/...)` | Ограничивает длину в БД и валидации, защищает от мусорных данных и раздутых индексов |
| `HasPrecision(10, 2)` | Деньги хранятся как decimal с двумя знаками, а не как float — нет ошибок округления |
| `OnDelete(Cascade / SetNull)` | Каскад для зависимых сущностей; `SetNull` для кабинета, чтобы не удалять историю расписания |
| `HasIndex(...)` | Ускоряет фильтры и сортировки: статус, дата, пациент; уникальные индексы защищают инварианты |
| `HasKey(...)` | Составной первичный ключ для связующих таблиц M:N |
| `HasFilter("\"Status\" IN (0, 1)")` | Частичный уникальный индекс: один активный приём на слот, история не блокирует |
| `HasOne/WithOne/WithMany` | Явно задаёт связи и внешние ключи, а не полагается на соглашения |

> Почему не атрибуты: во-первых, доменные модели остаются чистыми; во-вторых, не всё выражается атрибутами — фильтрованный индекс, точность decimal, поведение удаления, составные ключи удобнее и полнее задаются в Fluent API; в-третьих, всю схему видно в одном методе и проще ревьюить.

**Если спросят «SQLite и decimal»**

> SQLite хранит decimal как TEXT, но EF Core сохраняет precision/scale в модели, и при переходе на PostgreSQL или SQL Server миграция создаст `numeric(10,2)` / `decimal(10,2)`. Модель переносима, меняется провайдер.

---

## 11. Запрос с `.Include()`. Что происходит в SQL?

**Покажите**

1. Откройте `Pages/MyAppointments/Index.cshtml.cs`, `OnGetAsync`.
2. Покажите цепочку `Include(...).ThenInclude(...)`.
3. В консоли `dotnet run` включите логирование SQL (или посмотрите его при запуске):

```bash
Logging__LogLevel__Microsoft.EntityFrameworkCore.Database.Command=Information \
  dotnet run --project src/MedCenter
```

4. В логе будет один `SELECT` с `JOIN` на `AspNetUsers`, `TimeSlots`, `Rooms`, `DoctorProfiles`, `AppointmentServices`, `MedicalServices`.

**Где в коде**

- Страница: [`Pages/MyAppointments/Index.cshtml.cs`, строки 34–43](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Pages/MyAppointments/Index.cshtml.cs#L34-L43).
- API: [`Controllers/Api/V1/AppointmentsV1Controller.cs`, строки 39–45](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Controllers/Api/V1/AppointmentsV1Controller.cs#L39-L45).
- Врачи: [`Pages/Doctors/Index.cshtml.cs`, строки 35–39](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Pages/Doctors/Index.cshtml.cs#L35-L39).
- Загрузка одной записи: [`Services/AppointmentManager.cs`, строки 263–272](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Services/AppointmentManager.cs#L263-L272).

**Ответ**

> `Include` — это eager loading: EF Core добавляет в SQL `JOIN` и сразу заполняет навигационные свойства, чтобы потом не было N+1. Для обязательных связей, например `Appointment → Patient` или `Appointment → TimeSlot`, получается `INNER JOIN`; для необязательного кабинета — `LEFT JOIN`; для коллекций услуг и специальностей — `LEFT JOIN`, потому что коллекция может быть пустой. `ThenInclude` продолжает цепочку: слот → врач → пользователь, слот → специальности → справочник.

> В SQL это выглядит примерно так:

```sql
SELECT a.*, p.*, t.*, r.*, d.*, u.*, s.*, m.*
FROM Appointments AS a
INNER JOIN AspNetUsers AS p ON a.PatientId = p.Id
INNER JOIN TimeSlots AS t ON a.TimeSlotId = t.Id
LEFT JOIN Rooms AS r ON t.RoomId = r.Id
INNER JOIN DoctorProfiles AS d ON t.DoctorProfileId = d.Id
INNER JOIN AspNetUsers AS u ON d.UserId = u.Id
LEFT JOIN AppointmentServices AS s ON a.Id = s.AppointmentId
LEFT JOIN MedicalServices AS m ON s.MedicalServiceId = m.Id
WHERE a.PatientId = @userId
ORDER BY t.StartAt DESC;
```

> `AsNoTracking()` я использую для чтения: сущности не меняются, лишний tracking не нужен. Запрос один, а не по одному на каждую запись. Если коллекций несколько, строки могут размножиться из-за декартова произведения; для больших объёмов я бы добавил `AsSplitQuery()`. В демо объёмы небольшие, поэтому оставлен один запрос.

**Если спросят «почему не lazy loading?»**

> Lazy loading не включён специально: он провоцирует N+1 и неожиданные запросы в момент рендера. Явные `Include` делают загрузку предсказуемой и видны в коде.

---

## 12. M:N-связь. Как EF Core хранит её в БД?

**Покажите**

```bash
sqlite3 src/MedCenter/medcenter.db ".schema DoctorSpecialties"
sqlite3 src/MedCenter/medcenter.db ".schema AppointmentServices"
```

В схеме: составной `PRIMARY KEY` и два внешних ключа.

**Где в коде**

- `DoctorSpecialty`: [`Models/DoctorSpecialty.cs`](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Models/DoctorSpecialty.cs).
- `AppointmentService`: [`Models/AppointmentService.cs`](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Models/AppointmentService.cs).
- Настройка M:N: [`Data/AppDbContext.cs`, строки 69–83](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Data/AppDbContext.cs#L69-L83) и [`163–178`](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Data/AppDbContext.cs#L163-L178).
- Миграция: [`Migrations/20261210201705_InitialCreate.cs`, строки 230–254](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Migrations/20261210201705_InitialCreate.cs#L230-L254) и [`351–376`](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Migrations/20261210201705_InitialCreate.cs#L351-L376).

**Ответ**

> В реляционной БД связь многие-ко-многим хранится через связующую таблицу. У меня две такие связи, и обе заданы явными сущностями. `DoctorSpecialties` содержит `DoctorProfileId` и `SpecialtyId`, составной первичный ключ и два внешних ключа на `DoctorProfiles` и `Specialties`. `AppointmentServices` содержит `AppointmentId` и `MedicalServiceId`, тоже составной ключ, плюс полезные поля `Quantity` и `UnitPrice` — цена фиксируется на момент записи.

> В коде это `HasKey(x => new { ... })` и два `HasOne(...).WithMany(...)`. EF Core при запросе `doctor.Specialties` делает JOIN через связующую таблицу. Я мог бы использовать неявную join-таблицу, но для услуг нужны дополнительные поля, а для специальностей явная сущность понятнее и позволяет управлять каскадами. Удаление врача или услуги каскадно чистит связи.

**Если спросят «зачем цена в связующей таблице?»**

> Чтобы историческая запись не менялась при изменении прайса. `UnitPrice` — снимок цены на момент оказания услуги; итоговая стоимость в v2 считается по этим снимкам, а не по текущему прайсу.

---

## 13. Custom-политика. Как проверяется, что можно редактировать только своё?

**Покажите**

1. Войдите пациентом, откройте `/MyAppointments` — видны только свои записи, кнопка «Отменить» только у активных.
2. В Swagger с токеном пациента запросите чужой id (например, `3`) — `403`.
3. Или в консоли:

```bash
curl -i http://localhost:5080/api/v1/appointments/3 \
  -H "Authorization: Bearer <patient-token>"
```

Ответ: `403 {"title":"Это чужая запись"}`.

**Где в коде**

- Требование и handler: [`Authorization/AppointmentOwnerHandler.cs`, строки 7–35](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Authorization/AppointmentOwnerHandler.cs#L7-L35).
- Регистрация политики: [`Program.cs`, строки 150–157](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Program.cs#L150-L157).
- Использование в PageModel: [`Pages/MyAppointments/Index.cshtml.cs`, строки 45–51](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Pages/MyAppointments/Index.cshtml.cs#L45-L51).
- Скрытие кнопки: [`Pages/MyAppointments/Index.cshtml`, строки 55–60](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Pages/MyAppointments/Index.cshtml#L55-L60).
- Повторная проверка в менеджере: [`Services/AppointmentManager.cs`, строки 274–291](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Services/AppointmentManager.cs#L274-L291).

**Ответ**

> Это resource-based авторизация: решение зависит не только от роли, но и от конкретной записи. Есть требование `AppointmentOwnerRequirement` и handler `AppointmentOwnerHandler`. В `HandleRequirementAsync` сначала проверяется роль `Admin` — администратор может всё. Иначе берётся `ClaimTypes.NameIdentifier` из claims и сравнивается с `Appointment.PatientId`. Если совпало — `context.Succeed(requirement)`.

> Политика зарегистрирована как `CanManageAppointment` и подключена через `AddScoped<IAuthorizationHandler, ...>`. В PageModel для каждой записи вызывается `IAuthorizationService.AuthorizeAsync(User, appointment, "CanManageAppointment")`, результат сохраняется в `CanManage`, и по нему Razor показывает или скрывает кнопку. Но скрытие кнопки — только UX. На сервере `AppointmentManager.EnsureCanManage` ещё раз проверяет владельца перед отменой/изменением, а API-контроллеры возвращают `403`, если `PatientId` не совпал. То есть три уровня: интерфейс, policy, бизнес-операция.

**Если спросят «почему не `[Authorize(Roles="Patient")]`?»**

> Роль говорит только «это пациент», но не «это его запись». Нужна проверка по ресурсу. Политика как раз позволяет принять решение по конкретной сущности, загруженной из БД.

---

## 14. Что будет, если изменить payload JWT, оставив старую подпись?

**Покажите**

1. Получите токен через `POST /api/auth/login`.
2. Вставьте его на `jwt.io`, измените роль на `Admin` в payload, скопируйте токен обратно (подпись остаётся старой).
3. Выполните запрос:

```bash
curl -i http://localhost:5080/api/v1/appointments \
  -H "Authorization: Bearer <tampered-token>"
```

4. Ответ `401`:

```json
{"title":"Требуется JWT-токен","status":401,"detail":"Передайте заголовок Authorization: Bearer <token>"}
```

**Где в коде**

- Выпуск и подпись: [`Services/JwtTokenService.cs`, строки 19–56](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Services/JwtTokenService.cs#L19-L56).
- Валидация: [`Program.cs`, строки 113–148](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Program.cs#L113-L148).
- Ключ и lifetime: [`src/MedCenter/appsettings.json`](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/appsettings.json).

**Ответ**

> JWT состоит из header, payload и signature. Payload только подписан, но не зашифрован: его можно прочитать, но нельзя незаметно изменить. Подпись считается по header и payload с секретным ключом. Если поменять роль в payload и оставить старую подпись, при проверке `ValidateIssuerSigningKey` подпись не сойдётся, и сервер вернёт `401` ещё до контроллера. Поэтому поднять себе роль через payload нельзя.

> В проекте проверяются подпись, issuer, audience и срок жизни, `ClockSkew = TimeSpan.Zero`. Ключ `Jwt:Key` берётся из конфигурации; в демо он лежит в `appsettings.json`, для продакшена его нужно вынести в секреты. JWT не шифрует данные, поэтому в claims не должно быть паролей и других секретов.

**Если спросят «а если украсть ключ?»**

> Тогда подпись можно подделать. Поэтому ключ — секрет, его нужно ротировать, хранить в Key Vault/переменных окружения и не коммитить. В демо ключ намеренно простой, это ограничение.

---

## 15. Почему антифоргери-токен в AJAX передаётся в заголовке, а не в теле?

**Покажите**

1. DevTools → Network → POST отмены.
2. Request Headers: `X-CSRF-TOKEN`.
3. В HTML: `<meta name="csrf-token" content="...">`.
4. В коде: `app.js` читает meta и добавляет заголовок.

**Где в коде**

- Настройка имени заголовка: [`Program.cs`, строка 176](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Program.cs#L176).
- Генерация токена: [`Pages/Shared/_Layout.cshtml`, строки 1–12](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Pages/Shared/_Layout.cshtml#L1-L12).
- Чтение и отправка: [`wwwroot/js/app.js`, строки 4–5](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/wwwroot/js/app.js#L4-L5) и [`26–40`](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/wwwroot/js/app.js#L26-L40).
- Проверка: [`tests/smoke/smoke.py`, строки 198–203](https://github.com/TR-Artem/AspNet/blob/main/tests/smoke/smoke.py#L198-L203).

**Ответ**

> Для AJAX заголовок удобнее по четырём причинам. Во-первых, тело уже занято данными: у нас `application/x-www-form-urlencoded`, а в других запросах мог бы быть JSON; не нужно смешивать security-метаданные и бизнес-payload. Во-вторых, заголовок автоматически добавляется централизованно в `postForm`, не надо помнить о скрытом поле в каждой форме. В-третьих, токен не попадает в URL, логи и referrer, как было бы с query string. В-четвёртых, кастомный заголовок — это CORS-preflight: обычная кросс-сайтовая форма не может его выставить, поэтому CSRF-атака не проходит.

> На сервере для antiforgery задано `HeaderName = "X-CSRF-TOKEN"`, а Razor Pages валидируют токен автоматически. В обычных HTML-формах браузер не умеет ставить заголовки, поэтому там используется скрытое поле `__RequestVerificationToken` — это делает Razor. Для AJAX мы явно выбираем заголовок. Без токена сервер вернёт `400`, что и проверяется в smoke-тесте.

**Если спросят «почему не в body?»**

> Для `application/x-www-form-urlencoded` тело бы сработало, но тогда пришлось бы добавлять поле в каждый запрос и парсить его на сервере. Для JSON-тела это вообще неудобно. Заголовок — единый механизм для всех AJAX-запросов. Плюс кастомный заголовок участвует в preflight и даёт дополнительный барьер.

---

## 16. Что блокирует CSP и почему этого недостаточно для защиты от XSS?

**Покажите**

1. DevTools → Network → документ `/MyAppointments` → Response Headers:

```
Content-Security-Policy: default-src 'self'; script-src 'self'; style-src 'self';
img-src 'self' data:; connect-src 'self' ws: wss:; object-src 'none';
base-uri 'self'; frame-ancestors 'none'; form-action 'self'
```

2. Создайте запись с жалобой `<script>alert('XSS')</script>` и откройте `/MyAppointments`.
3. В исходном HTML будет `&lt;script&gt;alert('XSS')&lt;/script&gt;`, алерта нет.
4. В коде smoke-теста — проверки экранирования.

**Где в коде**

- CSP и заголовки: [`Middleware/SecurityHeadersExtensions.cs`, строки 9–26](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Middleware/SecurityHeadersExtensions.cs#L9-L26) и [`42–45`](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Middleware/SecurityHeadersExtensions.cs#L42-L45).
- Подключение middleware: [`Program.cs`, строка 233](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Program.cs#L233).
- HTML-энкодер: [`Program.cs`, строки 28–33](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Program.cs#L28-L33).
- Проверка XSS: [`tests/smoke/smoke.py`, строки 168–173](https://github.com/TR-Artem/AspNet/blob/main/tests/smoke/smoke.py#L168-L173).

**Ответ**

> CSP — это дополнительный слой. `script-src 'self'` разрешает скрипты только с нашего origin, запрещает inline-скрипты и `eval`; `object-src 'none'` блокирует плагины; `base-uri 'self'` не даёт подменить base; `frame-ancestors 'none'` запрещает встраивание в iframe; `form-action 'self'` ограничивает формы. Для приложения нет `unsafe-inline`, поэтому `<script>alert(1)</script>` в жалобе не выполнится.

> Но одного CSP недостаточно. Во-первых, CSP не санитизирует данные: payload остаётся в БД и в HTML, просто не исполняется. Во-вторых, DOM XSS возможен через `innerHTML`, `eval`, `javascript:`-ссылки и уязвимые библиотеки — CSP может не покрыть все векторы. В-третьих, `script-src 'self'` разрешает любой скрипт с нашего домена: если появится загрузка файлов или JSONP-эндпоинт, это станет обходом. В-четвёртых, есть старые браузеры и ошибки конфигурации; для Swagger мы вынуждены разрешить `unsafe-inline`, но только на `/swagger`. В-пятых, `connect-src` разрешает `'self'`, поэтому при наличии XSS данные всё равно можно отправить на наш же origin.

> Поэтому основная защита — выходное кодирование: Razor экранирует `@Model...`, в JS я использую `textContent`, а не `innerHTML`. Плюс валидация входа, HttpOnly/SameSite cookie, отсутствие inline-скриптов и тесты. CSP — последний рубеж, а не замена кодированию.

**Если спросят «почему Swagger с `unsafe-inline`?»**

> Swagger UI использует inline-скрипты и стили, без них он не работает. Я ослабил CSP только для пути `/swagger`; на всех страницах приложения CSP строгий. В продакшене Swagger можно вообще отключать или выносить на отдельный контур.

---

## 17. Почему logout — это POST, а не GET?

**Покажите**

1. Войдите, откройте `/MyAppointments`.
2. Перейдите по адресу `/Account/Logout` в адресной строке — вы **не** разлогинены, происходит редирект.
3. Нажмите кнопку «Выйти» в шапке — форма отправляется POST, сессия завершается.
4. В коде: `OnGet` только редиректит, `OnPostAsync` вызывает `SignOutAsync`.

**Где в коде**

- [`Pages/Account/Logout.cshtml.cs`, строки 19–30](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Pages/Account/Logout.cshtml.cs#L19-L30).
- Форма в layout: [`Pages/Shared/_Layout.cshtml`, строки 54–56](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Pages/Shared/_Layout.cshtml#L54-L56).
- Проверка: [`tests/smoke/pages.py`, строки 79–100](https://github.com/TR-Artem/AspNet/blob/main/tests/smoke/pages.py#L79-L100).

**Ответ**

> GET по HTTP-семантике должен быть безопасным и идемпотентным: он не меняет состояние. Logout — это изменение состояния, поэтому POST. Если бы logout работал по GET, злоумышленник мог бы вставить на свой сайт `<img src="http://localhost:5080/Account/Logout">` или ссылку, и пользователь незаметно разлогинился бы. Ещё GET может сработать от префетча браузера, crawler или из истории.

> У меня `OnGet` только перенаправляет на главную и ничего не делает. `OnPostAsync` вызывает `SignInManager.SignOutAsync()`, которая удаляет cookie аутентификации. Форма в шапке отправляется методом POST, Razor автоматически добавляет antiforgery-токен. Поэтому случайный GET не разлогинивает, а осознанный POST — разлогинивает. Это проверено в `pages.py`.

**Если спросят «а SameSite?»**

> `SameSite=Lax` у cookie тоже помогает, но не покрывает все сценарии и не заменяет antiforgery. POST + токен — явная и надёжная защита.

---

## 18. Что будет с пользователями при перезапуске, если persistent-ключи не настроены?

**Покажите**

1. В `Program.cs` нет `PersistKeysToFileSystem` / `PersistKeysToDbContext` — покажите это.
2. Покажите, что cookie-аутентификация использует Data Protection.
3. Объясните сценарий: ключи потеряны/не общие → старые cookie не расшифровываются.

**Где в коде**

- Cookie-аутентификация: [`Program.cs`, строки 64–99](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Program.cs#L64-L99).
- Больше нигде Data Protection явно не настраивается — можно показать поиском по репозиторию.
- Ограничения: [`docs/PRESENTATION.md`](https://github.com/TR-Artem/AspNet/blob/main/docs/PRESENTATION.md).

**Ответ**

> Cookie-аутентификация ASP.NET Core хранит данные пользователя в зашифрованном и подписанном cookie. Ключи для этого даёт Data Protection. Если постоянное хранилище ключей не настроено и при рестарте ключи теряются — например, в эфемерном контейнере или при переезде на другой инстанс — приложение не сможет расшифровать старые cookie. Для пользователя это выглядит как разлогин: cookie считается невалидной, запрос идёт как анонимный, страница перенаправляет на `/Account/Login`, а AJAX получает `401`. Antiforgery-токены тоже станут невалидными, поэтому старые формы и AJAX получат `400`, пока страница не загрузится заново и не выдаст новый токен.

> Важный нюанс: в локальном демо ASP.NET Core по умолчанию использует файловое кольцо ключей в профиле пользователя — на macOS это `~/.aspnet/DataProtection-Keys`, и я вижу там ключ. Поэтому простой рестарт на одной машине сессии может сохранить. Но полагаться на это в продакшене нельзя: в Docker ключи эфемерны, а при нескольких инстансах они вообще разные, и пользователя будет «бросать» между авторизованным и анонимным состоянием.

> Решение: явно настроить `PersistKeysToFileSystem`, `PersistKeysToDbContext` или общий store вроде Redis/Azure Key Vault, задать одинаковый `SetApplicationName` на всех инстансах и защитить ключи. JWT при этом не зависит от Data Protection: он подписан `Jwt:Key`, поэтому API-клиенты с валидным токеном переживут рестарт, если ключ не менялся.

**Если спросят «а JWT-пользователи?»**

> Они не разлогинятся, пока не истёк срок токена и не сменился `Jwt:Key`. Но если ключ в конфиге поменять, все старые JWT станут невалидными — это фактически глобальный отзыв.

---

## 19. Чем `PasswordSignInAsync` отличается от `CheckPasswordSignInAsync`? Где какой используется?

**Покажите**

1. Razor-логин `/Account/Login` — после входа появляется cookie, редирект по роли.
2. API-логин в Swagger — возвращается JSON с `token`, cookie не ставится.
3. В коде: два разных вызова.

**Где в коде**

- Razor: [`Pages/Account/Login.cshtml.cs`, строки 70–71](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Pages/Account/Login.cshtml.cs#L70-L71) — `PasswordSignInAsync`.
- API: [`Controllers/Api/AuthController.cs`, строки 50–51](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Controllers/Api/AuthController.cs#L50-L51) — `CheckPasswordSignInAsync`.
- Настройки Identity и lockout: [`Program.cs`, строки 41–62](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Program.cs#L41-L62).

**Ответ**

> `PasswordSignInAsync` не только проверяет пароль и lockout, но и выполняет вход: создаёт cookie аутентификации, обновляет security stamp, может инициировать two-factor. Именно поэтому он используется в Razor Pages: после успешного вызова пользователь уже авторизован, и мы делаем редирект на его страницу.

> `CheckPasswordSignInAsync` только проверяет пароль и состояние блокировки, но не устанавливает cookie. Он используется в API: API stateless, ему не нужна cookie, поэтому после успешной проверки мы выпускаем JWT и возвращаем его клиенту. Если бы в API вызвали `PasswordSignInAsync`, сервер неожиданно поставил бы cookie, смешались бы две схемы аутентификации, появились бы вопросы CSRF — это неправильно.

> Оба вызова идут с `lockoutOnFailure: true`, поэтому неудачные попытки считаются и блокировка после 5 попыток на 15 минут работает одинаково.

**Если спросят «а если надо войти в Razor без cookie?»**

> Тогда использовали бы `CheckPasswordSignInAsync` + ручной `SignInAsync` с нужной схемой, но в нашем приложении для страниц cookie — правильный выбор.

---

## 20. Где обычный пользователь пытается открыть чужую запись? Что происходит?

**Покажите**

1. Войдите пациентом.
2. Откройте `/Admin/Dashboard` — сразу `403` (не редирект на AccessDenied).
3. В Swagger с токеном пациента запросите `/api/v1/appointments/3` (запись другого пациента) — `403`.
4. Через DevTools/curl отправьте AJAX-отмену чужого id — `403` и JSON `{"ok":false,"message":"Это чужая запись"}`.
5. В UI список показывает только свои записи, кнопка «Отменить» скрыта policy.

**Где в коде**

- Роль на странице: [`Pages/Admin/Dashboard.cshtml.cs`, строка 11](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Pages/Admin/Dashboard.cshtml.cs#L11) — `[Authorize(Roles = "Admin")]`.
- Немедленный 403: [`Middleware/AppAuthorizationResultHandler.cs`, строки 21–28](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Middleware/AppAuthorizationResultHandler.cs#L21-L28).
- API-проверка владельца: [`Controllers/Api/V1/AppointmentsV1Controller.cs`, строки 82–85](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Controllers/Api/V1/AppointmentsV1Controller.cs#L82-L85).
- AJAX-проверка: [`Pages/MyAppointments/Index.cshtml.cs`, строки 55–76](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Pages/MyAppointments/Index.cshtml.cs#L55-L76) → [`Services/AppointmentManager.cs`, строки 274–291](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Services/AppointmentManager.cs#L274-L291).
- Фильтрация списка: [`Pages/MyAppointments/Index.cshtml.cs`, строка 41](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Pages/MyAppointments/Index.cshtml.cs#L41) — `a.PatientId == CurrentUserId`.
- Скрытие кнопки: [`Pages/MyAppointments/Index.cshtml`, строки 55–60](https://github.com/TR-Artem/AspNet/blob/main/src/MedCenter/Pages/MyAppointments/Index.cshtml#L55-L60).
- Тесты: [`tests/smoke/smoke.py`, строки 206–207](https://github.com/TR-Artem/AspNet/blob/main/tests/smoke/smoke.py#L206-L207), [`tests/smoke/pages.py`, строки 46–47](https://github.com/TR-Artem/AspNet/blob/main/tests/smoke/pages.py#L46-L47).
- Скриншот: [`docs/screenshots/06-forbidden.png`](https://github.com/TR-Artem/AspNet/blob/main/docs/screenshots/06-forbidden.png).

**Ответ**

> Есть три сценария, и все закрыты на сервере. Первый: пациент открывает `/Admin/Dashboard`. На PageModel стоит `[Authorize(Roles = "Admin")]`; пользователь аутентифицирован, но роли не хватает. Мой `AppAuthorizationResultHandler` для не-API и не-hub запросов сразу возвращает `403`, а не редиректит на AccessDenied. Второй: пациент с валидным JWT запрашивает чужой id через API. Контроллер сравнивает `appointment.PatientId` с `ClaimTypes.NameIdentifier` и возвращает `403 ProblemDetails` «Это чужая запись». Третий: пациент вручную отправляет AJAX-отмену чужого id. Handler вызывает `AppointmentManager.CancelAsync`, а `EnsureCanManage` проверяет владельца и бросает `AppointmentOperationException(403)`, который превращается в JSON `403`.

> В интерфейсе список и так фильтруется по `CurrentUserId`, а кнопка показывается только если policy вернула успех. Но это только UX: даже если кнопку подделать, сервер всё равно проверит владельца. В итоге чужой пользователь не получает ни данных, ни возможности изменить запись.

**Точные ответы, которые я проверил**

| Сценарий | Ответ |
|---|---|
| API без токена | `401 {"title":"Требуется JWT-токен"}` |
| API с токеном пациента на чужой id | `403 {"title":"Это чужая запись"}` |
| AJAX-отмена чужого id | `403 {"ok":false,"message":"Это чужая запись"}` |
| Пациент на `/Admin/Dashboard` | `403` |

---

# Приложение А. Сценарий живой демонстрации на 5–7 минут

1. **Razor**: `/Doctors` → исходный код → данные уже в HTML.
2. **AJAX**: пациент отменяет запись → Network → `X-CSRF-TOKEN` → JSON → DOM обновился.
3. **SignalR**: врач в другой вкладке видит новую запись/подтверждение без перезагрузки.
4. **REST + JWT**: Swagger → login → Authorize → GET v1/v2 → без токена `401`.
5. **403**: пациент открывает `/Admin/Dashboard` → `403`; чужой id в API → `403`.
6. **EF Core**: миграция → индексы → `Include` → M:N.
7. **Безопасность**: JWT tamper → `401`; XSS-жалоба экранирована; CSP в заголовках; logout GET vs POST.

# Приложение Б. Команды для проверки

```bash
# Сборка и запуск
dotnet build
dotnet ef database update --project src/MedCenter
dotnet run --project src/MedCenter

# Сквозные проверки
python3 tests/smoke/smoke.py http://localhost:5080
python3 tests/smoke/pages.py http://localhost:5080
dotnet run --project tests/RealtimeProbe -- http://localhost:5080 17

# Схема и индексы
sqlite3 src/MedCenter/medcenter.db ".tables"
sqlite3 src/MedCenter/medcenter.db ".indexes Appointments"
sqlite3 src/MedCenter/medcenter.db ".schema AppointmentServices"
```

# Приложение В. Что честно сказать про ограничения

- SQLite выбран для запуска без внешней СУБД; модель EF Core переносима на PostgreSQL.
- JWT-ключ в `appsettings.json` — демонстрационный; в продакшене — секреты и ротация.
- SignalR не хранит события для офлайн-клиентов; источник истины — БД, после reconnect страница перечитывает состояние.
- Постоянные ключи Data Protection явно не настроены; в локальном демо работает дефолтное файловое кольцо, в контейнере/мультиинстансе это нужно настраивать.
- Swagger UI получает ослабленный CSP только на `/swagger`.
- Нет refresh-токенов и отзыва JWT; для продакшена нужен более полный lifecycle.
- Нет очереди уведомлений/outbox; доставка SignalR — best effort.

# Приложение Г. Ссылки

- Репозиторий: https://github.com/TR-Artem/AspNet
- README: https://github.com/TR-Artem/AspNet/blob/main/README.md
- Проверка: https://github.com/TR-Artem/AspNet/blob/main/docs/VERIFICATION.md
- Тезисы и сценарий: https://github.com/TR-Artem/AspNet/blob/main/docs/PRESENTATION.md
- Презентация PPTX: https://github.com/TR-Artem/AspNet/blob/main/docs/MedCenter-Presentation.pptx
- Презентация PDF: https://github.com/TR-Artem/AspNet/blob/main/docs/MedCenter-Presentation.pdf
- Скриншоты: https://github.com/TR-Artem/AspNet/tree/main/docs/screenshots
