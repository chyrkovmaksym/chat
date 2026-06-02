# План розвитку ParallelChatServer → повноцінна розподілена чат-система

Документ описує поетапний шлях від **поточної мінімальної реалізації** (ASP.NET Core + raw WebSockets, in-memory, без auth/БД/клієнта) до **рішення на 15 балів** з React-клієнтом, авторизацією, персистентністю, тестами, Docker і можливістю демонстрації в локальній мережі.

---

## 0. Поточний стан і gap-аналіз

### Що вже є (база для захисту)

| Вимога практичної                                 | Статус                                             |
| ------------------------------------------------- | -------------------------------------------------- |
| Серверний модуль                                  | ✅ `ParallelChatServer`                            |
| Конкурентне обслуговування (async per connection) | ✅ `WebSocketSessionLoop` + `Task` на кожне WS     |
| Потокобезпечні структури                          | ✅ `ConcurrentDictionary`, `SemaphoreSlim` на send |
| Реєстрація унікальних імен                        | ✅ `register` (без пароля)                         |
| Приватні повідомлення                             | ✅ `private_message`                               |
| Групи                                             | ✅ `join_group`, `group_message`                   |
| Офлайн private (обмежено)                         | ✅ черга до 100, flush при reconnect               |
| Відключення / reconnect                           | ✅ `DisconnectUser`, replace connection            |
| Handler-архітектура, SOLID на сервері             | ✅                                                 |

### Що відсутнє для повного проєкту (15 балів)

| Вимога                                         | Статус                                      |
| ---------------------------------------------- | ------------------------------------------- |
| Клієнтський модуль (UI)                        | ✅ `client/` (React + Vite)                  |
| Авторизація (логін/пароль, JWT або сесії)      | ✅ REST + WS JWT                             |
| БД / персистентність                           | ✅ EF Core + PostgreSQL                      |
| Журнал подій + статус доставлення              | ✅ запис у БД; ❌ viewer API (§13)           |
| Перелік учасників (broadcast/API)              | ✅ `list_users` + presence                   |
| Форматування повідомлень                       | ✅ Markdown                                  |
| Файли / мультимедіа                            | ✅ images, audio, video, pdf                 |
| `leave_group`                                  | ✅                                           |
| Структурований JSON-протокол (клієнт ↔ сервер) | ✅ v2 envelope                               |
| Тести (unit + integration)                     | ✅ `ParallelChatServer.sln`, `make test`   |
| Docker + Makefile (dev)                        | ✅ `make dev`, `server/` + `client/` images   |
| Документація моделі паралелізму + LAN-тест     | ✅ [`docs/DEFENSE.md`](docs/DEFENSE.md); LAN smoke — H |
| WSS / шифрування транспорту                    | ❌ (опційно після MVP)                      |

### Цільова структура репозиторію (monorepo)

```
ParallelChatServer/          # корінь git-репо (можна перейменувати в ParallelChat)
├── PLAN.md                  # цей файл
├── Makefile                 # dev: up / down / test / logs
├── docker-compose.yml       # server + db + client (dev)
├── README.md                # запуск, LAN, захист, модель паралелізму
├── docs/
│   ├── ARCHITECTURE.md      # діаграми, SOLID, потоки даних
│   ├── PROTOCOL.md          # WS + REST контракт
│   └── DEFENSE.md           # текст для захисту (паралелізм, відмовостійкість)
├── server/                  # поточний ASP.NET проєкт (перенести з кореня)
│   ├── ParallelChatServer.sln (опційно)
│   ├── src/ParallelChatServer/
│   └── tests/
│       ├── ParallelChatServer.UnitTests/
│       └── ParallelChatServer.IntegrationTests/
├── client/                  # React + TypeScript (Vite)
│   ├── package.json
│   └── src/
└── .github/workflows/       # CI: build + test (опційно)
```

**Примітка:** сервер і тести перенесено в `server/` та `server/tests/` (фаза G.2).

---

## 1. Фази виконання (огляд)

