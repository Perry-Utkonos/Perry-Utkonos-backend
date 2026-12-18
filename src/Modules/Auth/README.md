# Auth

В профиле ChatLocal регистрация и вход доступны на [странице чата](http://localhost:7000/chat-local). Запуск описан в [Chat](../Chat/README.md).

| HTTP | Данные |
| --- | --- |
| POST /auth/register | username, password и необязательные zodiacSign, birthDate, birthTime, birthCity |
| POST /auth/login | username, password |
| POST /auth/refresh | refreshToken |
| POST /auth/logout | refreshToken, ответ 204 |
| GET /auth/me | Authorization: Bearer <accessToken> |

Старый префикс `/api/auth` тоже работает. Для имени подходят 3–32 латинские буквы, цифры и подчёркивания. Пароль от 8 до 128 символов. Пример даты и времени рождения — `2000-09-10` и `14:30`. При указании времени нужна дата.

Вход, регистрация и обновление возвращают accessToken, expiresAt, user, refreshToken и refreshExpiresAt. JWT действует 10 минут, сессия до 14 дней. Обновляйте токены один раз за раз и заменяйте оба значения. Повторное предъявление использованного refresh-токена отзывает всю сессию и отключает её WebSocket. Локальная страница хранит токены только в памяти вкладки.

При первом запуске ChatLocal автоматически создаются необходимые схемы и таблицы PostgreSQL. Регистрация публикует UserRegisteredEvent через Outbox. Подписчикам следует обрабатывать повторы по UserId. Демо-вход без пароля доступен только на loopback в Development.

Вне локального режима укажите Auth:Enabled, ConnectionStrings:Auth, Auth__Jwt__SigningKey (от 32 байт) и примените скрипт вручную. В Development без настроенного ключа при перезапуске меняется ключ подписи JWT.
