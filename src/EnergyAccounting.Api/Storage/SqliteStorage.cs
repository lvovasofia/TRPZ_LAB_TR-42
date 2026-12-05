using EnergyAccounting.Api.Data;
using EnergyAccounting.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace EnergyAccounting.Api.Storage;

// T4 (#20): реалізація контракту IStorage для бази SQLite.
// Контекст AppDbContext надходить через конструктор (DI), реєстрація Scoped:
// на кожен HTTP-запит — свій контекст. Читання — AsNoTracking(),
// зміни записуються в базу лише викликом SaveChanges().
public class SqliteStorage(AppDbContext db) : IStorage
{
    // ---------- Користувачі ----------

    public User? FindUserByEmail(string email)
    {
        // NOCASE: пошта порівнюється без урахування регістру, як у v1.0.
        return db.Users
            .AsNoTracking()
            .FirstOrDefault(user =>
                EF.Functions.Collate(user.Email, "NOCASE") == email);
    }

    public bool UserExists(Guid userId)
    {
        return db.Users.Any(user => user.Id == userId);
    }

    public int UserCount => db.Users.Count();

    public bool TryAddUser(User user)
    {
        if (FindUserByEmail(user.Email) != null)
        {
            return false;
        }

        db.Users.Add(user);
        return TrySave();
    }

    // ---------- Рецепти ----------

    public bool RecipeNameExists(Guid userId, string name)
    {
        // SQLite не зводить кирилицю до одного регістру (lower('Б') = 'Б'),
        // тому назви рецептів користувача порівнюються вже в C#:
        // «Борщ» і «борщ» мають вважатися однаковими, як у v1.0.
        return db.Recipes
            .AsNoTracking()
            .Where(recipe => recipe.OwnerId == userId)
            .Select(recipe => recipe.Name)
            .AsEnumerable()
            .Any(existing => string.Equals(
                existing, name, StringComparison.OrdinalIgnoreCase));
    }

    public bool RecipeNameExists(
        Guid userId, string name, Guid exceptRecipeId)
    {
        // Порівняння в C#, як і в RecipeNameExists вище (кирилиця).
        return db.Recipes
            .AsNoTracking()
            .Where(recipe =>
                recipe.OwnerId == userId && recipe.Id != exceptRecipeId)
            .Select(recipe => recipe.Name)
            .AsEnumerable()
            .Any(existing => string.Equals(
                existing, name, StringComparison.OrdinalIgnoreCase));
    }

    public bool TryAddRecipe(Recipe recipe)
    {
        if (RecipeNameExists(recipe.OwnerId, recipe.Name))
        {
            return false;
        }

        // Add позначає рецепт і його інгредієнти як нові (Added);
        // INSERT виконується лише в SaveChanges.
        db.Recipes.Add(recipe);
        return TrySave();
    }

    public IReadOnlyList<Recipe> GetRecipes(Guid userId)
    {
        return db.Recipes
            .AsNoTracking()
            .Include(recipe => recipe.Ingredients.OrderBy(i => i.Id))
            .Where(recipe => recipe.OwnerId == userId)
            .OrderBy(recipe => recipe.Name)
            .ToList();
    }

    public Recipe? FindOwnedRecipe(Guid userId, Guid recipeId)
    {
        return db.Recipes
            .AsNoTracking()
            .Include(recipe => recipe.Ingredients.OrderBy(i => i.Id))
            .FirstOrDefault(recipe =>
                recipe.Id == recipeId && recipe.OwnerId == userId);
    }

    // ---------- Розклад ----------

    public IReadOnlyList<ScheduleEntry> GetScheduleEntries(Guid userId)
    {
        // Разом із рецептом та інгредієнтами — вони потрібні
        // для відображення розкладу і для списку покупок.
        return db.ScheduleEntries
            .AsNoTracking()
            .Include(entry => entry.Recipe)
                .ThenInclude(recipe => recipe.Ingredients)
            .Where(entry => entry.UserId == userId)
            .ToList();
    }

