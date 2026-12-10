# Пакет випуску v2.1.0 (R2, #100)

## 1. Відомості про пакет

| Поле | Значення |
|---|---|
| Версія | 2.1.0 |
| Коміт | `177402a681e7ed3daa7efe8f9cc2d88562f58c24` (мітка `v2.1.0-rc.2`, кандидат, перевірений у ЛР9) |
| Архів | `mealplanner-2.1.0.zip` |
| Розмір | 39 832 551 байт |
| SHA-256 | `AFE5DD34B1CB4517834075C4158D33FAFF562B830D904A78C8747FFDB14C69F4` |
| Тип пакета | із залежністю від середовища виконання: на цільовому комп'ютері потрібен ASP.NET Core Runtime 9.0 |
| Зібрано | 10.12.2026, Марія (mirodmitry); Windows 11 Pro x64, .NET SDK 9.0.308 |

## 2. Вміст архіву

```text
mealplanner-2.1.0/
├── server/                          сервер EnergyAccounting.Api.dll і вебклієнт (wwwroot)
├── migrations/
│   ├── efbundle-win-x64.exe         створення й оновлення бази — Windows x64
│   └── efbundle-osx-x64             те саме — macOS на Intel
└── VERSION.txt                      версія, коміт, версія SDK
```

* Клієнтом продукту є вебсторінки з `wwwroot`, які віддає сам сервер. Тому файли клієнта лежать у каталозі `server/`. Проєкт `EnergyAccounting.Client` — шаблонна заготовка, у пакет він не входить.
* Сервер не застосовує міграції під час запуску. Тому в пакет додано програму міграцій EF Core (`efbundle`): вона створює таблиці в новій базі. Шлях до бази вона, як і сервер, бере зі змінної `MEALPLANNER_DB`.

## 3. Як зібрано

Збирання виконано з окремої чистої копії перевіреного коміту, без незбережених змін:

```powershell
git worktree add C:\Users\user03\release\src-2.1.0 v2.1.0-rc.2
cd C:\Users\user03\release\src-2.1.0
dotnet tool restore
$sha = git rev-parse HEAD
$pkg = "C:\Users\user03\release\mealplanner-2.1.0"

dotnet publish src\EnergyAccounting.Api --configuration Release --output "$pkg\server" -p:Version=2.1.0 -p:SourceRevisionId=$sha
dotnet ef migrations bundle --project src\EnergyAccounting.Api --configuration Release --target-runtime win-x64 --output "$pkg\migrations\efbundle-win-x64.exe" --force
dotnet ef migrations bundle --project src\EnergyAccounting.Api --configuration Release --target-runtime osx-x64 --output "$pkg\migrations\efbundle-osx-x64" --force
"version: 2.1.0`r`ncommit: $sha`r`nbuilt with: .NET SDK $(dotnet --version)" | Set-Content "$pkg\VERSION.txt" -Encoding ASCII

cd C:\Users\user03\release
tar -a -cf mealplanner-2.1.0.zip mealplanner-2.1.0
Get-FileHash .\mealplanner-2.1.0.zip -Algorithm SHA256
```

Примітки:

* `-p:Version` і `-p:SourceRevisionId` записують версію й коміт у властивості `EnergyAccounting.Api.dll`.
* Для `efbundle` потрібен саме `--target-runtime`. Спроба з `--runtime osx-x64` завершилася помилкою `Unable to create a 'DbContext'`. Цей ключ збирає під macOS і сам проєкт, а на Windows не вдається завантажити бібліотеку SQLite для macOS.
* Архів сформовано через `tar`, а не через `Compress-Archive`. У Windows PowerShell 5.1 `Compress-Archive` записує шляхи з `\`, і на macOS такий архів розпаковується некоректно.

## 4. Перевірка архіву

Архів розпаковано в окремий каталог, без доступу до вихідного проєкту. Тестова база — в окремому каталозі:

```powershell
tar -xf mealplanner-2.1.0.zip -C C:\Users\user03\release\check-2.1.0
$env:MEALPLANNER_DB = "C:\Users\user03\release\data-check\mealplanner.db"
$env:ASPNETCORE_URLS = "http://localhost:5208"
cd C:\Users\user03\release\check-2.1.0\mealplanner-2.1.0
.\migrations\efbundle-win-x64.exe
cd server
dotnet EnergyAccounting.Api.dll
```

| Перевірка | Результат |
|---|---|
| Створення бази | `Applying migration '20261130080706_InitialCreate'. Done.` |
| Запуск сервера | `Now listening on: http://localhost:5208`, `Hosting environment: Production` |
| Клієнт | сторінка відкривається в браузері, реєстрація й вхід виконуються |

Ця перевірка лише підтверджує, що архів повний. Повне розгортання за інструкцією на іншому комп'ютері (зокрема `efbundle-osx-x64` на macOS) виконує Софія в R5.

## 5. Попередній пакет v2.0.0 (для R6)

| Поле | Значення |
|---|---|
| Версія | 2.0.0 |
| Коміт | `094a4eab93fea556f44fa0db5267edf8c0a1f86c` (мітка `v2.0.0`) |
| Архів | `mealplanner-2.0.0.zip` |
| Розмір | 28 703 798 байт |
| SHA-256 | `46349DEC8AA17AB4AD9C761EC06A3A088B27E30B54950B4670E42E31E698E05A` |
| Вміст | `server/`, `migrations/efbundle-win-x64.exe`, `VERSION.txt` |

Зібрано тими самими командами з мітки `v2.0.0` з параметром `-p:Version=2.0.0`.

Обидві версії містять ту саму єдину міграцію `20261130080706_InitialCreate`. У коді сервера між v2.0.0 і v2.1.0 змінено лише `Services/AuthService.cs` (перевірка домену електронної пошти). Тому схема бази в обох версіях однакова. Сумісність підтверджується перевіркою відкату в R6.

## 6. Зберігання архівів

* Архіви в Git не додаються.
* `mealplanner-2.1.0.zip` передається Софії для R5 і додається до GitHub Release `v2.1.0` (R8).
* `mealplanner-2.0.0.zip` використовується для перевірки відкату (R6).
* Під тим самим номером версії вміст архіву не змінюється. Якщо пакет доведеться перезібрати, контрольна сума обчислюється заново, а цей файл оновлюється.
