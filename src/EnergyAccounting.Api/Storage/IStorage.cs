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

    // Те саме, але рецепт exceptRecipeId не враховується
    // (редагування: власна назва не вважається зайнятою).
    bool RecipeNameExists(Guid userId, string name, Guid exceptRecipeId);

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

    // Очищення розкладу (S3): усі записи користувача за одне збереження.
    // true — розклад порожній (також коли він був порожнім із самого початку),
    // false — збереження не вдалося, розклад не змінено.
    bool ClearSchedule(Guid userId);

    // Recipe editing: нова назва й повна заміна складу за одне збереження.
    // false — рецепта немає, він чужий, назва зайнята або збереження не вдалося.
    bool UpdateRecipe(
        Guid userId,
        Guid recipeId,
        string name,
        IReadOnlyList<Ingredient> ingredients);

    // Recipe deletion
    bool IsRecipeUsedInSchedule(Guid recipeId);
    bool DeleteRecipe(Guid userId, Guid recipeId);
}