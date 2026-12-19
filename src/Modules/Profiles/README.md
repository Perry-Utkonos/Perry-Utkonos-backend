# Анкеты

В ChatLocal модуль включён вместе с Matching. В других окружениях включите Auth:Enabled, Chat:Enabled и Social:Enabled с одинаковыми строками подключения Auth и Chat. После схем identity и chat примените Profiles/Database/001_Initial.sql и Matching/Database/001_Initial.sql. Локально это делает API.

Команды идут через [WebSocket](../Chat/README.md). Идентификатор владельца берётся из сеанса. Анкета создаётся по UserRegisteredEvent. Повторная доставка и первый вход сохраняют правки владельца.

| type | payload |
| --- | --- |
| profiles.me | {} |
| profiles.get | peerId |
| profiles.update | Поля для частичного обновления, включая birthDate, birthTime и birthCity |

Владелец получает card, visible и приватные birthDate, birthTime, birthCity. В карточке доступны id, username, displayName, age, city, bio, interests, goals, sign, gender, avatarUrl и photos. Включённая видимость разрешает показ в ленте. Скрытие не разрывает действующие мэтчи.

Пример обновления

```json
{"type":"profiles.update","requestId":"p1","payload":{"displayName":"Анна","city":"Казань","bio":"Люблю горы","interests":["походы"],"photos":[],"visible":true}}
```

До шести ссылок на фотографии по HTTPS или путям /images/. Файловое хранилище не входит в модуль. Город в анкете указывается вручную, координаты не собираются. При указанной дате рождения лента и просмотр анкет других участников открываются с 18 лет. Без даты рождения возраст не проверяется.
