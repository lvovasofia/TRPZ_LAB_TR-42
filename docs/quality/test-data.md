# Тестові дані для вимірювання швидкодії (Q4, #83)

## Призначення

Дані для нефункціональної перевірки Q5 (#84): вимірювання часу відповіді `GET /api/recipes` за умов, записаних у профілі якості (`docs/quality/profile.md`): 1000 рецептів тестового користувача, окрема SQLite-база.

## Окрема тестова база

- Файл бази: `%TEMP%\mealplanner-perf.db`. Шлях задається змінною середовища `MEALPLANNER_DB`, тож робоча база (`%LOCALAPPDATA%\MealPlanner\mealplanner.db`) не змінюється.
- Схема: міграція `20261130080706_InitialCreate`, застосована командою `dotnet ef database update`.
- Код операції `GET /api/recipes` з `v2.1.0-rc.1` не змінювався. Після rc.1 у `main` змінювалися лише документи й тести: видалено порожній `UnitTest1`.

## Склад даних

| Параметр | Значення |
|---|---|
| Тестовий користувач | `perf-user@example.com`, пароль `PerfTest123` (лише для тестової бази) |
| Кількість рецептів | 1000: `Perf recipe 0001` … `Perf recipe 1000` |
| Інгредієнти в кожному рецепті | 3: `flour` 0.5 kg, `milk` 250 ml, `eggs` 2 pcs |
| Розклад | порожній (на операцію `GET /api/recipes` не впливає) |
| Інші користувачі | немає |

Дані створюються **через публічний API** (`POST /api/auth/register`, `POST /api/auth/login`, `POST /api/recipes`), а не прямим записом у базу. Тому вони проходять ті самі правила перевірки, що й дані з клієнта.

## Як відтворити

З кореня репозиторію, у Windows PowerShell.

**Термінал 1** — сервер з окремою базою:

```
$env:MEALPLANNER_DB="$env:TEMP\mealplanner-perf.db"
dotnet ef database update --project src/EnergyAccounting.Api
dotnet run --project src/EnergyAccounting.Api -c Release
```

Сервер слухає `http://localhost:5208`. Середовище — `Development`: його задає профіль `http` у `launchSettings.json`, а збірка — `Release`.

**Термінал 2** — наповнення:

```
powershell -ExecutionPolicy Bypass -File docs\quality\scripts\seed-perf-data.ps1
```

Параметри за замовчуванням: `-BaseUrl http://localhost:5208 -Email perf-user@example.com -Password PerfTest123 -Count 1000`.

Скрипт можна запускати повторно: він створює лише відсутні рецепти (за назвою). Наприкінці скрипт перевіряє результат через ту саму операцію, яку вимірюватимемо, і завершується помилкою, якщо рецептів не рівно `Count`.

## Результат перевірки

```
Recipes after (GET /api/recipes): 1000
OK: test user perf-user@example.com has 1000 recipes
```

09.12.2026: `GET /api/recipes` для `perf-user@example.com` повертає 1000 рецептів. Дані готові для Q5.
