using EnergyAccounting.Api.Data;
using EnergyAccounting.Api.Models;
using EnergyAccounting.Api.Storage;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace EnergyAccounting.Tests;

public sealed class SqliteScheduleRemoveTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly Guid _userId;

    public SqliteScheduleRemoveTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();

        using var db = NewContext();
        db.Database.Migrate();

        var user = new User { Email = "owner@example.com", PasswordHash = "hash" };
        new SqliteStorage(db).TryAddUser(user);
        _userId = user.Id;
    }

    public void Dispose() => _connection.Dispose();

    private AppDbContext NewContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options);

    private Recipe AddRecipe(string name)
    {
        var recipe = new Recipe
        {
            OwnerId = _userId,
            Name = name,
            Ingredients = new List<Ingredient>
            {
                new() { Name = "Яйця", Quantity = 2m, Unit = "шт" },
                new() { Name = "Молоко", Quantity = 0.125m, Unit = "л" }
            }
        };

        using var db = NewContext();
        Assert.True(new SqliteStorage(db).TryAddRecipe(recipe));

        return recipe;
    }

    private void AddEntry(DayOfWeek day, MealType meal, Guid recipeId)
    {
        using var db = NewContext();
        Assert.True(new SqliteStorage(db).TryAddScheduleEntry(
            _userId, day, meal, recipeId, out _));
    }

    [Fact]
    public void RemoveScheduleEntry_FilledSlot_DeletesOnlyThatEntry()
    {
        var omelette = AddRecipe("Омлет");
        AddEntry(DayOfWeek.Monday, MealType.Breakfast, omelette.Id);
        AddEntry(DayOfWeek.Monday, MealType.Dinner, omelette.Id);

        using (var db = NewContext())
        {
            Assert.True(new SqliteStorage(db).RemoveScheduleEntry(
                _userId, DayOfWeek.Monday, MealType.Breakfast));
        }

        using (var db = NewContext())
        {
            var left = Assert.Single(db.ScheduleEntries);
            Assert.Equal(MealType.Dinner, left.Meal);

            Assert.Single(db.Recipes);
            Assert.Equal(2, db.Ingredients.Count());
        }
    }

    [Fact]
    public void RemoveScheduleEntry_EmptySlotOrOtherUser_ReturnsFalse()
    {
        var omelette = AddRecipe("Омлет");
        AddEntry(DayOfWeek.Monday, MealType.Breakfast, omelette.Id);

        using (var db = NewContext())
        {
            var storage = new SqliteStorage(db);

            Assert.False(storage.RemoveScheduleEntry(
                _userId, DayOfWeek.Monday, MealType.Lunch));
            Assert.False(storage.RemoveScheduleEntry(
                Guid.NewGuid(), DayOfWeek.Monday, MealType.Breakfast));
        }

        using (var db = NewContext())
        {
            Assert.Single(db.ScheduleEntries);
        }
    }

    [Fact]
    public void RemoveScheduleEntry_ThenSlotCanBeFilledAgain()
    {
        var omelette = AddRecipe("Омлет");
        var salad = AddRecipe("Салат");
        AddEntry(DayOfWeek.Monday, MealType.Breakfast, omelette.Id);

        using (var db = NewContext())
        {
            Assert.True(new SqliteStorage(db).RemoveScheduleEntry(
                _userId, DayOfWeek.Monday, MealType.Breakfast));
        }

        AddEntry(DayOfWeek.Monday, MealType.Breakfast, salad.Id);

        using (var db = NewContext())
        {
            var entry = Assert.Single(
                new SqliteStorage(db).GetScheduleEntries(_userId));
            Assert.Equal(salad.Id, entry.RecipeId);
        }
    }
}