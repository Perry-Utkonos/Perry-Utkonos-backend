# Perry-Utkonos Backend

Сервер приложения знакомств. Пользователь заполняет анкету, публикует фотографии и выбирает, с кем познакомиться. После взаимного лайка у пары появляется личный чат. Для участников пары доступны расклад Таро и ежедневные рекомендации.

**ASP.NET Core 10** · **PostgreSQL 17** · **EF Core / Npgsql** · **MediatR** · **WebSocket**

[Быстрый старт](#быстрый-старт) · [Архитектура](#архитектура) · [HTTP и WebSocket](#http-и-websocket) · [Настройки](#настройки)

## Быстрый старт

Для локального запуска нужны **.NET SDK 10** и работающий **Docker с Compose v2**. Запустите LocalLauncher из корня репозитория.

```sh
dotnet run --project tools/LocalLauncher
```

[LocalLauncher](tools/LocalLauncher/Program.cs) запускает PostgreSQL через [Docker Compose](compose.chat-local.yml), ждёт готовности базы, собирает и запускает `Perry.Api`. При первом старте API создаёт схемы в локальной базе `chat_local` на `127.0.0.1:55432`.

| Куда перейти | Что проверить |
| --- | --- |
| [Локальная страница](http://localhost:7000/chat-local) | Регистрация, анкеты, фотографии, лайки и переписка |
| [Swagger UI](http://localhost:7000/swagger) | HTTP-методы, модели запросов и авторизация по JWT |
| [Готовность базы и чата](http://localhost:7000/api/chat-local/health) | При доступной таблице диалогов вернётся `"status": "ready"` |

Страница `/chat-local` встроена в API. Её можно открыть без Node.js и отдельного React-клиента.

### Проверка чата в двух вкладках

1. Откройте [локальную страницу](http://localhost:7000/chat-local) в двух вкладках. Зарегистрируйте два аккаунта с разными логинами и адресами почты. Регистрация доступна с 18 лет.
2. Заполните обе анкеты, добавьте хотя бы по одной фотографии и нажмите **Опубликовать анкету**. Черновики в ленту не попадают.
3. В каждой вкладке нажмите **Обновить**, выберите второго участника в разделе **Анкеты** и поставьте лайк.
4. После второго лайка откройте диалог в обеих вкладках. Отправьте сообщение и проверьте, что оно появилось у собеседника без перезагрузки страницы.

### Остановка

Нажмите `Ctrl+C` в терминале запуска. Из другого терминала API можно остановить командой `stop`.

```sh
dotnet run --project tools/LocalLauncher -- stop
```

PostgreSQL продолжит работать. Команда `docker compose stop` остановит контейнер и сохранит данные.

```sh
docker compose -f compose.chat-local.yml stop
```

## Архитектура

`Perry.Api` — модульный монолит. Все модули работают в одном процессе. [Program.cs](src/Perry.Api/Program.cs) читает конфигурацию, регистрирует зависимости, подключает HTTP-маршруты, WebSocket и фоновые службы.

[![Архитектура Perry.Api. Клиенты, HTTP и WebSocket, модули, фоновые службы и обмен событиями через PostgreSQL](./architecture.png)](./architecture.png)

*Нажмите на схему, чтобы открыть её в полном размере.*

> [!NOTE]
> Для проверки готовности используйте [`/api/chat-local/health`](src/Perry.Api/Chat/Local/LocalChatEndpoints.cs). Маршрут `/api/health`, обозначенный на схеме, в этой версии отсутствует.

Файлы обрабатывает непосредственно модуль Media. Команды WebSocket проходят через [WsGateway](src/Perry.Api/Gateway/WsGateway.cs) и [WsRouter](src/Perry.Api/Gateway/WsRouter.cs) к обработчикам MediatR.

### Модули

| Модуль | Зона ответственности |
| --- | --- |
| [Auth](src/Modules/Auth/README.md) | Регистрация, вход по логину или почте, JWT, обновление и отзыв сессий, расчёт натальной карты |
| [Profiles](src/Modules/Profiles/README.md) | Черновики и публикация анкет, интересы, цели и фотографии. В публичной карточке виден возраст, дата рождения доступна владельцу |
| [Matching](src/Modules/Matching/README.md) | Лента опубликованных анкет, лайки, пропуски, взаимные совпадения и блокировки |
| [Chat](src/Modules/Chat/README.md) | Личные диалоги, история сообщений, доставка событий и отметки о прочтении |
| [Media](src/Modules/Media/README.md) | Загрузка и выдача изображений JPEG, PNG, WebP и GIF. По умолчанию до 5 МБ на файл |
| [Scrapper](src/Modules/Scrapper) | Загрузка ежедневных гороскопов с `horo.mail.ru` и сохранение в PostgreSQL |
| [Recommendations](src/Modules/Recommendations) | Рекомендации среди действующих мэтчей с учётом знаков зодиака, общих интересов и целей |
| [Tarot](src/Modules/Tarot) | Расклад для участников диалога с локальной трактовкой или ответом внешней языковой модели |

### Как сообщение доходит до собеседника

1. Клиент отправляет `chat.send` через `/ws`. Шлюз определяет отправителя по JWT, а [политика чата](src/Perry.Api/Social/SocialModules.cs) проверяет действующий мэтч.
2. [ChatService](src/Modules/Chat/Chat.Infrastructure/ChatService.cs) сохраняет сообщение и запись в `chat.Outbox` в одной транзакции. Каждое сообщение получает порядковый номер `sequence` внутри диалога.
3. Фоновый [ChatDispatcher](src/Perry.Api/Chat/ChatDispatcher.cs) обрабатывает запись и публикует событие через MediatR. После фиксации транзакции PostgreSQL уведомляет подписчиков канала `perry_events_v1`.
4. [PostgresEvents](src/Perry.Api/Gateway/PostgresEvents.cs) на каждом экземпляре API получает идентификаторы, читает сообщение из базы, повторно проверяет доступ и отправляет `chat.message.sent` подключённым участникам.

Экземпляры API обмениваются уведомлениями через PostgreSQL `LISTEN/NOTIFY`. История хранится в таблицах. После разрыва соединения клиент запрашивает пропущенные сообщения через `chat.history` с полем `after`, равным последнему непрерывно полученному номеру `sequence`.

## HTTP и WebSocket

### HTTP

| Метод и путь | Назначение |
| --- | --- |
| `POST /auth/register`, `POST /auth/login` | Создать аккаунт или войти, получить токены и данные пользователя |
| `POST /auth/refresh`, `POST /auth/logout` | Обновить токены или завершить сессию |
| `GET /auth/me` | Получить данные текущего аккаунта |
| `GET`, `POST /api/chat/conversations` | Получить список диалогов или открыть диалог с участником мэтча |
| `GET`, `POST /api/chat/conversations/{id}/messages` | Получить историю или отправить сообщение |
| `PUT /api/chat/conversations/{id}/read`, `GET /api/chat/conversations/{id}/reads` | Обновить или получить позиции прочтения |
| `POST /api/media/upload` | Загрузить изображение через `multipart/form-data`, поле `file` |
| `GET /images/{name}` | Открыть загруженное изображение по публичной ссылке |

Для защищённых методов передайте заголовок `Authorization: Bearer <accessToken>`. Пример регистрации и правила обновления токенов приведены в [документации Auth](src/Modules/Auth/README.md).

### WebSocket

После входа подключитесь к `ws://localhost:7000/ws?access_token=<JWT>`, подставив значение `accessToken`. Шлюз сверяет браузерный `Origin` со схемой и адресом HTTP-запроса. При проксировании сохраните исходный заголовок `Host`.

Каждая команда содержит `type`, строковый `requestId` и объект `payload`. Пример ниже запрашивает первые 20 анкет в ленте.

```json
{
  "type": "matching.feed",
  "requestId": "feed-1",
  "payload": { "limit": 20, "offset": 0 }
}
```

Ответ приходит с тем же `requestId`. При успехе сервер возвращает `type: "result"` и `payload`, при ошибке — `type: "error"`, `status` и `detail`.

| Задача | Команды |
| --- | --- |
| Анкеты | `profiles.me`, `profiles.update`, `profiles.get` |
| Знакомства | `matching.feed`, `matching.like`, `matching.pass`, `matching.likes`, `matching.list` |
| Управление парой | `matching.unmatch`, `matching.block`, `matching.unblock` |
| Диалоги | `chat.create`, `chat.list`, `chat.history`, `chat.send`, `chat.read`, `chat.reads` |
| Расклад и рекомендации | `tarot.draw`, `recommendations.daily`, `recommendations.rebuild` |

Сервер также отправляет события `matching.created`, `matching.ended`, `chat.message.sent` и `chat.read`. Событие о новом сообщении может прийти раньше ответа на команду. Объединяйте сообщения по `message.id`, а при повторной отправке того же текста сохраняйте исходный `clientMessageId`.

[Протокол чата и ограничения](src/Modules/Chat/README.md) · [Поля анкеты](src/Modules/Profiles/README.md) · [Команды знакомств](src/Modules/Matching/README.md)

## Настройки

Локальные параметры хранятся в [appsettings.ChatLocal.json](src/Perry.Api/appsettings.ChatLocal.json). Значения можно переопределять через переменные окружения.

| Переменная | Назначение |
| --- | --- |
| `Api__Port` | Порт API, по умолчанию `7000`. Для команды `stop` укажите тот же порт |
| `Media__StoragePath` | Каталог изображений, по умолчанию `src/Perry.Api/media/` при запуске через LocalLauncher |
| `Media__MaxFileSizeBytes` | Максимальный размер файла в байтах |
| `Scrapper__ScheduleEnabled` | Значение `false` отключает фоновый сбор гороскопов |
| `Tarot__Ai__BaseUrl`, `Tarot__Ai__Model`, `Tarot__Ai__ApiKey` | Настройки внешней модели для Таро. Без этих параметров используется локальная трактовка |

### Общая база для команды

Режим `Shared` предназначен для разработки с нескольких компьютеров. Для него нужны доступ через Tailscale, подготовленные схемы PostgreSQL и пароль в `Shared:Password` через .NET User Secrets либо в переменной окружения `Shared__Password`.

```sh
dotnet run --project tools/LocalLauncher -- shared
```

В этом режиме [SharedDatabase](src/Perry.Api/SharedDatabase.cs) проверяет существующие таблицы. Изменения видны всем участникам команды. Если изображения должны открываться с разных экземпляров API, настройте для них общее файловое хранилище через `Media__StoragePath`.
