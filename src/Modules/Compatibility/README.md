# Совместимость пары

Модуль считает символическую совместимость двух людей по датам рождения. Ничего не сохраняет в базе: пришёл запрос — вернули отчёт и забыли. Включён всегда, отдельных таблиц и миграций не требует.

## HTTP

`POST /api/compatibility/calculate`

```json
{
  "a": {
    "birth_date": "2002-11-25",
    "birth_time": "14:30",
    "time_accuracy": "exact",
    "tz": "Europe/Moscow",
    "place": { "name": "Москва", "lat": 55.7558, "lon": 37.6173 },
    "name": "Анна"
  },
  "b": {
    "birth_date": "1999-03-12",
    "name": "Иван"
  }
}
```

Обязательна только `birth_date` (`YYYY-MM-DD`, год 1900–2100). Если указано время или место — нужен `tz` (IANA). Без времени/места расчёт тоже работает, просто астроблоки получают меньший вес и в отчёте появляется предупреждение `input.incomplete`.

Пример без времени и места:

```json
{
  "a": { "birth_date": "2002-11-25" },
  "b": { "birth_date": "1999-03-12" }
}
```

Ответ — отчёт по контракту из ТЗ: `input_summary`, `result.overall`, `result.band`, `result.spheres`, карточки 9 модулей, `flags`, `highlights`, `asymmetry`, `disclaimer`. Ошибки валидации возвращаются как Problem 400 с текстом, где именно ошибка.

## WebSocket

Для авторизованных клиентов есть команда `compatibility.calculate` в общем шлюзе `/ws`:

```json
{"type":"compatibility.calculate","requestId":"c1","payload":{"a":{"birth_date":"2002-11-25"},"b":{"birth_date":"1999-03-12"}}}
```

Работает по тем же правилам, что и HTTP.

## Что внутри

- `Compatibility.Config.cs` — все веса, орбы, профили арканов, таблицы и лимиты из ТЗ.
- `Compatibility.Matrix.cs` — матрица судьбы и парная матрица.
- `Compatibility.Astro.cs` — эфемериды (упрощённые формулы), знаки, асцендент/MC, дома Плацидуса, аспекты.
- `Compatibility.Synastry.cs` — синастрия, оверлеи домов, композит и Дэвисон.
- `Compatibility.Pythagoras.cs`, `Compatibility.Chinese.cs`, `Compatibility.Numerology.cs`, `Compatibility.Tarot.cs`, `Compatibility.MoonDay.cs` — остальные модули.
- `Compatibility.Engine.cs` — сборка отчёта, веса, сферы, итог, флаги и асимметрия.

Тесты из раздела 10 ТЗ лежат в `tests/Compatibility.Tests`. Запуск: `dotnet test tests/Compatibility.Tests/Compatibility.Tests.csproj`.