| Фаза  | Назва                    | Результат                                     | Орієнтовна залежність |
| ----- | ------------------------ | --------------------------------------------- | --------------------- |
| **A** | Протокол v2 + фундамент  | Єдиний JSON envelope, події, список users     | —                     |
| **B** | Auth + користувачі в БД  | JWT, register/login, зв’язок WS з identity    | A                     |
| **C** | Персистентність + журнал | PostgreSQL/SQLite, історія, delivery status   | B                     |
| **D** | Медіа та форматування    | Upload, markdown/rich, binary over WS         | A, C                  |
| **E** | React-клієнт             | Повний UI, LAN-ready                          | A, B                  |
| **F** | Тести                    | Unit + integration, coverage критичних шляхів | A–D                   |
| **G** | DevOps                   | ✅ Docker, Makefile, compose, `server/`       | B, E                  |
| **H** | Захист і polish          | README, DEFENSE, метрики, опційно WSS         | усе                   |

Порядок **B → C** можна частково паралелити з **E** (mock API), але для інтеграційних тестів краще B перед E.

---

## 2. Фаза A — Протокол v2 і серверні можливості без БД

**Мета:** підготувати контракт для React і тестів; закрити обов’язкові «перелік учасників» і `leave_group` до появи БД.

### A.1 Специфікація протоколу (`docs/PROTOCOL.md`)

- **Transport:** WebSocket `ws://host:port/ws` (пізніше `wss://`).
- **Формат:** усі кадри — JSON UTF-8 text; максимум 64 KB (зберегти ліміт, винести в config).
- **Envelope вхід:**

```json
{
  "action": "register",
  "requestId": "optional-uuid",
  "payload": {}
}
```

- **Envelope вихід:**

```json
{
  "type": "message|event|error|ack",
  "requestId": "...",
  "payload": {}
}
```

- **Події (server → client):** `user.online`, `user.offline`, `users.list`, `group.joined`, `group.left`, `message.private`, `message.group`, `message.system`.
- **Команди (client → server):** існуючі + `leave_group`, `list_users`, `list_groups`, `ping`.

### A.2 Рефакторинг сервера під envelope

| Задача                   | Файли / підхід                                                                       |
| ------------------------ | ------------------------------------------------------------------------------------ |
| Константи actions        | `Protocol/ChatActions.cs`                                                            |
| Парсинг envelope         | `Protocol/JsonPayloadReader.cs` або `Protocol/MessageEnvelope.cs`                    |
| Відповіді через builder  | `Protocol/ServerMessageFactory.cs` (без дублювання JSON-рядків у handlers)           |
| Handlers оновити         | `Messaging/Handlers/*` — повертати structured events                                 |
| `leave_group`            | `LeaveGroupMessageHandler` + `IChatService.LeaveGroup`                               |
| `list_users`             | handler → snapshot `_activeUsers` keys (+ опційно «був онлайн» пізніше з БД)         |
| Broadcast online/offline | `IChatService` → `IConnectionRegistry` + `IUserPresenceNotifier` (інтерфейс для SRP) |

**SOLID:** не роздувати `ChatService` — виділити:

- `IConnectionRegistry` — online connections
- `IPresenceService` — notify all / group
- `ChatService` оркеструє або стає тонким facade

### A.3 Конфігурація

`appsettings.json`:

```json
"Chat": {
  "MaxMessageBytes": 65536,
  "MaxOfflineMessagesPerUser": 100,
  "MaxUsernameLength": 32
}
```

`IOptions<ChatOptions>` замість констант у класі.

### A.4 Логування

- Замінити `Console.WriteLine` → `ILogger<T>` у handlers, `ChatService`, `WebSocketSessionLoop`.
- Рівні: Information (connect/disconnect), Warning (validation), Debug (dispatch).

**Критерій готовності A:** wscat/скрипт отримує JSON-події `users.list`, `user.offline` після disconnect, `leave_group` працює; README чернетка протоколу.

---

## 3. Фаза B — Авторизація

**Мета:** повноцінна auth: облікові записи в БД, JWT для REST і WS, унікальність username через БД, а не лише in-memory.

### B.1 Вибір стеку (рекомендація)

