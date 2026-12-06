# Діаграма класів фактичної реалізації

Діаграма показує класи й залежності, яких торкнувся спринт S3:

- **клієнт** — після рефакторингу S3-2 (#49, PR #57) сторінки не викликають `fetch` самі, а звертаються до Фасаду `ApiClient` (`wwwroot/js/api.js`);
- **сервер** — операція очищення розкладу S3-3 (#50, PR #54): `DELETE /api/schedule` → `ScheduleService.Clear` → `IStorage.ClearSchedule`.

## Клієнт: сторінки й Фасад `ApiClient`

```mermaid
classDiagram
    direction LR

    class LoginPage["login.html"] {
        <<page>>
        +setMode(newMode)
        +on submit()
    }

    class RecipesPage["recipes.html"] {
        <<page>>
        +loadRecipes()
        +deleteRecipe(recipe, button)
        +on submit()
    }

    class SchedulePage["schedule.html"] {
        <<page>>
        +loadRecipes()
        +loadSchedule()
        +removeEntry(entry, dayLabel, mealLabel, button)
        +on submit()
    }

    class ShoppingPage["shopping.html"] {
        <<page>>
        +on click()
    }

    class ApiClient {
        <<facade>>
        +login(email, password)$
        +register(email, password)$
        +getRecipes()$
        +createRecipe(payload)$
        +updateRecipe(id, payload)$
        +deleteRecipe(id)$
        +getSchedule()$
        +addScheduleEntry(day, meal, recipeId)$
        +deleteScheduleEntry(day, meal)$
        +getShoppingList()$
        +clearSchedule()$
        -authRequest(mode, email, password)$
        -saveRecipe(url, method, payload)$
    }

    class fetch {
        <<browser API>>
    }

    LoginPage ..> ApiClient : login / register
    RecipesPage ..> ApiClient : get / create / update / deleteRecipe
    SchedulePage ..> ApiClient : getRecipes, getSchedule, add / deleteScheduleEntry, clearSchedule
    ShoppingPage ..> ApiClient : getShoppingList
    ApiClient ..> fetch : надсилає HTTP-запити
```

`on submit()` / `on click()` — анонімні обробники форми чи кнопки сторінки.

До рефакторингу кожна сторінка мала власні виклики `fetch` (9 викликів у 4 файлах) і залежала від `fetch` напряму. Тепер напряму від `fetch` залежить лише `ApiClient`: він знає адреси, методи, заголовки, `credentials` і формат тіла запиту, а сторінки відповідають за показ результату.

## Сервер: розклад і очищення

```mermaid
classDiagram
    direction LR

    class ScheduleEndpoints {
        <<static>>
        +MapScheduleEndpoints(app)$
    }

    class ScheduleService {
        +Add(userId, dayText, mealText, recipeId) ScheduleResult
        +Remove(userId, dayText, mealText) ScheduleResult
        +Clear(userId) ScheduleResult
        +GetForUser(userId) IReadOnlyList~ScheduleEntryDto~
        +GetIngredients(userId) IReadOnlyCollection~ShoppingIngredient~
    }

    class IShoppingIngredientSource {
        <<interface>>
        +GetIngredients(userId)
    }

    class IStorage {
        <<interface>>
        +GetScheduleEntries(userId)
        +TryAddScheduleEntry(userId, day, meal, recipeId, out entry) bool
        +RemoveScheduleEntry(userId, day, meal) bool
        +ClearSchedule(userId) bool
    }

    class InMemoryStorage
    class SqliteStorage

    class WeeklySchedule {
        +IsSlotAvailable(day, meal) bool
        +AddEntry(day, meal, recipe)
        +RemoveEntry(day, meal) bool
        +Clear()
    }

    class AppDbContext

    ScheduleEndpoints ..> ScheduleService : POST, GET, DELETE /api/schedule
    ScheduleService ..|> IShoppingIngredientSource
    ScheduleService ..> IStorage : через конструктор
    InMemoryStorage ..|> IStorage
    SqliteStorage ..|> IStorage
    InMemoryStorage ..> WeeklySchedule : Clear()
    SqliteStorage ..> AppDbContext : видалення записів + один SaveChanges
```