using EnergyAccounting.Api.Data;
using EnergyAccounting.Api.Models;
using EnergyAccounting.Api.Storage;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace EnergyAccounting.Tests;

public sealed class SqliteScheduleClearTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly Guid _userId;
    private readonly Guid _otherUserId;

    public SqliteScheduleClearTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();

        using var db = NewContext();
        db.Database.Migrate();

        var user = new User { Email = "owner@example.com", PasswordHash = "hash" };
        var other = new User { Email = "other@example.com", PasswordHash = "hash" };
        var storage = new SqliteStorage(db);
        storage.TryAddUser(user);
        storage.TryAddUser(other);
        _userId = user.Id;
        _otherUserId = other.Id;
    }

    public void Dispose() => _connection.Dispose();

    private AppDbContext NewContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options);

    private Recipe AddRecipe(Guid ownerId, string name)
    {
        var recipe = new Recipe
        {
            OwnerId = ownerId,
            Name = name,
            Ingredients = new List<Ingredient>
            {
                new() { Name = "Яйця", Quantity = 2m, Unit = "шт" }
            }
        };

        using var db = NewContext();
        Assert.True(new SqliteStorage(db).TryAddRecipe(recipe));

        return recipe;
    }

    private void AddEntry(
        Guid ownerId, DayOfWeek day, MealType meal, Guid recipeId)
    {
        using var db = NewContext();
        Assert.True(new SqliteStorage(db).TryAddScheduleEntry(
            ownerId, day, meal, recipeId, out _));
    }

    [Fact]
    public void ClearSchedule_DeletesOnlyOwnEntriesAndKeepsRecipes()
    {
        var omelette = AddRecipe(_userId, "Омлет");
        var salad = AddRecipe(_otherUserId, "Салат");
        AddEntry(_userId, DayOfWeek.Monday, MealType.Breakfast, omelette.Id);
        AddEntry(_userId, DayOfWeek.Friday, MealType.Dinner, omelette.Id);
        AddEntry(_otherUserId, DayOfWeek.Monday, MealType.Breakfast, salad.Id);

        using (var db = NewContext())
        {
            Assert.True(new SqliteStorage(db).ClearSchedule(_userId));
        }

        using (var db = NewContext())
        {
            var left = Assert.Single(db.ScheduleEntries);
            Assert.Equal(_otherUserId, left.UserId);

            Assert.Equal(2, db.Recipes.Count());
            Assert.Equal(2, db.Ingredients.Count());
        }
    }

    [Fact]
    public void ClearSchedule_EmptySchedule_ReturnsTrue()
    {
        using var db = NewContext();

        Assert.True(new SqliteStorage(db).ClearSchedule(_userId));
    }

    [Fact]
    public void ClearSchedule_ThenSlotsCanBeFilledAgain()
    {
        var omelette = AddRecipe(_userId, "Омлет");
        AddEntry(_userId, DayOfWeek.Monday, MealType.Breakfast, omelette.Id);

        using (var db = NewContext())
        {
            Assert.True(new SqliteStorage(db).ClearSchedule(_userId));
        }

        AddEntry(_userId, DayOfWeek.Monday, MealType.Breakfast, omelette.Id);

        using (var db = NewContext())
        {
            Assert.Single(new SqliteStorage(db).GetScheduleEntries(_userId));
        }
    }

    [Fact]
    public void ClearSchedule_WhenDeletingFails_KeepsAllEntries()
    {
        var omelette = AddRecipe(_userId, "Омлет");
        AddEntry(_userId, DayOfWeek.Monday, MealType.Breakfast, omelette.Id);
        AddEntry(_userId, DayOfWeek.Tuesday, MealType.Lunch, omelette.Id);

        // Контрольована відмова: база забороняє видаляти записи розкладу.
        using (var db = NewContext())
        {
            db.Database.ExecuteSqlRaw(
                "CREATE TRIGGER test_reject_schedule_delete " +
                "BEFORE DELETE ON ScheduleEntries " +
                "BEGIN SELECT RAISE(ABORT, 'controlled failure'); END;");
        }

        bool cleared;

        using (var db = NewContext())
        {
            cleared = new SqliteStorage(db).ClearSchedule(_userId);
        }

        Assert.False(cleared);

        // Нове підключення: усі записи на місці, розклад не очищено частково.
        using var check = NewContext();
        Assert.Equal(2, check.ScheduleEntries.Count());
    }
}
