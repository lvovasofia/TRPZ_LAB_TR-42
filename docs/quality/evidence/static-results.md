# Результати статичного аналізу (Q3, #82)

## Результат статичного аналізу

- **Початковий коміт:** `1434de1c9d5ae6a8a7be390b878fd716531ddab6` (`v2.1.0-rc.1`, гілка `main`)
- **Проєкт і початковий аналіз:** проєкт `energy-accounting` на локальному сервері SonarQube — http://localhost:9000/dashboard?id=energy-accounting (аналіз від 09.12.2026)
- **Версії сервера та сканера:** SonarQube Community Build 26.12.0.136340; SonarScanner for .NET 12.1.0; аналізатор C# (плагін `csharp`) 10.37.0.15768
- **Профіль правил і область аналізу:** профілі правил **Sonar way core** для C#, JavaScript і HTML, порогові критерії (quality gate) **Sonar way** (за замовчуванням); область — **Overall Code**, усе рішення `EnergyAccounting.sln` (3,2 тис. рядків коду). Імпорт покриття в SonarQube не налаштований, тому показник Coverage 0,0 % не означає, що тести не запускалися: `dotnet test` — 179 успішних, 0 невдалих.
- **Правило та повідомлення:** `csharpsquid:S2699` «Tests should include assertions» — повідомлення «Add at least one assertion to this test case.»; вплив: Maintainability, серйозність **Blocker**; атрибут коду Adaptability / Not tested — http://localhost:9000/project/issues?s=IMPACT_RANK&issueStatuses=OPEN%2CCONFIRMED&open=29964b04-a04b-41e2-b137-e589e9eed0df&id=energy-accounting
- **Розташування в коді:** `tests/EnergyAccounting.Tests/UnitTest1.cs`, рядок 6, метод `UnitTest1.Test1()`
- **Можлива проблема та її наслідок:** `Test1()` — порожній тест із шаблону проєкту xUnit, створеного на початку роботи (жовтень 2026). Він позначений `[Fact]`, але не містить ні дій, ні перевірок, тому завжди проходить і нічого не підтверджує. Умова виникнення — будь-який запуск тестів: тест виконується щоразу. Наслідок: він штучно збільшує кількість «успішних» тестів (зі 179 один нічого не перевіряє) і створює хибне відчуття, що код перевірено. Відмовою продукту це не загрожує, але знижує достовірність результатів тестування й заважає супроводженню.
- **Рішення та пов'язана задача:** повідомлення підтверджене, це **не хибне спрацювання**. Виправлення: видалити файл `UnitTest1.cs`. Додавати в нього перевірку немає сенсу, бо тест не пов'язаний з жодною вимогою; потрібну поведінку вже перевіряють інші 178 тестів. За правилами профілю якості проблема **не блокувальна** для кандидата: вона не спричиняє втрату даних, порушення авторизації чи непрацездатність основних функцій. Але виправлення просте, тож його виконуємо в цій роботі. Пріоритет — середній. Задача: Q6 #85 — https://github.com/lvovasofia/TRPZ_LAB_TR-42/issues/85
- **Коміт після зміни:** `dca3b9c61e43b883b6afdb6a156b14ef0e2be886` (гілка `fix/q6-remove-empty-test`, Q6 #85): видалено `tests/EnergyAccounting.Tests/UnitTest1.cs`. `dotnet test` — 178 успішних, 0 невдалих (на один менше, бо прибрано порожній тест)
- **Повторний аналіз:** 09.12.2026 12:29, та сама послідовність begin → build → test → end, той самий сервер, профіль правил (Sonar way core) і область аналізу (Overall Code) — http://localhost:9000/dashboard?id=energy-accounting; закрите повідомлення — http://localhost:9000/project/issues?id=energy-accounting&issueStatuses=FIXED&open=29964b04-a04b-41e2-b137-e589e9eed0df
- **Стан повідомлення та висновок:** повідомлення `csharpsquid:S2699` у `UnitTest1.cs` має статус **Fixed**; в історії повідомлення (Activity) записано: «Status changed to FIXED (was OPEN)», 09.12.2026 12:29. Кількість відкритих повідомлень зменшилась з 9 до 8; інші 8 повідомлень не змінилися, тобто зменшення пояснюється саме виправленням, а не зміною правил чи області аналізу. Регресійні тести зелені. **Критерій виконано.**

## Загальний результат початкового аналізу

| Показник | Значення |
|---|---|
| Quality Gate | Passed (усі умови виконано) |
| Повідомлення (Open, Confirmed) | 9: Reliability — 2, Maintainability — 7, Security — 0 |
| За серйозністю | Blocker — 1, Medium — 2, Info — 6 |
| Security Hotspots / Security issues | 0 |
| Дублювання | 2,4 % |

## Інші повідомлення (оцінка без виправлення в цій роботі)

| Повідомлення | Де | Оцінка |
|---|---|---|
| «Await RunAsync instead» (Reliability, Medium) | `src/EnergyAccounting.Api/Program.cs`, рядок 100 (`app.Run();`) | Останній рядок запуску сервера. Синхронний `app.Run()` блокує головний потік до зупинки застосунку, на роботу запитів це не впливає. Не виправляємо в цій роботі |
| «A form label must be associated with a control and have accessible text» (Reliability, Medium) | `src/EnergyAccounting.Api/wwwroot/recipes.html`, рядок 196 | Доступність форми рецепта: напис не пов'язаний із полем. На функції не впливає, але погіршує роботу з екранними читачами. Кандидат на окрему задачу |
| «Prefer 'static readonly' fields over constant array arguments…» (Maintainability, Info), 5 шт. | Міграція `20261130080706_InitialCreate.cs`, `RecipeEndpointsTests.cs`, `SqliteStorageTests.cs` | Згенерований код міграції й тести, де виклик виконується кілька разів. Вплив на продуктивність незначний. Не виправляємо |
| «Change type of field '_storage'… for improved performance» (Maintainability, Info) | `tests/EnergyAccounting.Tests/InMemoryStorageTests.cs`, рядок 9 | Тестовий код; тип інтерфейсу `IStorage` використано свідомо. Не виправляємо |