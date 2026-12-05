using EnergyAccounting.Api.Models;

namespace EnergyAccounting.Api.Storage;

public class InMemoryStorage : IStorage
{
    private readonly List<User> _users = new();
    private readonly List<Recipe> _recipes = new();
    private readonly Dictionary<Guid, WeeklySchedule> _schedules = new();

    private readonly object _lock = new();

    // Users

    public User? FindUserByEmail(string email)
    {
        lock (_lock)
        {
            return _users.FirstOrDefault(user =>
                string.Equals(user.Email, email,
                    StringComparison.OrdinalIgnoreCase));
        }
    }

    public bool UserExists(Guid userId)
    {
        lock (_lock)
        {
            return _users.Any(user => user.Id == userId);
        }
    }

    public int UserCount
    {
        get
        {
            lock (_lock)
            {
                return _users.Count;
            }
        }
    }

    public bool TryAddUser(User user)
    {
        lock (_lock)
        {
            if (FindUserByEmail(user.Email) != null)
            {
                return false;
            }

            _users.Add(user);
            return true;
        }
    }

    // Recipes

    public bool RecipeNameExists(Guid userId, string name)
    {
        lock (_lock)
        {
            return _recipes.Any(recipe =>
                recipe.OwnerId == userId &&
                string.Equals(recipe.Name, name,
                    StringComparison.OrdinalIgnoreCase));
        }
    }

    public bool RecipeNameExists(
        Guid userId, string name, Guid exceptRecipeId)
    {
        lock (_lock)
        {
            return _recipes.Any(recipe =>
                recipe.OwnerId == userId &&
                recipe.Id != exceptRecipeId &&
                string.Equals(recipe.Name, name,
                    StringComparison.OrdinalIgnoreCase));
        }
    }

    public bool TryAddRecipe(Recipe recipe)
    {
        lock (_lock)
        {
            if (RecipeNameExists(recipe.OwnerId, recipe.Name))
            {
                return false;
            }

            _recipes.Add(recipe);
            return true;
        }
    }

    public IReadOnlyList<Recipe> GetRecipes(Guid userId)
    {
        lock (_lock)
        {
            return _recipes
                .Where(recipe => recipe.OwnerId == userId)
                .ToList();
        }
    }

    public Recipe? FindOwnedRecipe(Guid userId, Guid recipeId)
    {
        lock (_lock)
        {
            return _recipes.FirstOrDefault(recipe =>
                recipe.Id == recipeId &&
                recipe.OwnerId == userId);
        }
    }

    // Schedule

    public IReadOnlyList<ScheduleEntry> GetScheduleEntries(Guid userId)
    {
        lock (_lock)
        {
            if (!_schedules.TryGetValue(userId, out var schedule))
            {
                return Array.Empty<ScheduleEntry>();
            }

            return schedule.Entries.ToList();
        }
    }

    public bool TryAddScheduleEntry(
        Guid userId,
        DayOfWeek day,
        MealType meal,
        Guid recipeId,
        out ScheduleEntry? entry)
    {
        lock (_lock)
        {
            entry = null;

            var recipe = FindOwnedRecipe(userId, recipeId);

            if (recipe is null)
            {
                return false;
            }

            if (!_schedules.TryGetValue(userId, out var schedule))
            {
                schedule = new WeeklySchedule
                {
                    UserId = userId
                };

                _schedules[userId] = schedule;
            }

            if (!schedule.IsSlotAvailable(day, meal))
            {
                return false;
            }

            schedule.AddEntry(day, meal, recipe);

            entry = schedule.Entries[^1];

            return true;
        }
    }

    public bool RemoveScheduleEntry(Guid userId, DayOfWeek day, MealType meal)
    {
        lock (_lock)
        {
            return _schedules.TryGetValue(userId, out var schedule)
                && schedule.RemoveEntry(day, meal);
        }
    }

    public bool ClearSchedule(Guid userId)
    {
        lock (_lock)
        {
            if (_schedules.TryGetValue(userId, out var schedule))
            {
                schedule.Clear();
            }

            return true;
        }
    }

    // Recipe editing

    public bool UpdateRecipe(
        Guid userId,
        Guid recipeId,
        string name,
        IReadOnlyList<Ingredient> ingredients)
    {
        lock (_lock)
        {
            var recipe = FindOwnedRecipe(userId, recipeId);

            if (recipe is null ||
                RecipeNameExists(userId, name, recipeId))
            {
                return false;
            }

            // Змінюємо той самий об'єкт: на нього посилається розклад.
            recipe.Update(name, ingredients);
            return true;
        }
    }

    // Recipe deletion

    public bool IsRecipeUsedInSchedule(Guid recipeId)
    {
        lock (_lock)
        {
            return _schedules.Values.Any(schedule =>
                schedule.Entries.Any(entry =>
                    entry.RecipeId == recipeId));
        }
    }

    public bool DeleteRecipe(Guid userId, Guid recipeId)
    {
        lock (_lock)
        {
            var recipe = FindOwnedRecipe(userId, recipeId);

            if (recipe is null)
            {
                return false;
            }

            if (IsRecipeUsedInSchedule(recipeId))
            {
                return false;
            }

            return _recipes.Remove(recipe);
        }
    }
}