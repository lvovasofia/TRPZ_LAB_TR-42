# Діаграма компонентів: перегляд довідника рецептів (GET /api/recipes)

Операцію `GET /api/recipes` вимірюємо в ЛР9 (Q1, Q5). Діаграма показує, які частини продукту беруть участь у її виконанні, тобто що саме охоплює виміряний час відповіді.

Модель: [`model/component-recipes.puml`](../../model/component-recipes.puml) (PlantUML).

![Діаграма компонентів GET /api/recipes](../images/component-recipes.png)

## Звірка з кодом

| Компонент на діаграмі | Файл у коді | Зв'язок, підтверджений кодом |
|---|---|---|
| recipes.html | `wwwroot/recipes.html` | підключає `js/api.js`, викликає `ApiClient.getRecipes()` |
| ApiClient | `wwwroot/js/api.js` | `getRecipes()` → `fetch("/api/recipes", { method: "GET", credentials: "same-origin" })` |
| Cookie-автентифікація | `Program.cs` (`OnValidatePrincipal`) | для кожного запиту з cookie викликає `AuthService.UserExists(id)` |
| RecipeEndpoints | `Endpoints/RecipeEndpoints.cs` | надає `GET /api/recipes` (`RequireAuthorization`), викликає `RecipeService.GetAll(userId)` |
| RecipeService | `Services/RecipeService.cs` | `GetAll` → `IStorage.GetRecipes(userId)` |
| IStorage / SqliteStorage | `Storage/IStorage.cs`, `Storage/SqliteStorage.cs` | `Program.cs`: `AddScoped<IStorage, SqliteStorage>()` |
| AppDbContext | `Data/AppDbContext.cs` | `AddDbContext<AppDbContext>` (EF Core, SQLite) |
| SQLite mealplanner.db | файл бази (`MEALPLANNER_DB`) | шлях задає змінна середовища; для вимірювання — окрема тестова база |

Наданий інтерфейс позначено кружечком (`GET /api/recipes` у RecipeEndpoints, `IStorage` у SqliteStorage), залежності — пунктирними стрілками від компонента, що використовує, до того, від якого він залежить.

Для вимірювання це означає: час відповіді в JMeter включає перевірку cookie (запит до таблиці `Users`), читання рецептів з інгредієнтами з SQLite і серіалізацію JSON. Час роботи сторінки `recipes.html` у браузері вимірювання не охоплює, бо JMeter звертається до сервера напряму.
