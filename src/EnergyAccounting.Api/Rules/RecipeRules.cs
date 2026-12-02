using EnergyAccounting.Api.Contracts;
using EnergyAccounting.Api.Models;

namespace EnergyAccounting.Api.Rules;

// Результат перевірки предметного правила: або «дозволено»,
// або код і текст відмови, які служба передає клієнту.
public sealed record RuleResult(bool IsValid, string? Code, string? Message)
{
    public static RuleResult Ok() => new(true, null, null);

    public static RuleResult Fail(string code, string message) =>
        new(false, code, message);
}

public static class RecipeRules
{
    public const int MaxNameLength = 100;
    public const int MaxUnitLength = 20;
    public const int MaxIngredients = 50;
    public const decimal MaxQuantity = 1_000_000m;
    public const int MaxQuantityDecimals = 3;

    public static RuleResult ValidateName(string? name, out string normalizedName)
    {
        normalizedName = name?.Trim() ?? string.Empty;

        if (normalizedName.Length == 0)
        {
            return RuleResult.Fail("name_empty", "Введіть назву рецепта.");
        }

        if (normalizedName.Length > MaxNameLength)
        {
            return RuleResult.Fail(
                "name_too_long",
                $"Назва рецепта не може бути довшою за {MaxNameLength} символів.");
        }

        return RuleResult.Ok();
    }
    public static RuleResult ValidateIngredients(
        IReadOnlyList<IngredientRequest>? ingredients,
        out List<Ingredient> validated)
    {
        validated = new List<Ingredient>();

        if (ingredients is null || ingredients.Count == 0)
        {
            return RuleResult.Fail(
                "no_ingredients",
                "Додайте хоча б один інгредієнт.");
        }

        if (ingredients.Count > MaxIngredients)
        {
            return RuleResult.Fail(
                "too_many_ingredients",
                $"Рецепт може містити не більше {MaxIngredients} інгредієнтів.");
        }

        for (var i = 0; i < ingredients.Count; i++)
        {
            var error = ValidateIngredient(i + 1, ingredients[i], out var ingredient);

            if (error is not null)
            {
                validated = new List<Ingredient>();
                return RuleResult.Fail("invalid_ingredient", error);
            }

            validated.Add(ingredient!);
        }

        return RuleResult.Ok();
    }

    private static string? ValidateIngredient(
        int number,
        IngredientRequest? request,
        out Ingredient? ingredient)
    {
        ingredient = null;

        var name = request?.Name?.Trim();
        var unit = request?.Unit?.Trim();

        if (string.IsNullOrWhiteSpace(name))
        {
            return $"Інгредієнт №{number}: введіть назву.";
        }

        if (name.Length > MaxNameLength)
        {
            return $"Інгредієнт №{number}: назва довша за {MaxNameLength} символів.";
        }

        if (request?.Quantity is null)
        {
            return $"Інгредієнт №{number}: вкажіть кількість числом.";
        }

        var quantity = request.Quantity.Value;

        if (quantity <= 0m)
        {
            return $"Інгредієнт №{number}: кількість має бути більшою за нуль.";
        }

        if (quantity > MaxQuantity)
        {
            return $"Інгредієнт №{number}: кількість завелика.";
        }

        if (decimal.Round(quantity, MaxQuantityDecimals) != quantity)
        {
            return $"Інгредієнт №{number}: кількість має мати не більше 3 знаків після коми.";
        }

        if (string.IsNullOrWhiteSpace(unit))
        {
            return $"Інгредієнт №{number}: вкажіть одиницю вимірювання.";
        }

        if (unit.Length > MaxUnitLength)
        {
            return $"Інгредієнт №{number}: одиниця вимірювання задовга.";
        }

        ingredient = new Ingredient
        {
            Name = name,
            Quantity = quantity,
            Unit = unit
        };

        return null;
    }
}