    public bool TryAddScheduleEntry(
        Guid userId,
        DayOfWeek day,
        MealType meal,
        Guid recipeId,
        out ScheduleEntry? entry)
    {
        entry = null;

        // Рецепт читаємо з відстеженням: тоді під час Add контекст
        // не вважатиме його новим і не спробує вставити повторно.
        var recipe = db.Recipes
            .Include(r => r.Ingredients)
            .FirstOrDefault(r => r.Id == recipeId && r.OwnerId == userId);

        if (recipe is null)
        {
            return false;
        }

        var slotTaken = db.ScheduleEntries.Any(e =>
            e.UserId == userId && e.Day == day && e.Meal == meal);

        if (slotTaken)
        {
            return false;
        }

        var newEntry = new ScheduleEntry
        {
            UserId = userId,
            Day = day,
            Meal = meal,
            RecipeId = recipe.Id,
            Recipe = recipe
        };

        db.ScheduleEntries.Add(newEntry);

        if (!TrySave())
        {
            return false;
        }

        entry = newEntry;
        return true;
    }

    public bool RemoveScheduleEntry(Guid userId, DayOfWeek day, MealType meal)
    {
        var entry = db.ScheduleEntries.FirstOrDefault(e =>
            e.UserId == userId && e.Day == day && e.Meal == meal);

        if (entry is null)
        {
            return false;
        }

        db.ScheduleEntries.Remove(entry);
        return TrySave();
    }

    // ---------- Очищення розкладу (S3) ----------

    public bool ClearSchedule(Guid userId)
    {
        var entries = db.ScheduleEntries
            .Where(e => e.UserId == userId)
            .ToList();

        if (entries.Count == 0)
        {
            return true;
        }

        // Усі записи видаляються одним SaveChanges: або весь розклад
        // очищено, або (при відмові бази) жоден запис не зник.
        db.ScheduleEntries.RemoveRange(entries);
        return TrySave();
    }

    // ---------- Редагування рецепта (S2, A2) ----------

    public bool UpdateRecipe(
        Guid userId,
        Guid recipeId,
        string name,
        IReadOnlyList<Ingredient> ingredients)
    {
        // Рецепт читаємо з відстеженням і разом зі складом: Update змінює
        // назву, видаляє старі інгредієнти й додає нові. Усе це
        // записується одним SaveChanges, тобто в одній транзакції:
        // або зберігається все, або нічого.
        var recipe = db.Recipes
            .Include(r => r.Ingredients)
            .FirstOrDefault(r => r.Id == recipeId && r.OwnerId == userId);

        if (recipe is null || RecipeNameExists(userId, name, recipeId))
        {
            return false;
        }

        recipe.Update(name, ingredients);
        return TrySave();
    }

    // ---------- Видалення рецепта (історія #15) ----------

    public bool IsRecipeUsedInSchedule(Guid recipeId)
    {
        return db.ScheduleEntries.Any(entry => entry.RecipeId == recipeId);
    }

    public bool DeleteRecipe(Guid userId, Guid recipeId)
    {
        var recipe = db.Recipes
            .Include(r => r.Ingredients)
            .FirstOrDefault(r => r.Id == recipeId && r.OwnerId == userId);

        if (recipe is null || IsRecipeUsedInSchedule(recipeId))
        {
            return false;
        }

        // Remove позначає рецепт як Deleted; інгредієнти видаляються
        // разом із ним (CASCADE). DELETE виконується в SaveChanges.
        db.Recipes.Remove(recipe);
        return TrySave();
    }

    // ---------- Збереження ----------

    // Унікальні індекси (Users.Email; Recipes (OwnerId, Name);
    // ScheduleEntries (UserId, Day, Meal)) та RESTRICT захищають дані,
    // якщо два запити пройшли перевірку одночасно. Тоді база відхиляє
    // зміну, а сховище повертає false, як і для звичайної відмови.
    private bool TrySave()
    {
        try
        {
            db.SaveChanges();
            return true;
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            return false;
        }
    }
}