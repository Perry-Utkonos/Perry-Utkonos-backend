# Chat

Модуль личных текстовых переписок для монолита Perry.Api: ASP.NET Core 10, PostgreSQL и WebSocket.

## Запуск из корня репозитория

| Режим | Команда | База PostgreSQL |
| --- | --- | --- |
| Локальный (по умолчанию) | `dotnet run --project tools/LocalLauncher` | Docker, `127.0.0.1:55432/chat_local` |
| Общий | `dotnet run --project tools/LocalLauncher -- shared` | Tailscale, `100.64.0.11:5432/postgres` |

По умолчанию API слушает порт 7000. Для другого порта задайте Api__Port и сохраните его при вызове stop. Перед переключением остановите API. Оба режима включают Auth, Profiles, Matching, Chat, Tarot, Scrapper и Recommendations.

Для общего режима включите Tailscale. Один раз на компьютере задайте пароль в разделе `Shared:Password` через «Управление секретами пользователя» проекта Perry.Api или передайте переменную окружения `Shared__Password` при запуске. Пароль не добавляйте в Git. Имя пользователя задаётся через Shared__Username (по умолчанию postgres). Для отдельной роли достаточно CONNECT, USAGE на схемы, SELECT, INSERT, UPDATE, DELETE на таблицы приложения и доступа к LISTEN/NOTIFY.

В общем режиме Docker не требуется. Запуск проверяет существующие таблицы. Изменения через API видны команде. Данные между базами не копируются. Для проверки между компьютерами запустите shared на каждом и войдите в разные аккаунты через свой localhost. Обновите все экземпляры одновременно. Старый обработчик Outbox может забрать событие без рассылки.

## Проверка

1. Откройте [страницу чата](http://localhost:7000/chat-local) в двух вкладках.
2. Зарегистрируйте двух пользователей или войдите по паролю. В локальном режиме можно выбрать демоаккаунты `alice` и `bob`.
3. Обновите список, выберите друг друга в «Анкетах» и поставьте по лайку. Диалог появится после взаимного лайка. Выберите его и отправьте сообщение.
4. После отмены мэтча или блокировки история недоступна до нового взаимного лайка.

Команды [Profiles](../Profiles/README.md) и [Matching](../Matching/README.md) работают через тот же WebSocket.

Регистрация и вход по паролю работают через [Auth](../Auth/README.md). Демонстрационный вход без паролей доступен только локально в Development. После перезапуска API войдите заново. Пользователь `charlie` нужен для проверки доступа к чужому диалогу.

## Остановка и база данных

API останавливается через `Ctrl+C` в терминале запуска. Из другого терминала:

```sh
dotnet run --project tools/LocalLauncher -- stop
```

Остановить локальный PostgreSQL в Docker можно отдельно.

```sh
docker compose -f compose.chat-local.yml stop
```

Локальные данные сохраняются в Docker volume. При первом запуске локальная схема создаётся автоматически.

Для подключения к локальной базе: `127.0.0.1:55432`, база и пользователь — `chat_local`, пароль — `chat_local_only`.

Если локальный запуск не удался, проверьте, что Docker запущен, а порт 7000 не занят другой копией API. Логи базы: `docker compose -f compose.chat-local.yml logs postgres`.

## WebSocket

После [входа](../Auth/README.md) подключитесь к `ws://localhost:7000/ws?access_token=<JWT>`. Для браузера требуется тот же origin. При истечении JWT обновите токены и переподключитесь. Вне localhost используйте WSS и исключайте access_token из журналов.

Пример команды

```json
{"type":"chat.history","requestId":"42","payload":{"conversationId":"11111111-1111-1111-1111-111111111111","after":0,"limit":50}}
```

| type | Поля payload |
| --- | --- |
| chat.create | peerId |
| chat.list | {} |
| chat.history | conversationId, необязательные before или after, limit от 1 до 100 |
| chat.send | conversationId, clientMessageId (UUID), body до 4000 символов |
| chat.read | conversationId, sequence |
| chat.reads | conversationId |
| tarot.draw | conversationId, необязательный question |
| recommendations.daily | необязательная date в формате YYYY-MM-DD |
| recommendations.rebuild | {} для пересчёта за сегодня по Москве |

Ответ содержит requestId и type со значением result (payload) или error (status, detail). Событие chat.message.sent содержит payload с eventId и message. Оно приходит на все подключения обоих участников, иногда раньше ответа. Устраняйте дубли по message.id. Для повторной отправки сохраните clientMessageId. Для пропущенных сообщений используйте chat.history с after.

Если событие Outbox повреждено или диалог отсутствует, ChatDispatcher записывает идентификатор события в журнал и помечает ProcessedAt значением -infinity. После исправления данных сбросьте ProcessedAt в NULL для повторной обработки.

Лимит одного подключения — 120 команд за 10 секунд, до 32 КиБ на входящее JSON-сообщение. Каждый экземпляр API подписывается на канал PostgreSQL perry_events_v1. HTTP-маршруты /api/chat остаются в [Swagger](http://localhost:7000/swagger) и вызывают те же обработчики MediatR.

Вне ChatLocal включите Chat:Enabled, задайте ConnectionStrings:Chat, примените Database/001_InitialChat.sql и подключите IChatPolicy для проверки мэтчей и блокировок. Без политики список пуст, чтение недоступно, создание и новая отправка вернут 503. Включите Auth или задайте внешний провайдер через Chat:Authentication:Authority и Chat:Authentication:Audience.

## Синхронизация и фоновые задачи

Для общей базы примените один раз SQL модулей Scrapper и Recommendations из их каталогов Database. При запуске shared проверяет наличие таблиц без загрузки демоданных. Даты считаются по Москве. Планировщик проверяет завершение сбора при запуске и каждые пять минут. PostgreSQL advisory lock ограничивает выполнение одним экземпляром, а horoscope."DailyRuns" хранит завершённые даты. Переменная Scrapper__ScheduleEnabled=false отключает фоновый сбор.

События chat.message.sent, chat.read (conversationId, userId, sequence), matching.created, matching.ended и отзыв сессии проходят через LISTEN/NOTIFY в одной базе. Нужен прямой доступ к PostgreSQL с постоянной сессией LISTEN. При разрыве подписки сервер закрывает WebSocket. После переподключения обновите список мэтчей, диалогов, позиции прочтения и историю с последней непрерывной sequence. Уведомления не хранятся. JWT в Development по умолчанию действует на выдавшем его процессе.

Tarot возвращает расклад инициатору. Без Tarot__Ai__BaseUrl, Tarot__Ai__Model и Tarot__Ai__ApiKey используется локальный ответ. Внешнему провайдеру передаются вопрос и ориентации карт без полей анкет. Устаревший POST /api/Scrape с необслуживаемой очередью удалён.
