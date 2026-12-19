# Auth

В профиле ChatLocal регистрация и вход доступны на [странице чата](http://localhost:7000/chat-local). Запуск описан в [Chat](../Chat/README.md).

| HTTP | Данные |
| --- | --- |
| POST /auth/register | username, password и необязательные zodiacSign, birthDate, birthTime, birthCity, birthLatitude, birthLongitude, birthUtcOffsetMinutes |
| POST /auth/login | username, password |
| POST /auth/refresh | refreshToken |
| POST /auth/logout | refreshToken, ответ 204 |
| GET /auth/me | Authorization: Bearer <accessToken> |

Старый префикс `/api/auth` тоже работает. Для имени подходят 3–32 латинские буквы, цифры и подчёркивания. Пароль от 8 до 128 символов. Пример даты и времени рождения — `2000-09-10` и `14:30`. При указании времени нужна дата.

Если указана `birthDate`, при регистрации рассчитывается натальная карта `natalChart` (знаки и долготы Солнца и Луны, а при наличии `birthLatitude`/`birthLongitude` — Асцендент). Время рождения считается местным; `birthUtcOffsetMinutes` по умолчанию `0` (UTC). Координаты задаются только парой; допустимы широта −90…90, долгота −180…180, пояс −840…840 минут. Если не хватает времени, координат или пояса, карта помечается `approximate: true`. Если `zodiacSign` не передан, знак определяется по дате рождения. `natalChart` возвращается в `user` при регистрации, входе и обновлении токенов, а также в `/auth/me`.

Вход, регистрация и обновление возвращают accessToken, expiresAt, user, refreshToken и refreshExpiresAt. JWT действует 10 минут, сессия до 14 дней. Обновляйте токены один раз за раз и заменяйте оба значения. Повторное предъявление использованного refresh-токена отзывает всю сессию и отключает её WebSocket. Локальная страница хранит токены только в памяти вкладки.

При первом запуске ChatLocal автоматически создаются необходимые схемы и таблицы PostgreSQL. Регистрация публикует UserRegisteredEvent через Outbox. Подписчикам следует обрабатывать повторы по UserId. Демо-вход без пароля доступен только на loopback в Development.

Вне локального режима укажите Auth:Enabled, ConnectionStrings:Auth, Auth__Jwt__SigningKey (от 32 байт) и примените скрипт вручную. В Development без настроенного ключа при перезапуске меняется ключ подписи JWT.
