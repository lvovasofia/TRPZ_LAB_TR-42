using EnergyAccounting.Api.Data;
using EnergyAccounting.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace EnergyAccounting.Api.Storage;


public class SqliteStorage(AppDbContext db) : IStorage
{

    public User? FindUserByEmail(string email)
    {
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


    public bool RecipeNameExists(Guid userId, string name)
    {
        return db.Recipes
            .AsNoTracking()
            .Where(recipe => recipe.OwnerId == userId)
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


    public IReadOnlyList<ScheduleEntry> GetScheduleEntries(Guid userId)
    {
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

        db.Recipes.Remove(recipe);
        return TrySave();
    }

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