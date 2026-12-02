using System.Globalization;
using EnergyAccounting.Api.Contracts;
using EnergyAccounting.Api.Rules;

namespace EnergyAccounting.Tests;

public sealed class RecipeRulesTests
{
    private static List<IngredientRequest> OneIngredient(
        decimal? quantity = 2m,
        string? name = "Яйця",
        string? unit = "шт")
    {
        return new List<IngredientRequest> { new(name, quantity, unit) };
    }

    private static List<IngredientRequest> Ingredients(int count)
    {
        return Enumerable.Range(1, count)
            .Select(i => new IngredientRequest($"Інгредієнт {i}", 1m, "г"))
            .ToList();
    }

    [Theory]
    [InlineData("Омлет", true, null)]
    [InlineData("", false, "name_empty")]
    [InlineData("   ", false, "name_empty")]
    [InlineData(null, false, "name_empty")]
    public void ValidateName_ReturnsExpectedResult(
        string? name, bool expectedValid, string? expectedCode)
    {
        var result = RecipeRules.ValidateName(name, out _);

        Assert.Equal(expectedValid, result.IsValid);
        Assert.Equal(expectedCode, result.Code);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(99, true)]
    [InlineData(100, true)]
    [InlineData(101, false)]
    public void ValidateName_LengthBoundary(int length, bool expectedValid)
    {
        var name = new string('а', length);

        var result = RecipeRules.ValidateName(name, out _);

        Assert.Equal(expectedValid, result.IsValid);
        if (!expectedValid)
        {
            Assert.Equal("name_too_long", result.Code);
        }
    }

    [Fact]
    public void ValidateName_TrimsSpaces()
    {
        var result = RecipeRules.ValidateName("  Омлет з сиром  ", out var normalized);

        Assert.True(result.IsValid);
        Assert.Equal("Омлет з сиром", normalized);
    }

    [Theory]
    [InlineData(0, false, "no_ingredients")]
    [InlineData(1, true, null)]
    [InlineData(2, true, null)]
    [InlineData(49, true, null)]
    [InlineData(50, true, null)]
    [InlineData(51, false, "too_many_ingredients")]
    public void ValidateIngredients_CountBoundary(
        int count, bool expectedValid, string? expectedCode)
    {
        var result = RecipeRules.ValidateIngredients(Ingredients(count), out var validated);

        Assert.Equal(expectedValid, result.IsValid);
        Assert.Equal(expectedCode, result.Code);
        Assert.Equal(expectedValid ? count : 0, validated.Count);
    }

    [Fact]
    public void ValidateIngredients_Null_IsRejected()
    {
        var result = RecipeRules.ValidateIngredients(null, out var validated);

        Assert.False(result.IsValid);
        Assert.Equal("no_ingredients", result.Code);
        Assert.Empty(validated);
    }

    [Theory]
    [InlineData("0.001", true)]
    [InlineData("2", true)]
    [InlineData("999999.999", true)]
    [InlineData("1000000", true)]
    [InlineData("0", false)]
    [InlineData("-1", false)]
    [InlineData("1000000.001", false)]
    [InlineData("1000001", false)]
    [InlineData("0.0001", false)]
    [InlineData("1.2345", false)]
    public void ValidateIngredients_QuantityBoundary(string quantityText, bool expectedValid)
    {
        var quantity = decimal.Parse(quantityText, CultureInfo.InvariantCulture);

        var result = RecipeRules.ValidateIngredients(OneIngredient(quantity), out _);

        Assert.Equal(expectedValid, result.IsValid);
        if (!expectedValid)
        {
            Assert.Equal("invalid_ingredient", result.Code);
        }
    }

    [Fact]
    public void ValidateIngredients_MissingQuantity_IsRejected()
    {
        var result = RecipeRules.ValidateIngredients(OneIngredient(quantity: null), out _);

        Assert.False(result.IsValid);
        Assert.Equal("invalid_ingredient", result.Code);
        Assert.Equal("Інгредієнт №1: вкажіть кількість числом.", result.Message);
    }


    [Theory]
    [InlineData("шт", true)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData(null, false)]
    public void ValidateIngredients_Unit(string? unit, bool expectedValid)
    {
        var result = RecipeRules.ValidateIngredients(OneIngredient(unit: unit), out _);

        Assert.Equal(expectedValid, result.IsValid);
    }

    [Theory]
    [InlineData(20, true)]
    [InlineData(21, false)]
    public void ValidateIngredients_UnitLengthBoundary(int length, bool expectedValid)
    {
        var unit = new string('г', length);

        var result = RecipeRules.ValidateIngredients(OneIngredient(unit: unit), out _);

        Assert.Equal(expectedValid, result.IsValid);
    }

    [Fact]
    public void ValidateIngredients_EmptyName_IsRejected()
    {
        var result = RecipeRules.ValidateIngredients(OneIngredient(name: " "), out _);

        Assert.False(result.IsValid);
        Assert.Equal("Інгредієнт №1: введіть назву.", result.Message);
    }

    [Fact]
    public void ValidateIngredients_ValidData_ReturnsTrimmedIngredients()
    {
        var input = new List<IngredientRequest>
        {
            new("  Яйця  ", 3m, " шт "),
            new("Сир", 0.05m, "кг")
        };

        var result = RecipeRules.ValidateIngredients(input, out var validated);

        Assert.True(result.IsValid);
        Assert.Equal(2, validated.Count);
        Assert.Equal("Яйця", validated[0].Name);
        Assert.Equal(3m, validated[0].Quantity);
        Assert.Equal("шт", validated[0].Unit);
        Assert.Equal(0.05m, validated[1].Quantity);
    }

    [Fact]
    public void ValidateIngredients_SecondInvalid_MessageNamesIt()
    {
        var input = new List<IngredientRequest>
        {
            new("Яйця", 3m, "шт"),
            new("Сир", 0m, "кг")
        };

        var result = RecipeRules.ValidateIngredients(input, out var validated);

        Assert.False(result.IsValid);
        Assert.Equal(
            "Інгредієнт №2: кількість має бути більшою за нуль.",
            result.Message);
        Assert.Empty(validated);
    }
}