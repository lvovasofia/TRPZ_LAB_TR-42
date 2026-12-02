using EnergyAccounting.Api.Data;
using EnergyAccounting.Api.Models;
using EnergyAccounting.Api.Storage;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace EnergyAccounting.Tests;

// T4 (#20): SqliteStorage має поводитися так само, як InMemoryStorage.
// Кожен тест працює з власною базою SQLite у пам'яті: з'єднання тримається
// відкритим, доки живе тест, а схема створюється за міграціями.
public sealed class SqliteStorageTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly Guid _userId;

    public SqliteStorageTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();

        using var db = NewContext();
        db.Database.Migrate();

        // Рецепт і розклад посилаються на користувача (зовнішній ключ).
        var user = new User { Email = "owner@example.com", PasswordHash = "hash" };
        new SqliteStorage(db).TryAddUser(user);
        _userId = user.Id;
    }

    public void Dispose() => _connection.Dispose();

    // Новий контекст — як новий HTTP-запит.
    private AppDbContext NewContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options);

    private static Recipe NewRecipe(Guid ownerId, string name) =>
        new()
        {
            OwnerId = ownerId,
            Name = name,
            Ingredients = new List<Ingredient>
            {
                new() { Name = "Яйця", Quantity = 2m, Unit = "шт" },
                new() { Name = "Молоко", Quantity = 0.125m, Unit = "л" }
            }
        };

    private Recipe AddRecipe(string name)
    {
        var recipe = NewRecipe(_userId, name);

        using var db = NewContext();
        Assert.True(new SqliteStorage(db).TryAddRecipe(recipe));

        return recipe;
    }

    [Fact]
    public void TryAddRecipe_IsReadByAnotherContextWithIngredients()
    {
        var recipe = AddRecipe("Омлет");

        using var db = NewContext();
        var saved = Assert.Single(new SqliteStorage(db).GetRecipes(_userId));

        Assert.Equal(recipe.Id, saved.Id);
        Assert.Equal("Омлет", saved.Name);
        Assert.Equal(2, saved.Ingredients.Count);
        Assert.Contains(saved.Ingredients, i =>
            i.Name == "Молоко" && i.Quantity == 0.125m && i.Unit == "л");
    }

    [Fact]
    public void TryAddRecipe_SameNameIgnoringCyrillicCase_IsRejected()
    {
        AddRecipe("Борщ");

        using var db = NewContext();
        var storage = new SqliteStorage(db);

        Assert.True(storage.RecipeNameExists(_userId, "БОРЩ"));
        Assert.False(storage.TryAddRecipe(NewRecipe(_userId, "борщ")));
        Assert.Single(storage.GetRecipes(_userId));
    }

    [Fact]
    public void FindUserByEmail_IgnoresCase()
    {
        using var db = NewContext();
        var storage = new SqliteStorage(db);

        Assert.NotNull(storage.FindUserByEmail("OWNER@example.com"));
        Assert.False(storage.TryAddUser(
            new User { Email = "Owner@Example.com", PasswordHash = "x" }));
        Assert.Equal(1, storage.UserCount);
    }

    [Fact]
    public void FindOwnedRecipe_OtherUser_ReturnsNull()
    {
        var recipe = AddRecipe("Салат");

        using var db = NewContext();
        var storage = new SqliteStorage(db);

        Assert.NotNull(storage.FindOwnedRecipe(_userId, recipe.Id));
        Assert.Null(storage.FindOwnedRecipe(Guid.NewGuid(), recipe.Id));
    }

    [Fact]
    public void TryAddScheduleEntry_TakenSlot_IsRejected()
    {
        var omelette = AddRecipe("Омлет");
        var salad = AddRecipe("Салат");

        using (var db = NewContext())
        {
            Assert.True(new SqliteStorage(db).TryAddScheduleEntry(
                _userId, DayOfWeek.Monday, MealType.Breakfast,
                omelette.Id, out var entry));
            Assert.Equal("Омлет", entry!.Recipe.Name);
        }

        using (var db = NewContext())
        {
            Assert.False(new SqliteStorage(db).TryAddScheduleEntry(
                _userId, DayOfWeek.Monday, MealType.Breakfast,
                salad.Id, out _));
        }

        using (var db = NewContext())
        {
            var entry = Assert.Single(
                new SqliteStorage(db).GetScheduleEntries(_userId));
            Assert.Equal(omelette.Id, entry.RecipeId);
            Assert.Equal(2, entry.Recipe.Ingredients.Count);
        }
    }

    [Fact]
    public void DeleteRecipe_UnusedRecipe_RemovesRecipeAndIngredients()
    {
        var salad = AddRecipe("Салат");

        using (var db = NewContext())
        {
            Assert.True(new SqliteStorage(db).DeleteRecipe(_userId, salad.Id));
        }

        using (var db = NewContext())
        {
            Assert.Empty(db.Recipes);
            Assert.Empty(db.Ingredients);
        }
    }

    [Fact]
    public void DeleteRecipe_UsedInSchedule_IsRejectedAndDataUnchanged()
    {
        var omelette = AddRecipe("Омлет");

        using (var db = NewContext())
        {
            new SqliteStorage(db).TryAddScheduleEntry(
                _userId, DayOfWeek.Monday, MealType.Breakfast,
                omelette.Id, out _);
        }

        using (var db = NewContext())
        {
            var storage = new SqliteStorage(db);

            Assert.True(storage.IsRecipeUsedInSchedule(omelette.Id));
            Assert.False(storage.DeleteRecipe(_userId, omelette.Id));
        }

        using (var db = NewContext())
        {
            Assert.Single(db.Recipes);
            Assert.Equal(2, db.Ingredients.Count());
            Assert.Single(db.ScheduleEntries);
        }
    }

    [Fact]
    public void DeleteRecipe_MissingOrOtherUsersRecipe_ReturnsFalse()
    {
        var salad = AddRecipe("Салат");

        using var db = NewContext();
        var storage = new SqliteStorage(db);

        Assert.False(storage.DeleteRecipe(Guid.NewGuid(), salad.Id));
        Assert.False(storage.DeleteRecipe(_userId, Guid.NewGuid()));
        Assert.Single(storage.GetRecipes(_userId));
    }

    [Fact]
    public void DataInFile_IsAvailableAfterReopen()
    {
        // Аналог перезапуску сервера: пишемо у файл, закриваємо всі
        // з'єднання, відкриваємо файл заново й читаємо.
        var path = Path.Combine(
            Path.GetTempPath(), $"mealplanner-test-{Guid.NewGuid()}.db");
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite($"Data Source={path};Pooling=False")
            .Options;

        try
        {
            var user = new User { Email = "file@example.com", PasswordHash = "h" };
            var recipe = NewRecipe(user.Id, "Сирники");

            using (var db = new AppDbContext(options))
            {
                db.Database.Migrate();
                var storage = new SqliteStorage(db);
                storage.TryAddUser(user);
                storage.TryAddRecipe(recipe);
            }

            using (var db = new AppDbContext(options))
            {
                var saved = Assert.Single(
                    new SqliteStorage(db).GetRecipes(user.Id));
                Assert.Equal("Сирники", saved.Name);
                Assert.Equal(2, saved.Ingredients.Count);
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    // ---------- Редагування рецепта (S2, A2) ----------

    private static List<Ingredient> CheeseOmeletIngredients() =>
        new()
        {
            new() { Name = "Яйця", Quantity = 3m, Unit = "шт" },
            new() { Name = "Сир", Quantity = 50m, Unit = "г" },
            new() { Name = "Сіль", Quantity = 1m, Unit = "г" }
        };

    [Fact]
    public void UpdateRecipe_ReplacesNameAndIngredients()
    {
        var recipe = AddRecipe("Омлет");

        using (var db = NewContext())
        {
            Assert.True(new SqliteStorage(db).UpdateRecipe(
                _userId, recipe.Id, "Омлет з сиром",
                CheeseOmeletIngredients()));
        }

        // Новий контекст — читаємо те, що фактично збережено в базі.
        using var check = NewContext();
        var saved = new SqliteStorage(check)
            .FindOwnedRecipe(_userId, recipe.Id)!;

        Assert.Equal("Омлет з сиром", saved.Name);
        Assert.Equal(
            new[] { "Яйця", "Сир", "Сіль" },
            saved.Ingredients.Select(i => i.Name).ToArray());
    }

    [Fact]
    public void UpdateRecipe_NameTakenByAnotherRecipe_ReturnsFalseAndKeepsData()
    {
        AddRecipe("Борщ");
        var omelet = AddRecipe("Омлет");

        using (var db = NewContext())
        {
            Assert.False(new SqliteStorage(db).UpdateRecipe(
                _userId, omelet.Id, "борщ", CheeseOmeletIngredients()));
        }

        using var check = NewContext();
        var saved = new SqliteStorage(check)
            .FindOwnedRecipe(_userId, omelet.Id)!;

        Assert.Equal("Омлет", saved.Name);
        Assert.Equal(2, saved.Ingredients.Count);
    }

    [Fact]
    public void UpdateRecipe_WhenSavingIngredientsFails_KeepsOldNameAndIngredients()
    {
        var recipe = AddRecipe("Омлет");

        // Контрольована відмова: база забороняє вставляти інгредієнти.
        using (var db = NewContext())
        {
            db.Database.ExecuteSqlRaw(
                "CREATE TRIGGER test_reject_ingredient " +
                "BEFORE INSERT ON Ingredients " +
                "BEGIN SELECT RAISE(ABORT, 'controlled failure'); END;");
        }

        bool updated;

        using (var db = NewContext())
        {
            updated = new SqliteStorage(db).UpdateRecipe(
                _userId, recipe.Id, "Омлет з сиром",
                CheeseOmeletIngredients());
        }

        Assert.False(updated);

        // Нове підключення: нова назва не збереглася, старий склад на місці.
        using var check = NewContext();
        var saved = new SqliteStorage(check)
            .FindOwnedRecipe(_userId, recipe.Id)!;

        Assert.Equal("Омлет", saved.Name);
        Assert.Equal(
            new[] { "Яйця", "Молоко" },
            saved.Ingredients.Select(i => i.Name).ToArray());
    }
}
