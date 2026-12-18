# Chat

Модуль личных текстовых переписок для монолита Perry.Api: ASP.NET Core 10, PostgreSQL и WebSocket.

## Локальный запуск

Одинаковая команда для Windows, macOS и Linux. Из корня репозитория:

```sh
dotnet run --project tools/LocalLauncher
```

Лаунчер поднимает PostgreSQL в Docker и запускает API с профилем `ChatLocal`.

1. Откройте [страницу чата](http://localhost:7000/chat-local) в двух вкладках.
2. Зарегистрируйте двух пользователей или используйте демонстрационный вход `alice` и `bob`.
3. Обновите список, выберите друг друга в «Анкетах» и поставьте по лайку. Диалог появится после взаимного лайка. Выберите его и отправьте сообщение.
4. После отмены мэтча или блокировки история недоступна до нового взаимного лайка.

Команды [Profiles](../Profiles/README.md) и [Matching](../Matching/README.md) работают через тот же WebSocket.

Регистрация и вход по паролю работают через [Auth](../Auth/README.md). Демонстрационный вход без паролей доступен только локально в Development. После перезапуска API войдите заново. Пользователь `charlie` нужен для проверки доступа к чужому диалогу.

## Остановка и база данных

API останавливается через `Ctrl+C` в терминале запуска. Из другого терминала:

```sh
dotnet run --project tools/LocalLauncher -- stop
```

Остановить PostgreSQL:

```sh
docker compose -f compose.chat-local.yml stop
```

Данные сохраняются в Docker volume. При первом запуске схема создаётся автоматически.

Для подключения к локальной базе: `127.0.0.1:55432`, база и пользователь — `chat_local`, пароль — `chat_local_only`.

Если запуск не удался, проверьте, что Docker запущен, а порт 7000 не занят другой копией API. Логи базы: `docker compose -f compose.chat-local.yml logs postgres`.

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

Ответ содержит requestId и type со значением result (payload) или error (status, detail). Событие chat.message.sent содержит payload с eventId и message. Оно приходит на все подключения обоих участников, иногда раньше ответа. Устраняйте дубли по message.id. Для повторной отправки сохраните clientMessageId. Для пропущенных сообщений используйте chat.history с after.

Если событие Outbox повреждено или диалог отсутствует, ChatDispatcher записывает идентификатор события в журнал и помечает ProcessedAt значением -infinity. После исправления данных сбросьте ProcessedAt в NULL для повторной обработки.

Лимит одного подключения — 120 команд за 10 секунд, до 32 КиБ на входящее JSON-сообщение. Поддерживается один экземпляр API. HTTP-маршруты /api/chat остаются в [Swagger](http://localhost:7000/swagger) и вызывают те же обработчики MediatR.

Вне ChatLocal включите Chat:Enabled, задайте ConnectionStrings:Chat, примените Database/001_InitialChat.sql и подключите IChatPolicy для проверки мэтчей и блокировок. Без политики создание и новая отправка вернут 503. Включите Auth или задайте внешний провайдер через Chat:Authentication:Authority и Chat:Authentication:Audience.
