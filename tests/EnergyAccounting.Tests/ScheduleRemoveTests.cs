using EnergyAccounting.Api.Contracts;
using EnergyAccounting.Api.Models;
using EnergyAccounting.Api.Services;
using EnergyAccounting.Api.Storage;

namespace EnergyAccounting.Tests;

public class ScheduleRemoveTests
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
    public void RemoveEntry_FilledSlot_ReturnsTrueAndSlotBecomesFree()
    {
        var schedule = new WeeklySchedule { UserId = UserA };
        var recipe = new Recipe { OwnerId = UserA, Name = "Омлет" };
        schedule.AddEntry(DayOfWeek.Monday, MealType.Breakfast, recipe);
        schedule.AddEntry(DayOfWeek.Monday, MealType.Dinner, recipe);

        var removed = schedule.RemoveEntry(DayOfWeek.Monday, MealType.Breakfast);

        Assert.True(removed);
        Assert.True(schedule.IsSlotAvailable(DayOfWeek.Monday, MealType.Breakfast));
        var left = Assert.Single(schedule.Entries);
        Assert.Equal(MealType.Dinner, left.Meal);
    }

    [Fact]
    public void RemoveEntry_EmptySlot_ReturnsFalse()
    {
        var schedule = new WeeklySchedule { UserId = UserA };

        var removed = schedule.RemoveEntry(DayOfWeek.Friday, MealType.Lunch);

        Assert.False(removed);
        Assert.Empty(schedule.Entries);
    }


    [Fact]
    public void Remove_FilledSlot_EntryIsRemovedOthersStay()
    {
        var storage = new InMemoryStorage();
        var recipes = new RecipeService(storage);
        var schedule = new ScheduleService(storage);
        var omelette = CreateRecipe(recipes, UserA, "Омлет", "Яйця");
        schedule.Add(UserA, "Monday", "Breakfast", omelette);
        schedule.Add(UserA, "Tuesday", "Breakfast", omelette);

        var result = schedule.Remove(UserA, "Monday", "Breakfast");

        Assert.True(result.Success);
        Assert.Null(result.Code);
        var left = Assert.Single(schedule.GetForUser(UserA));
        Assert.Equal("Tuesday", left.Day);
    }

    [Fact]
    public void Remove_IgnoresCaseAndSpaces()
    {
        var storage = new InMemoryStorage();
        var recipes = new RecipeService(storage);
        var schedule = new ScheduleService(storage);
        var omelette = CreateRecipe(recipes, UserA, "Омлет", "Яйця");
        schedule.Add(UserA, "Monday", "Breakfast", omelette);

        var result = schedule.Remove(UserA, " monday ", "BREAKFAST");

        Assert.True(result.Success);
        Assert.Empty(schedule.GetForUser(UserA));
    }

    [Fact]
    public void Remove_EmptySlot_ReturnsEntryNotFound()
    {
        var storage = new InMemoryStorage();
        var schedule = new ScheduleService(storage);

        var result = schedule.Remove(UserA, "Monday", "Breakfast");

        Assert.False(result.Success);
        Assert.Equal("entry_not_found", result.Code);
    }

    [Fact]
    public void Remove_OtherUsersEntry_IsNotTouched()
    {
        var storage = new InMemoryStorage();
        var recipes = new RecipeService(storage);
        var schedule = new ScheduleService(storage);
        var recipeOfB = CreateRecipe(recipes, UserB, "Омлет", "Яйця");
        schedule.Add(UserB, "Monday", "Breakfast", recipeOfB);

        var result = schedule.Remove(UserA, "Monday", "Breakfast");

        Assert.False(result.Success);
        Assert.Equal("entry_not_found", result.Code);
        Assert.Single(schedule.GetForUser(UserB));
    }

    [Theory]
    [InlineData(null, "Lunch", "invalid_day")]
    [InlineData("Понеділок", "Lunch", "invalid_day")]
    [InlineData("1", "Lunch", "invalid_day")]
    [InlineData("Monday", "Supper", "invalid_meal")]
    [InlineData("Monday", "", "invalid_meal")]
    public void Remove_InvalidDayOrMeal_IsRejectedAndScheduleUnchanged(
        string? day, string? meal, string expectedCode)
    {
        var storage = new InMemoryStorage();
        var recipes = new RecipeService(storage);
        var schedule = new ScheduleService(storage);
        var omelette = CreateRecipe(recipes, UserA, "Омлет", "Яйця");
        schedule.Add(UserA, "Monday", "Lunch", omelette);

        var result = schedule.Remove(UserA, day, meal);

        Assert.False(result.Success);
        Assert.Equal(expectedCode, result.Code);
        Assert.Single(schedule.GetForUser(UserA));
    }

    [Fact]
    public void Remove_RecipeStaysInCatalog()
    {
        var storage = new InMemoryStorage();
        var recipes = new RecipeService(storage);
        var schedule = new ScheduleService(storage);
        var omelette = CreateRecipe(recipes, UserA, "Омлет", "Яйця");
        schedule.Add(UserA, "Monday", "Breakfast", omelette);

        schedule.Remove(UserA, "Monday", "Breakfast");

        var recipe = Assert.Single(recipes.GetAll(UserA));
        Assert.Equal("Омлет", recipe.Name);
    }

    [Fact]
    public void Remove_IngredientsLeaveShoppingSource()
    {
        var storage = new InMemoryStorage();
        var recipes = new RecipeService(storage);
        var schedule = new ScheduleService(storage);
        var omelette = CreateRecipe(recipes, UserA, "Омлет", "Яйця");
        var salad = CreateRecipe(recipes, UserA, "Салат", "Огірок");
        schedule.Add(UserA, "Monday", "Breakfast", omelette);
        schedule.Add(UserA, "Monday", "Lunch", salad);

        schedule.Remove(UserA, "Monday", "Breakfast");

        var ingredient = Assert.Single(schedule.GetIngredients(UserA));
        Assert.Equal("Огірок", ingredient.Name);
    }

    [Fact]
    public void Remove_ThenSlotCanBeFilledAgain()
    {
        var storage = new InMemoryStorage();
        var recipes = new RecipeService(storage);
        var schedule = new ScheduleService(storage);
        var omelette = CreateRecipe(recipes, UserA, "Омлет", "Яйця");
        var salad = CreateRecipe(recipes, UserA, "Салат", "Огірок");
        schedule.Add(UserA, "Monday", "Breakfast", omelette);

        schedule.Remove(UserA, "Monday", "Breakfast");
        var result = schedule.Add(UserA, "Monday", "Breakfast", salad);

        Assert.True(result.Success);
        var entry = Assert.Single(schedule.GetForUser(UserA));
        Assert.Equal("Салат", entry.RecipeName);
    }
}