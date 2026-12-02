using System.Globalization;
using EnergyAccounting.Api.Contracts;
using EnergyAccounting.Api.Services;
using EnergyAccounting.Api.Storage;

namespace EnergyAccounting.Tests;

public class RecipeServiceTests
{
    private static readonly Guid UserA = Guid.NewGuid();
    private static readonly Guid UserB = Guid.NewGuid();

    private static List<IngredientRequest> Ingredients() =>
        new()
        {
            new IngredientRequest("Борошно", 0.5m, "кг"),
            new IngredientRequest("Молоко", 0.25m, "л")
        };

    [Fact]
    public void Create_ValidRecipe_IsSavedWithTrimmedFields()
    {

        var service = new RecipeService(new InMemoryStorage());
        var result = service.Create(
            UserA,
            "  Налисники  ",
            new List<IngredientRequest>
            {
                new IngredientRequest("  Борошно ", 0.5m, " кг ")
            });

        Assert.True(result.Success);
        Assert.NotNull(result.Recipe);
        Assert.Equal("Налисники", result.Recipe.Name);

        var saved = Assert.Single(service.GetAll(UserA));
        Assert.Equal(result.Recipe.Id, saved.Id);

        var ingredient = Assert.Single(saved.Ingredients);
        Assert.Equal("Борошно", ingredient.Name);
        Assert.Equal(0.5m, ingredient.Quantity);
        Assert.Equal("кг", ingredient.Unit);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_EmptyOrWhitespaceName_IsRejected(string? name)
    {
        var service = new RecipeService(new InMemoryStorage());

        var result = service.Create(UserA, name, Ingredients());

        Assert.False(result.Success);
        Assert.Equal("name_empty", result.Code);
        Assert.Empty(service.GetAll(UserA));
    }

    [Fact]
    public void Create_TooLongName_IsRejected()
    {
        var service = new RecipeService(new InMemoryStorage());

        var result = service.Create(
            UserA,
            new string('а', RecipeService.MaxNameLength + 1),
            Ingredients());

        Assert.False(result.Success);
        Assert.Equal("name_too_long", result.Code);
        Assert.Empty(service.GetAll(UserA));
    }

    [Fact]
    public void Create_DuplicateName_IsRejectedWithoutChangingState()
    {
        var service = new RecipeService(new InMemoryStorage());
        var first = service.Create(UserA, "Борщ", Ingredients());

        var result = service.Create(UserA, " борщ ", Ingredients());

        Assert.False(result.Success);
        Assert.Equal("name_taken", result.Code);

        var saved = Assert.Single(service.GetAll(UserA));
        Assert.Equal(first.Recipe!.Id, saved.Id);
        Assert.Equal(2, saved.Ingredients.Count);
    }

    [Fact]
    public void Create_SameNameForDifferentUsers_IsAllowed()
    {
        var service = new RecipeService(new InMemoryStorage());

        var first = service.Create(UserA, "Борщ", Ingredients());
        var second = service.Create(UserB, "Борщ", Ingredients());

        Assert.True(first.Success);
        Assert.True(second.Success);
        Assert.Single(service.GetAll(UserA));
        Assert.Single(service.GetAll(UserB));
    }

    [Fact]
    public void Create_NullIngredients_IsRejected()
    {
        var service = new RecipeService(new InMemoryStorage());

        var result = service.Create(UserA, "Борщ", null);

        Assert.False(result.Success);
        Assert.Equal("no_ingredients", result.Code);
        Assert.Empty(service.GetAll(UserA));
    }

    [Fact]
    public void Create_EmptyIngredientList_IsRejected()
    {
        var service = new RecipeService(new InMemoryStorage());

        var result = service.Create(
            UserA, "Борщ", new List<IngredientRequest>());

        Assert.False(result.Success);
        Assert.Equal("no_ingredients", result.Code);
        Assert.Empty(service.GetAll(UserA));
    }

    [Theory]
    [InlineData("Борошно", "0", "кг")]
    [InlineData("Борошно", "-1", "кг")]
    [InlineData("Борошно", null, "кг")]
    [InlineData("Борошно", "0.0001", "кг")]
    [InlineData("Борошно", "1000001", "кг")]
    [InlineData("", "1", "кг")]
    [InlineData("   ", "1", "кг")]
    [InlineData("Борошно", "1", "")]
    [InlineData("Борошно", "1", null)]
    public void Create_InvalidIngredient_IsRejectedWithoutChangingState(
        string name, string? quantity, string? unit)
    {
        var service = new RecipeService(new InMemoryStorage());

        decimal? parsed = quantity is null
            ? null
            : decimal.Parse(quantity, CultureInfo.InvariantCulture);

        var result = service.Create(
            UserA,
            "Борщ",
            new List<IngredientRequest>
            {
                new IngredientRequest("Буряк", 2m, "шт"),
                new IngredientRequest(name, parsed, unit)
            });

        Assert.False(result.Success);
        Assert.Equal("invalid_ingredient", result.Code);
        Assert.Contains("№2", result.Message);
        Assert.Empty(service.GetAll(UserA));
    }

    [Fact]
    public void Create_ThreeDecimalQuantity_IsAccepted()
    {
        var service = new RecipeService(new InMemoryStorage());

        var result = service.Create(
            UserA,
            "Тісто",
            new List<IngredientRequest>
            {
                new IngredientRequest("Борошно", 0.125m, "кг")
            });

        Assert.True(result.Success);
        Assert.Equal(0.125m, result.Recipe!.Ingredients[0].Quantity);
    }

    [Fact]
    public void GetAll_NoRecipes_ReturnsEmptyList()
    {
        var service = new RecipeService(new InMemoryStorage());

        Assert.Empty(service.GetAll(UserA));
    }

    [Fact]
    public void GetAll_ReturnsOnlyRecipesOfThatUser()
    {
        var service = new RecipeService(new InMemoryStorage());
        service.Create(UserA, "Борщ", Ingredients());
        service.Create(UserB, "Омлет", Ingredients());

        var recipes = service.GetAll(UserA);

        var recipe = Assert.Single(recipes);
        Assert.Equal("Борщ", recipe.Name);
    }

    [Fact]
    public void FindOwned_OtherUsersRecipe_ReturnsNull()
    {
        var service = new RecipeService(new InMemoryStorage());
        var created = service.Create(UserA, "Борщ", Ingredients());

        Assert.NotNull(service.FindOwned(UserA, created.Recipe!.Id));
        Assert.Null(service.FindOwned(UserB, created.Recipe.Id));
        Assert.Null(service.FindOwned(UserA, Guid.NewGuid()));
    }

    [Fact]
    public void Delete_OwnRecipeNotInSchedule_RemovesRecipe()
    {
        var service = new RecipeService(new InMemoryStorage());
        var recipe = service.Create(UserA, "Салат", Ingredients()).Recipe!;

        var result = service.Delete(UserA, recipe.Id);

        Assert.True(result.Success);
        Assert.Empty(service.GetAll(UserA));
        Assert.Null(service.FindOwned(UserA, recipe.Id));
    }

    [Fact]
    public void Delete_RecipeInSchedule_IsRejectedAndDataUnchanged()
    {
        var storage = new InMemoryStorage();
        var service = new RecipeService(storage);
        var schedule = new ScheduleService(storage);
        var recipe = service.Create(UserA, "Омлет", Ingredients()).Recipe!;
        Assert.True(
            schedule.Add(UserA, "Monday", "Breakfast", recipe.Id).Success);

        var result = service.Delete(UserA, recipe.Id);

        Assert.False(result.Success);
        Assert.Equal("recipe_in_use", result.Code);
        Assert.Equal("Рецепт використовується в розкладі", result.Message);
        var saved = Assert.Single(service.GetAll(UserA));
        Assert.Equal(2, saved.Ingredients.Count);
        Assert.Single(schedule.GetForUser(UserA));
    }

    [Fact]
    public void Delete_MissingOrForeignRecipe_ReturnsNotFoundAndDataUnchanged()
    {
        var service = new RecipeService(new InMemoryStorage());
        var foreign = service.Create(UserB, "Борщ", Ingredients()).Recipe!;

        var missing = service.Delete(UserA, Guid.NewGuid());
        var other = service.Delete(UserA, foreign.Id);

        Assert.False(missing.Success);
        Assert.Equal("recipe_not_found", missing.Code);
        Assert.False(other.Success);
        Assert.Equal("recipe_not_found", other.Code);
        Assert.Single(service.GetAll(UserB));
    }

    private static List<IngredientRequest> CheeseOmelet() =>
        new()
        {
            new IngredientRequest("Яйця", 3m, "шт"),
            new IngredientRequest("Сир", 50m, "г")
        };

    [Fact]
    public void Update_ValidData_ChangesNameAndIngredients()
    {
        var service = new RecipeService(new InMemoryStorage());
        var recipe = service.Create(UserA, "Омлет", Ingredients()).Recipe!;

        var result = service.Update(
            UserA, recipe.Id, "Омлет з сиром", CheeseOmelet());

        Assert.True(result.Success);
        Assert.Equal("Омлет з сиром", result.Recipe!.Name);

        var saved = Assert.Single(service.GetAll(UserA));
        Assert.Equal(recipe.Id, saved.Id);
        Assert.Equal("Омлет з сиром", saved.Name);
        Assert.Equal(2, saved.Ingredients.Count);
        Assert.Equal("Сир", saved.Ingredients[1].Name);
        Assert.Equal(50m, saved.Ingredients[1].Quantity);
    }

    [Fact]
    public void Update_SameNameOnlyIngredientsChanged_IsAccepted()
    {
        var service = new RecipeService(new InMemoryStorage());
        var recipe = service.Create(UserA, "Салат", Ingredients()).Recipe!;

        var result = service.Update(
            UserA, recipe.Id, "Салат", CheeseOmelet());

        Assert.True(result.Success);
        var saved = Assert.Single(service.GetAll(UserA));
        Assert.Equal("Салат", saved.Name);
        Assert.Equal("Яйця", saved.Ingredients[0].Name);
    }

    [Fact]
    public void Update_NameTakenByAnotherRecipe_IsRejectedAndDataUnchanged()
    {
        var service = new RecipeService(new InMemoryStorage());
        service.Create(UserA, "Салат", Ingredients());
        var omelet = service.Create(UserA, "Омлет", Ingredients()).Recipe!;

        var result = service.Update(
            UserA, omelet.Id, "салат", CheeseOmelet());

        Assert.False(result.Success);
        Assert.Equal("name_taken", result.Code);

        var saved = service.GetAll(UserA).Single(r => r.Id == omelet.Id);
        Assert.Equal("Омлет", saved.Name);
        Assert.Equal("Борошно", saved.Ingredients[0].Name);
    }

    [Fact]
    public void Update_InvalidData_IsRejectedAndDataUnchanged()
    {
        var service = new RecipeService(new InMemoryStorage());
        var recipe = service.Create(UserA, "Омлет", Ingredients()).Recipe!;

        var emptyName = service.Update(
            UserA, recipe.Id, "  ", CheeseOmelet());
        var zeroQuantity = service.Update(
            UserA,
            recipe.Id,
            "Омлет з сиром",
            new List<IngredientRequest>
            {
                new IngredientRequest("Яйця", 0m, "шт")
            });
        var noIngredients = service.Update(
            UserA, recipe.Id, "Омлет з сиром", new List<IngredientRequest>());

        Assert.Equal("name_empty", emptyName.Code);
        Assert.Equal("invalid_ingredient", zeroQuantity.Code);
        Assert.Equal("no_ingredients", noIngredients.Code);

        var saved = Assert.Single(service.GetAll(UserA));
        Assert.Equal("Омлет", saved.Name);
        Assert.Equal(2, saved.Ingredients.Count);
        Assert.Equal("Борошно", saved.Ingredients[0].Name);
    }

    [Fact]
    public void Update_MissingOrForeignRecipe_ReturnsNotFoundAndDataUnchanged()
    {
        var service = new RecipeService(new InMemoryStorage());
        var foreign = service.Create(UserB, "Борщ", Ingredients()).Recipe!;

        var missing = service.Update(
            UserA, Guid.NewGuid(), "Омлет", CheeseOmelet());
        var other = service.Update(
            UserA, foreign.Id, "Омлет", CheeseOmelet());

        Assert.Equal("recipe_not_found", missing.Code);
        Assert.Equal("recipe_not_found", other.Code);

        var saved = Assert.Single(service.GetAll(UserB));
        Assert.Equal("Борщ", saved.Name);
    }
}