| Компонент                   | Вибір                                             | Обґрунтування                        |
| --------------------------- | ------------------------------------------------- | ------------------------------------ |
| БД (dev)                    | **PostgreSQL** у Docker                           | близько до «прод», добре для захисту |
| БД (CI/локально без Docker) | SQLite fallback або Testcontainers                | швидкі тести                         |
| ORM                         | **EF Core**                                       | стандарт для ASP.NET, міграції       |
| Auth                        | **JWT Bearer** + refresh token (опційно)          | stateless WS upgrade                 |
| Паролі                      | **ASP.NET Identity** або власні `IPasswordHasher` | не зберігати plain text              |

### B.2 Модель даних (мінімум)

```
Users: Id, Username (unique), PasswordHash, CreatedAt
RefreshTokens: Id, UserId, Token, ExpiresAt (якщо refresh)
```

WS-реєстрація після auth:

1. Клієнт: `POST /api/auth/register` або `/login` → `{ accessToken, expiresIn }`.
2. Підключення: `ws://host/ws?access_token=...` або перше повідомлення `{ "action": "auth", "token": "..." }`.
3. Сервер валідує JWT → `ClientSession.UserId` → дозволяє `private_message` / groups.

**Зміни в протоколі:**

- `register` (username only) **замінити** на `authenticate` з JWT **або** залишити `register` лише для anonymous demo (режим feature flag) — для захисту краще **тільки JWT**.
- Handlers: `AuthenticatedMessageHandler` перевіряє `session.IsAuthenticated`.

### B.3 Шари сервера (чиста архітектура)

```
Domain/           # entities, value objects (Username, GroupName)
Application/      # use cases: RegisterUser, SendPrivateMessage (interfaces)
Infrastructure/   # EF, JWT, ClientConnection (існуюче)
Api/              # Minimal API / WS map
```

Поточні папки `Services/`, `Messaging/` поступово відповідають **Application** + **Api**; нові проєкти в solution або namespaces:

- `ParallelChatServer.Application`
- `ParallelChatServer.Infrastructure.Persistence`

**Прагматичний варіант без multi-project на старті:** папки `Domain/`, `Application/`, `Infrastructure/Persistence/` в одному csproj, потім split.

### B.4 Безпека

- Rate limit на `/api/auth/login` (middleware або `AspNetCoreRateLimit`).
- Валідація username: ті самі правила + unique в БД.
- CORS для React dev (`localhost:5173`) і LAN IP.

**Критерій готовності B:** два користувачі з паролями, без токена WS закривається з `error`; з токеном — private/group.

---

## 4. Фаза C — Персистентність, журнал, доставка

**Мета:** виконати пункти 5–8 з опису задачі (журнал, офлайн з БД, статус доставлення).

### C.1 Розширена модель

```
Messages: Id, SenderId, TargetUserId?, GroupName?, Content, ContentType (text|markdown|file), CreatedAt, DeliveryStatus
Groups: Id, Name
GroupMembers: GroupId, UserId
MessageAttachments: Id, MessageId, StorageKey, FileName, MimeType, Size
AuditLog / Events: Id, Type, UserId, PayloadJson, CreatedAt
```

### C.2 Сервіси

| Сервіс                    | Відповідальність                                  |
| ------------------------- | ------------------------------------------------- |
| `IMessageRepository`      | зберегти, отримати offline, оновити status        |
| `IGroupRepository`        | членство персистентне (переживає restart сервера) |
| `IMessageDeliveryService` | online → push WS; offline → DB + status `Pending` |
| `IEventLogService`        | append-only журнал для захисту                    |

### C.3 Поведінка

- При старті сервера: **не** відновлювати WS, але групи/члени — з БД.
- Reconnect: `authenticate` → доставити `Pending` / `Sent` → `Delivered` після ack від клієнта (новий action `message.ack`).
- Group messages: політика зберегти в БД + push online (узгодити з поточною «без echo sender»).

### C.4 Міграції EF

- `dotnet ef migrations add Initial`
- Seed опційний (demo users) лише Development.

