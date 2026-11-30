
using EnergyAccounting.Api.Models;
using EnergyAccounting.Api.Storage;

namespace EnergyAccounting.Tests;

public class InMemoryStorageTests
{
    private readonly IStorage _storage = new InMemoryStorage();
    private readonly Guid _userId = Guid.NewGuid();

    private Recipe CreateRecipe()
    {
        var recipe = new Recipe
        {
            OwnerId = _userId,
            Name = "Налисники",
            Ingredients = new List<Ingredient>
            {
                new Ingredient
                {
                    Name = "Борошно",
                    Quantity = 0.5m,
                    Unit = "кг"
                }
            }
        };

        _storage.TryAddRecipe(recipe);

        return recipe;
    }

    [Fact]
    public void IsRecipeUsedInSchedule_ReturnsCorrectResult()
    {
        var recipe = CreateRecipe();

        Assert.False(_storage.IsRecipeUsedInSchedule(recipe.Id));

        _storage.TryAddScheduleEntry(
            _userId, DayOfWeek.Monday,
            MealType.Breakfast, recipe.Id, out _);

        Assert.True(_storage.IsRecipeUsedInSchedule(recipe.Id));
    }

    [Fact]
    public void DeleteRecipe_UnusedRecipe_IsDeleted()
    {
        var recipe = CreateRecipe();

        Assert.True(_storage.DeleteRecipe(_userId, recipe.Id));
        Assert.Empty(_storage.GetRecipes(_userId));
    }

    [Fact]
    public void DeleteRecipe_UsedRecipe_IsRejected()
    {
        var recipe = CreateRecipe();

        _storage.TryAddScheduleEntry(
            _userId, DayOfWeek.Monday,
            MealType.Breakfast, recipe.Id, out _);

        Assert.False(_storage.DeleteRecipe(_userId, recipe.Id));
        Assert.NotNull(_storage.FindOwnedRecipe(_userId, recipe.Id));
    }
}
