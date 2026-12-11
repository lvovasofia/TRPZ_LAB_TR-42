# Діаграма розгортання випуску v2.1.0

Діаграма показує, де працюють частини продукту після розгортання пакета `mealplanner-2.1.0.zip`: клієнт, сервер і база даних розміщені на одному комп'ютері, клієнт звертається до сервера через HTTP, а сервер працює з файлом бази SQLite в окремому каталозі.

Модель: [`model/deployment.puml`](../../model/deployment.puml) (PlantUML).

![Діаграма розгортання v2.1.0](../images/deployment.png)

## Елементи діаграми

| Елемент | Тип | Що це в пакеті | Налаштування |
|---|---|---|---|
| Комп'ютер користувача | вузол «device» | Windows 10/11 (64-біт) або macOS на Intel | — |
| ASP.NET Core Runtime 9.0 (Kestrel) | вузол «executionEnvironment» | середовище виконання, встановлюється окремо (пакет залежить від нього) | — |
| `EnergyAccounting.Api.dll` + `wwwroot` | артефакт | каталог `mealplanner-2.1.0/server` | запускається з цього каталогу: `dotnet EnergyAccounting.Api.dll` |
| Браузер | вузол «executionEnvironment» | будь-який сучасний браузер | — |
| Вебклієнт | артефакт | сторінки `login.html`, `recipes.html`, `schedule.html`, `shopping.html` і `js/api.js` з `wwwroot`; браузер отримує їх від сервера | — |
| `mealplanner.db` | артефакт | файл бази SQLite в окремому каталозі даних, не в каталозі програми | шлях — змінна `MEALPLANNER_DB` |
| `efbundle` | артефакт | `mealplanner-2.1.0/migrations/efbundle-win-x64.exe` або `efbundle-osx-x64` | той самий `MEALPLANNER_DB`; запускається один раз, щоб створити таблиці |
| Канал HTTP | канал зв'язку | браузер ↔ сервер, `http://localhost:5208` | змінна `ASPNETCORE_URLS` |

## Звірка з інструкцією запуску

Адреса сервера (`http://localhost:5208`, `ASPNETCORE_URLS`), шлях до бази (`MEALPLANNER_DB`, окремий каталог даних) і каталог запуску сервера (`server`) збігаються з розділом «Запуск із пакета випуску v2.1.0» у [`README.md`](../../README.md) і з перевіркою пакета в [`docs/release/package.md`](../release/package.md).

Каталог даних відокремлено від каталогу програми, щоб пакет можна було замінити (оновити або відкотити до v2.0.0), не видаляючи базу.
