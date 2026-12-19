# Анкеты

В ChatLocal модуль включён вместе с Matching. В других окружениях включите Auth:Enabled, Chat:Enabled и Social:Enabled с одинаковыми строками подключения Auth и Chat. После схем identity и chat примените Profiles/Database/001_Initial.sql и Matching/Database/001_Initial.sql. Локально это делает API.

Команды идут через [WebSocket](../Chat/README.md). Идентификатор владельца берётся из сеанса. Анкета создаётся по UserRegisteredEvent. Повторная доставка и первый вход сохраняют правки владельца.

| type | payload |
| --- | --- |
| profiles.me | {} |
| profiles.get | peerId |
| profiles.update | Поля для частичного обновления |

## От регистрации до публикации

После [регистрации](../Auth/README.md) откройте /ws и вызовите `profiles.me`. Владелец получает `card`, `visible`, `onboardingCompleted`, `missingFields` и приватные данные рождения. В публичной карточке доступен возраст. Почта и дата рождения в неё не входят.

Новая анкета скрыта. Сохраняйте черновик через `profiles.update` с `visible: false`. После повторного входа вызовите `profiles.me` и продолжите с полей из `missingFields`. Сервер сам вычисляет `onboardingCompleted`.

Для публикации нужны имя, пол, город проживания, описание, хотя бы один интерес, цель знакомства и фотография (photos или avatarUrl). Загрузите файл через [Media](../Media/README.md) и передайте полученный URL. Поддерживаются до шести разных ссылок в photos, локальные пути /images/ и HTTPS.

```json
{"type":"profiles.update","requestId":"p1","payload":{"displayName":"Анна","gender":"Женщина","city":"Казань","bio":"Люблю горы","interests":["походы"],"goals":["дружба"],"photos":["/images/example.png"],"visible":true}}
```

Публикация неполной анкеты вернёт ошибку 400 без сохранения. Чтобы скрыть анкету, передайте `{"visible":false}`. Если убрать обязательное поле без явного запроса публикации, анкета станет черновиком. Скрытие сохраняет действующие мэтчи и переписку.

Для Shared перед запуском примените по порядку [SQL Auth](../Auth/Database/001_InitialAuth.sql) и [SQL Profiles](Database/001_Initial.sql). В ChatLocal схемы обновляются автоматически.
