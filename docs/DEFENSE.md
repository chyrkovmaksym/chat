# Parallel Chat Server — модель паралельності (захист)

## Архітектура

- **Клієнт–сервер:** REST (auth, files, history) + WebSocket v2 (real-time).
- **Сервер:** ASP.NET Core, один процес, багато одночасних WebSocket-з’єднань.
- **Сховище:** PostgreSQL (повідомлення, групи, offline queue), локальні файли (`storage/`).

## Модель паралельної обробки з’єднань

**Не** «один OS-thread на клієнта». Для кожного WebSocket:

1. `AcceptWebSocketAsync` → [`WebSocketSessionLoop.RunAsync`](WebSockets/WebSocketSessionLoop.cs) — async read loop.
2. Кожен кадр обробляється через `await` (I/O-bound), thread pool не блокується на очікуванні мережі.
3. Повільний клієнт не зупиняє інших: інші loops продовжують на інших задачах пула.

Це відповідає вимозі: *конкурентне обслуговування без блокування всієї системи одним підключенням*.

## Синхронізація спільних структур

| Ресурс | Механізм | Файл |
|--------|----------|------|
| Активні WS-з’єднання | `ConcurrentDictionary<string, ClientConnection>` | [`ConnectionRegistry`](Services/ConnectionRegistry.cs) |
| Replace / disconnect | `AddOrUpdate` + `TryRemove` з відновленням, якщо в dictionary вже інший сокет (reconnect race) | той самий |
| Private offline delivery | `IPrivateDeliveryLock` — один `SemaphoreSlim` на `targetUserId` для flush/push | [`PrivateDeliveryLock`](Services/PrivateDeliveryLock.cs) |
| Групи / повідомлення | EF Core + PostgreSQL (транзакції на рівні БД) | [`ChatDbContext`](Infrastructure/Persistence/ChatDbContext.cs) |
| Offline private queue | `DeliveryStatus` + `GetPendingForUserAsync` | [`MessageRepository`](Infrastructure/Persistence/MessageRepository.cs) |

## Паралельна доставка

- **Group messages:** для кожного online-члена створюється `Task`, потім `await Task.WhenAll(tasks)` — паралельний push без блокування циклу по одному ([`MessageDeliveryService.SendGroupMessageAsync`](Application/Messaging/MessageDeliveryService.cs)).
- **Presence events:** `PresenceNotifier` — `Task.WhenAll` по всіх (або членах групи) з’єднаннях.
- **Історія REST:** async EF queries, без блокуючих sync I/O.

## Offline та цілісність

1. Private message → `Pending` у БД.
2. Якщо одержувач online → push WS; `Sent` лише після успішного send.
3. При reconnect → `FlushPendingAsync` доставляє чергу (під lock на `targetUserId`).
4. Клієнт надсилає `message_ack` → `Delivered`.
5. Переповнення черги → старі `Pending` переходять у `Dropped` (не hard delete), audit `message.dropped`.

Registry lookup використовує **канонічне** `User.Username` з БД (не raw payload), щоб уникнути розсинхрону з JWT-ключем.

## Presence grace (offline debounce)

Після видалення сокета з [`ConnectionRegistry`](Services/ConnectionRegistry.cs) подія `user.offline` **не** розсилається одразу. [`PresenceGraceService`](Services/PresenceGraceService.cs) чекає `Chat:PresenceOfflineGraceSeconds` (default **2**). Якщо той самий користувач підключився знову (`ConnectUserAsync` → `CancelPendingOffline`), offline не відправляється — інші клієнти не бачать короткого «блимання» при reload або швидкому reconnect.

## Масштабованість і обмеження

- **Vertical scaling:** більше CPU/RAM на одному вузлі; тисячі lightweight async connections на Kestrel.
- **In-memory registry:** не розділяється між інстансами сервера (horizontal scaling потребує Redis backplane / sticky sessions — future work).
- **Історія:** `GET /api/conversations/.../messages` (ліміт `Chat:HistoryLimit`).

## Тестування для демонстрації

1. 2–3 клієнти (вкладки / LAN) — `list_users`, private, group.
2. Reload сторінки — історія з REST.
3. Offline private — черга після login.
4. Логи сервера: `User connected`, `Flushed N pending messages`, group broadcast.

Див. також [`PROTOCOL.md`](PROTOCOL.md) та [`client/README.md`](../client/README.md).

## Автоматизована верифікація (фаза F)

Запуск: `make test` або `dotnet test ParallelChatServer.sln` (Docker потрібен для integration). Деталі — [`TESTING.md`](TESTING.md).

| Вимога методички | Тест |
| ---------------- | ---- |
| Потокобезпечний registry / reconnect race | `ConnectionRegistryTests.TryRemove_restores_when_removed_socket_is_stale` |
| Серіалізація private delivery | `PrivateDeliveryLockTests` |
| Протокол / auth на WS | `MessageDispatcherTests`, `ChatWebSocketTests` |
| Private + ack + offline flush | `PrivateMessageFlowTests` |
| Reconnect без втрати активної сесії | `PrivateMessageFlowTests.Reconnect_replaces_stale_socket_without_removing_active_session` |
| Групи + leave без втрати історії | `GroupChatFlowTests` |
| Offline overflow | `OfflineQueueOverflowTests` |
| Багато одночасних клієнтів | `ConcurrentClientsTests` (15 WS, sequential connect) |
