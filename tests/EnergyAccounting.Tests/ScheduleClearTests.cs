using EnergyAccounting.Api.Contracts;
using EnergyAccounting.Api.Services;
using EnergyAccounting.Api.Storage;

namespace EnergyAccounting.Tests;

public class ScheduleClearTests
{
    private static readonly Guid UserA = Guid.NewGuid();
    private static readonly Guid UserB = Guid.NewGuid();

    private static Guid CreateRecipe(
        RecipeService recipes, Guid userId, string name, string ingredient)
    {
        var result = recipes.Create(userId, name, new List<IngredientRequest>
        {
            new IngredientRequest(ingredient, 1m, "шт")
        });

        Assert.True(result.Success);
        return result.Recipe!.Id;
    }

    [Fact]
    public void Clear_FilledSchedule_RemovesAllEntries()
    {
        var storage = new InMemoryStorage();
        var recipes = new RecipeService(storage);
        var schedule = new ScheduleService(storage);
        var omelette = CreateRecipe(recipes, UserA, "Омлет", "Яйця");
        schedule.Add(UserA, "Monday", "Breakfast", omelette);
        schedule.Add(UserA, "Monday", "Dinner", omelette);
        schedule.Add(UserA, "Friday", "Lunch", omelette);

        var result = schedule.Clear(UserA);

        Assert.True(result.Success);
        Assert.Null(result.Code);
        Assert.Equal("Розклад очищено.", result.Message);
        Assert.Empty(schedule.GetForUser(UserA));
    }

    [Fact]
    public void Clear_EmptySchedule_Succeeds()
    {
        var storage = new InMemoryStorage();
        var schedule = new ScheduleService(storage);

        var result = schedule.Clear(UserA);

        Assert.True(result.Success);
        Assert.Empty(schedule.GetForUser(UserA));
    }

    [Fact]
    public void Clear_OtherUsersSchedule_IsNotTouched()
    {
        var storage = new InMemoryStorage();
        var recipes = new RecipeService(storage);
        var schedule = new ScheduleService(storage);
        var recipeOfA = CreateRecipe(recipes, UserA, "Омлет", "Яйця");
        var recipeOfB = CreateRecipe(recipes, UserB, "Салат", "Огірок");
        schedule.Add(UserA, "Monday", "Breakfast", recipeOfA);
        schedule.Add(UserB, "Monday", "Breakfast", recipeOfB);

        schedule.Clear(UserA);

        Assert.Empty(schedule.GetForUser(UserA));
        var left = Assert.Single(schedule.GetForUser(UserB));
        Assert.Equal("Салат", left.RecipeName);
    }

    [Fact]
    public void Clear_RecipesStayInCatalog()
    {
        var storage = new InMemoryStorage();
        var recipes = new RecipeService(storage);
        var schedule = new ScheduleService(storage);
        var omelette = CreateRecipe(recipes, UserA, "Омлет", "Яйця");
        var salad = CreateRecipe(recipes, UserA, "Салат", "Огірок");
        schedule.Add(UserA, "Monday", "Breakfast", omelette);
        schedule.Add(UserA, "Monday", "Lunch", salad);

        schedule.Clear(UserA);

        Assert.Equal(2, recipes.GetAll(UserA).Count);
    }

    [Fact]
    public void Clear_ShoppingSourceBecomesEmpty()
    {
        var storage = new InMemoryStorage();
        var recipes = new RecipeService(storage);
        var schedule = new ScheduleService(storage);
        var omelette = CreateRecipe(recipes, UserA, "Омлет", "Яйця");
        schedule.Add(UserA, "Monday", "Breakfast", omelette);

        schedule.Clear(UserA);

        Assert.Empty(schedule.GetIngredients(UserA));
    }

    [Fact]
    public void Clear_ThenSlotsCanBeFilledAgain()
    {
        var storage = new InMemoryStorage();
        var recipes = new RecipeService(storage);
        var schedule = new ScheduleService(storage);
        var omelette = CreateRecipe(recipes, UserA, "Омлет", "Яйця");
        schedule.Add(UserA, "Monday", "Breakfast", omelette);
        schedule.Clear(UserA);

        var result = schedule.Add(UserA, "Monday", "Breakfast", omelette);

        Assert.True(result.Success);
        Assert.Single(schedule.GetForUser(UserA));
    }

    [Fact]
    public void Clear_RecipeInClearedScheduleCanBeDeleted()
    {
        var storage = new InMemoryStorage();
        var recipes = new RecipeService(storage);
        var schedule = new ScheduleService(storage);
        var omelette = CreateRecipe(recipes, UserA, "Омлет", "Яйця");
        schedule.Add(UserA, "Monday", "Breakfast", omelette);
        schedule.Clear(UserA);

        var result = recipes.Delete(UserA, omelette);

        Assert.True(result.Success);
    }
}
