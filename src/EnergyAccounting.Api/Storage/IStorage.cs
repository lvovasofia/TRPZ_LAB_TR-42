using EnergyAccounting.Api.Models;

namespace EnergyAccounting.Api.Storage;

public interface IStorage
{
    // Users
    User? FindUserByEmail(string email);
    bool UserExists(Guid userId);
    int UserCount { get; }
    bool TryAddUser(User user);

    // Recipes
    bool RecipeNameExists(Guid userId, string name);
    bool TryAddRecipe(Recipe recipe);
    IReadOnlyList<Recipe> GetRecipes(Guid userId);
    Recipe? FindOwnedRecipe(Guid userId, Guid recipeId);

    // Schedule
    IReadOnlyList<ScheduleEntry> GetScheduleEntries(Guid userId);

    bool TryAddScheduleEntry(
        Guid userId,
        DayOfWeek day,
        MealType meal,
        Guid recipeId,
        out ScheduleEntry? entry);

    bool RemoveScheduleEntry(Guid userId, DayOfWeek day, MealType meal);

    // Recipe deletion
    bool IsRecipeUsedInSchedule(Guid recipeId);
    bool DeleteRecipe(Guid userId, Guid recipeId);
}