**Критерій готовності C:** рестарт сервера не втрачає історію; offline user отримує чергу після login; в БД видно `DeliveryStatus`.

---

## 5. Фаза D — Форматування, файли, мультимедіа

**Мета:** закрити вимоги «текстові, форматування, файли, мультимедіа».

### D.1 Форматування

- `ContentType`: `text/plain`, `text/markdown`.
- Клієнт: рендер markdown (наприклад `react-markdown`) + sanitization (`DOMPurify`).
- Сервер: опційна валідація розміру, заборона небезпечних payload; **не** рендерити HTML на сервері.

### D.2 Файли та мультимедіа

| Підхід      | Опис                                                                     |
| ----------- | ------------------------------------------------------------------------ |
| REST upload | `POST /api/files` (multipart) → `{ fileId, url }`                        |
| WS notify   | повідомлення з `attachmentIds` або inline metadata                       |
| Зберігання  | локальна папка `storage/` у dev; volume в Docker; пізніше S3-совместимий |

Обмеження: max file size (config, default 50 MB), allowed MIME whitelist (images, audio, video, pdf).

### D.3 Binary через WebSocket (опційно)

- Для великих файлів краще **не** base64 у WS; тільки metadata + HTTP download.
- Якщо потрібна демонстрація «binary frame» — окремий action `file.chunk` (низький пріоритет).

**Критерій готовності D:** клієнт надсилає зображення в групу; інші бачать preview + download.

---

## 6. Фаза E — React-клієнт

**Мета:** «гарний» UI, clean architecture, робота в LAN, демонстрація N клієнтів.

### E.1 Стек

| Технологія                   | Призначення          |
| ---------------------------- | -------------------- |
| Vite + React 19 + TypeScript | швидкий dev          |
| TanStack Query               | REST auth, file list |
| Zustand або Redux Toolkit    | WS state, presence   |
| Tailwind CSS + shadcn/ui     | UI                   |
| React Router                 | login / chat         |

### E.2 Структура клієнта (чиста архітектура)

```
client/src/
├── app/              # providers, router
├── features/
│   ├── auth/         # login, register forms + api
│   ├── chat/         # rooms, messages, groups
│   └── presence/     # online users sidebar
├── shared/
│   ├── api/          # axios/fetch + interceptors (JWT)
│   ├── ws/           # WebSocketClient class (reconnect, heartbeat)
│   └── ui/           # components
└── entities/         # types: User, Message, Group (DTO з PROTOCOL.md)
```

### E.3 Функціонал UI

- [x] Login / Register
- [x] Список онлайн-користувачів (real-time)
- [x] Private chat (1:1)
- [x] Groups: create/join/leave, group chat
- [x] Індикатор доставки / прочитання (якщо є ack)
- [x] Offline badge + історія після reconnect
- [x] Markdown composer + preview
- [x] File picker + progress upload
- [x] Налаштування сервера: `VITE_API_URL`, `VITE_WS_URL` (для LAN — IP машини)

### E.4 LAN

- Сервер слухає `0.0.0.0` (вже є).
- Документація: `http://<LAN-IP>:5050`, `ws://<LAN-IP>:5050/ws`.
- CORS: configurable `AllowedOrigins` в appsettings.
- Клієнт у Docker: build args з `VITE_*` для IP хоста.

**Критерій готовності E:** 3+ браузери/вкладки на різних machines в одній Wi‑Fi мережі обмінюються private + group.

---

## 7. Фаза F — Тести

**Мета:** верифікація вимог практичної роботи автоматично.

### F.1 Unit-тести (`ParallelChatServer.UnitTests`)

| Область                   | Приклади                                              |
| ------------------------- | ----------------------------------------------------- |
| `ChatService` / use cases | username validation, offline queue cap, leave group   |
| Handlers                  | mock `IChatService`, невалідний JSON → error envelope |
| `MessageDispatcher`       | unknown action, routing                               |
| Auth                      | password hash, JWT claims                             |

### F.2 Integration-тести (`ParallelChatServer.IntegrationTests`)

