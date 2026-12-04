using EnergyAccounting.Api.Contracts;
using EnergyAccounting.Api.Models;
using EnergyAccounting.Api.Rules;
using EnergyAccounting.Api.Storage;

namespace EnergyAccounting.Api.Services;

public class RecipeService
{
    public const int MaxNameLength = RecipeRules.MaxNameLength;
    public const int MaxUnitLength = RecipeRules.MaxUnitLength;
    public const int MaxIngredients = RecipeRules.MaxIngredients;
    public const decimal MaxQuantity = RecipeRules.MaxQuantity;

    private readonly IStorage _storage;

    public RecipeService(IStorage storage)
    {
        _storage = storage;
    }

    public RecipeResult Create(
        Guid userId,
        string? name,
        IReadOnlyList<IngredientRequest>? ingredients)
    {
        var nameCheck = RecipeRules.ValidateName(name, out var recipeName);

        if (!nameCheck.IsValid)
        {
            return Fail(nameCheck.Code!, nameCheck.Message!);
        }

        if (_storage.RecipeNameExists(userId, recipeName))
        {
            return Fail(
                "name_taken",
                "Рецепт із такою назвою вже є у вашому довіднику.");
        }

        var ingredientsCheck = RecipeRules.ValidateIngredients(
            ingredients, out var validated);

        if (!ingredientsCheck.IsValid)
        {
            return Fail(ingredientsCheck.Code!, ingredientsCheck.Message!);
        }

        var recipe = new Recipe
        {
            OwnerId = userId,
            Name = recipeName,
            Ingredients = validated
        };

        if (!_storage.TryAddRecipe(recipe))
        {
            return Fail(
                "name_taken",
                "Рецепт із такою назвою вже є у вашому довіднику.");
        }

        return new RecipeResult(
            true,
            null,
            "Рецепт успішно створено.",
            ToDto(recipe));
    }

    public IReadOnlyList<RecipeDto> GetAll(Guid userId)
    {
        return _storage.GetRecipes(userId)
            .Select(ToDto)
            .ToList();
    }

    // Редагування рецепта (S2, A2): ті самі правила, що й при створенні.
    // Порядок: рецепт існує і свій → назва → назва не зайнята
    // іншим рецептом → склад → збереження.
    public RecipeResult Update(
        Guid userId,
        Guid recipeId,
        string? name,
        IReadOnlyList<IngredientRequest>? ingredients)
    {
        if (_storage.FindOwnedRecipe(userId, recipeId) is null)
        {
            return Fail("recipe_not_found", "Рецепт не знайдено.");
        }

        var nameCheck = RecipeRules.ValidateName(name, out var recipeName);

        if (!nameCheck.IsValid)
        {
            return Fail(nameCheck.Code!, nameCheck.Message!);
        }

        if (_storage.RecipeNameExists(userId, recipeName, recipeId))
        {
            return Fail(
                "name_taken",
                "Рецепт із такою назвою вже є у вашому довіднику.");
        }

        var ingredientsCheck = RecipeRules.ValidateIngredients(
            ingredients, out var validated);

        if (!ingredientsCheck.IsValid)
        {
            return Fail(ingredientsCheck.Code!, ingredientsCheck.Message!);
        }

        if (!_storage.UpdateRecipe(userId, recipeId, recipeName, validated))
        {
            // Стан міг змінитися між перевірками, або збереження не вдалося.
            if (_storage.FindOwnedRecipe(userId, recipeId) is null)
            {
                return Fail("recipe_not_found", "Рецепт не знайдено.");
            }

            if (_storage.RecipeNameExists(userId, recipeName, recipeId))
            {
                return Fail(
                    "name_taken",
                    "Рецепт із такою назвою вже є у вашому довіднику.");
            }

            return Fail(
                "save_failed",
                "Не вдалося зберегти зміни. Рецепт не змінено.");
        }

        var updated = _storage.FindOwnedRecipe(userId, recipeId);

        return new RecipeResult(
            true,
            null,
            "Рецепт успішно оновлено.",
            updated is null ? null : ToDto(updated));
    }

    public RecipeResult Delete(Guid userId, Guid recipeId)
    {
        if (_storage.FindOwnedRecipe(userId, recipeId) is null)
        {
            return Fail("recipe_not_found", "Рецепт не знайдено.");
        }

        if (_storage.IsRecipeUsedInSchedule(recipeId))
        {
            return Fail(
                "recipe_in_use",
                "Рецепт використовується в розкладі");
        }

        if (!_storage.DeleteRecipe(userId, recipeId))
        {
            return _storage.FindOwnedRecipe(userId, recipeId) is null
                ? Fail("recipe_not_found", "Рецепт не знайдено.")
                : Fail("recipe_in_use", "Рецепт використовується в розкладі");
        }

        return new RecipeResult(true, null, "Рецепт видалено.", null);
    }

    public Recipe? FindOwned(Guid userId, Guid recipeId)
    {
        return _storage.FindOwnedRecipe(userId, recipeId);
    }

    private static RecipeDto ToDto(Recipe recipe)
    {
        return new RecipeDto(
            recipe.Id,
            recipe.Name,
            recipe.Ingredients
                .Select(i => new IngredientDto(i.Name, i.Quantity, i.Unit))
                .ToList());
    }

    private static RecipeResult Fail(string code, string message)
    {
        return new RecipeResult(false, code, message, null);
    }
}