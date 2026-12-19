# Media

Загрузка изображений и их раздача для анкет.

| HTTP | Описание |
| --- | --- |
| `POST /api/media/upload` | `Authorization: Bearer <accessToken>`, `multipart/form-data`, поле `file`. Возвращает `{ url, size, contentType }`. |
| `GET /images/{name}` | Публичная раздача загруженного файла. |

Поддерживаются JPEG, PNG, WebP и GIF (проверка по сигнатуре файла). По умолчанию размер файла до 5 МБ, файлы сохраняются в `media/` под `ContentRootPath`.

Настройки:

- `Media:Enabled` — включить модуль (по умолчанию `true`).
- `Media:StoragePath` — каталог хранения (по умолчанию `<ContentRootPath>/media`).
- `Media:MaxFileSizeBytes` — максимальный размер файла в байтах (по умолчанию 5 МБ).

Полученный `url` вида `/images/<имя>` можно указывать в `photos` и `avatarUrl` анкеты — `Profiles` уже принимает такие пути.