| Сценарій                      | Техніка                                        |
| ----------------------------- | ---------------------------------------------- |
| WS register → private → group | `WebApplicationFactory` + `ClientWebSocket`    |
| Reconnect + offline flush     | два послідовні connect                         |
| Concurrent clients            | `Task.WhenAll` 10–50 WS (навантаження легке)   |
| Auth flow                     | HTTP login + WS with token                     |
| DB                            | Testcontainers PostgreSQL або SQLite in-memory |

### F.3 E2E (опційно, низький пріоритет)

- Playwright: login UI → send message (після стабілізації UI).

### F.4 CI

- `make test` → `dotnet test` + `npm run test` (vitest для клієнта, якщо додасте).

**Критерій готовності F:** ≥80% coverage на `Application`/`Services` критичних шляхів; integration green в CI.

**Статус:** ✅ 24 тести (`make test`), Testcontainers PostgreSQL, [`docs/TESTING.md`](docs/TESTING.md).

---

## 8. Фаза G — Docker і Makefile

### G.1 `docker-compose.yml` (dev)

```yaml
services:
  db: # postgres:16
  server: # build ./server, depends_on db, ports 5050
  client: # build ./client, ports 5173, env VITE_API_URL
```

### G.2 `Makefile` цілі

| Target         | Дія                             |
| -------------- | ------------------------------- |
| `make dev`     | `docker compose up --build`     |
| `make down`    | `docker compose down`           |
| `make test`    | unit + integration              |
| `make logs`    | `docker compose logs -f server` |
| `make migrate` | `dotnet ef database update` (`server/`) |

### G.3 Dockerfile server

- Multi-stage: SDK build → aspnet runtime
- `ASPNETCORE_URLS=http://0.0.0.0:5050`
- Healthcheck: `GET /health`

### G.4 Dockerfile client

- Build static → nginx **або** dev server у compose для HMR

**Критерій готовності G:** на чистій машині з Docker: `make dev` → відкрити UI → чат працює.

**Статус:** ✅ `docker-compose.yml` (db + server + client), [`server/Dockerfile`](server/Dockerfile), [`client/Dockerfile`](client/Dockerfile), [`Makefile`](Makefile), `GET /health`.

---

## 9. Фаза H — Документація для захисту та розширення

### H.1 `docs/DEFENSE.md` (обов’язково для 15 балів)

- **Модель паралельної обробки:** ASP.NET Core thread pool + **один async loop на WebSocket** (не один thread на клієнт OS); I/O-bound → `async/await`; CPU-bound (якщо з’явиться) → `Channel` / `Task.Run` обмежено.
- **Синхронізація:** `ConcurrentDictionary`, per-connection `SemaphoreSlim`, conditional remove при disconnect.
- **Масштабованість:** vertical scaling; обмеження in-memory (до БД — що змінилось); горизонтальний scaling — backlog (Redis backplane, sticky sessions) як **future work**.
- **Відмовостійкість:** reconnect, offline queue, DB persistence, health checks.
- **Тестування в мережі:** скріншоти/логи LAN, таблиця latency (опційно).

### H.2 `README.md`

- Quick start: local `dotnet run` + `npm run dev`
- Docker: `make dev`
- Env variables table
- Smoke test checklist (з handoff)

### H.3 Опційні розширення (після обов’язкових)

| Тема               | Опис                                                       |
| ------------------ | ---------------------------------------------------------- |
| **TLS / WSS**      | reverse proxy (Caddy/Traefik) або Kestrel cert             |
| **E2E encryption** | Signal-style або shared room keys — окремий research spike |
| **SignalR**        | не потрібен, якщо raw WS задовольняє вимоги                |
| **Metrics**        | Prometheus + Grafana (demonstration)                       |

---

## 10. Мапінг вимог практичної → фази

| Вимога з методички             | Фаза                                         |
| ------------------------------ | -------------------------------------------- |
| Сервер + клієнт                | E + існуючий сервер                          |
| Багато одночасних клієнтів     | A (presence) + F (concurrent test) + DEFENSE |
| Private + groups               | є → A (`leave_group`), C (persist)           |
| Перелік учасників, відключення | A (`list_users`, events)                     |
| Офлайн / reconnect             | є → C (DB)                                   |
| Текст + форматування           | D + E                                        |
| Файли + мультимедіа            | D + E                                        |
| Журнал + статус доставлення    | C                                            |
| Розподіленість / LAN           | E + H                                        |
| Auth                           | B                                            |
| Обґрунтування паралелізму      | H                                            |

---

## 11. Порядок ітерацій (конкретний backlog)

Кожен пункт — окремий PR або commit за запитом користувача.

1. ~~**A.1**~~ `docs/PROTOCOL.md` + `ChatOptions` в appsettings
2. ~~**A.2**~~ Server JSON envelope + `ServerMessageFactory`
3. ~~**A.3**~~ `leave_group`, `list_users`, presence broadcast
4. ~~**A.4**~~ `ILogger` замість Console
5. ~~**B.1**~~ EF Core + User entity + migrations
6. ~~**B.2**~~ `/api/auth/register`, `/api/auth/login`, JWT middleware
7. ~~**B.3**~~ WS authenticate; оновити handlers
8. ~~**C.1**~~ Messages + Groups tables + repositories
9. ~~**C.2**~~ Delivery status + event log + reconnect flush з БД
10. ~~**D.1**~~ File upload API + storage volume
11. ~~**D.2**~~ Markdown content type в протоколі та UI
12. ~~**E.1**~~ Scaffold React (Vite) + auth screens
13. ~~**E.2**~~ WebSocket hook + chat UI + presence sidebar
14. ~~**E.3**~~ Groups UI + file upload UI
15. ~~**F.1**~~ Unit tests handlers + ChatService
16. ~~**F.2**~~ Integration tests WS + auth + DB
17. ~~**G.1**~~ docker-compose + Dockerfiles + Makefile
18. ~~**G.2**~~ Move server to `server/`
19. **H.1** README + DEFENSE + ARCHITECTURE
20. **H.2** (Optional) WSS via Traefik

---

## 12. Ризики та рішення

| Риск                                 | Мітигація                                                |
| ------------------------------------ | -------------------------------------------------------- |
| Scope creep (SignalR, microservices) | тримати monolith + monorepo до захисту                   |
| Breaking зміни протоколу             | версія в envelope `"v": 2`, підтримка v1 один спринт     |
| Over-engineering (багато csproj)     | спочатку folders, split пізніше                          |
| LAN / CORS / mixed content           | env-based URLs, HTTP у dev, WSS у prod doc               |
| Тести flaky WS                       | deterministic `WebApplicationFactory`, timeouts з config |

---

## 13. Критерії «готово до захисту»

- [x] `make dev` піднімає server + db + client
- [ ] 3+ клієнти в LAN: private, group, file, markdown (ручна перевірка)
- [x] Auth: не можна читати чужі private без login (JWT + integration tests)
- [x] Restart server: групи/історія з БД; offline доставка (integration tests)
- [x] `dotnet test` + документована модель паралелізму ([`docs/TESTING.md`](docs/TESTING.md), [`docs/DEFENSE.md`](docs/DEFENSE.md))
- [ ] Журнал подій переглядається (API або admin endpoint)
- [ ] Код без зайвих коментарів, SOLID на server і client
- [x] PLAN.md оновлено: виконані пункти відмічені

---

## 14. Девіації від методички (для звіту)

| Рішення                              | Обґрунтування                                        |
| ------------------------------------ | ---------------------------------------------------- |
| Raw WebSockets замість TCP sockets   | стандарт для web-клієнта, той самий concurrent model |
| React замість desktop-клієнта        | демонстрація в браузері з LAN, сучасний UI           |
| PostgreSQL замість файлового сховища | цілісність, транзакції, звітність для журналу        |
| JWT замість session cookie           | зручно для WS query string / header                  |
| Відмова від SignalR                  | явний контроль протоколу та навчальна цінність       |

---

_Останнє оновлення плану: фази A–G (Docker, `server/`, тести). Далі — фаза H (LAN smoke, audit viewer API, polish)._
