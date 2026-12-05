using EnergyAccounting.Api.Contracts;
using EnergyAccounting.Api.Models;
using EnergyAccounting.Api.Storage;

namespace EnergyAccounting.Api.Services;

public class ScheduleService(IStorage storage) : IShoppingIngredientSource
{
    public ScheduleResult Add(
        Guid userId, string? dayText, string? mealText, Guid? recipeId)
    {
        if (!TryParseName(dayText, out DayOfWeek day))
        {
            return Fail("invalid_day", "Оберіть коректний день тижня.");
        }

        if (!TryParseName(mealText, out MealType meal))
        {
            return Fail("invalid_meal", "Оберіть коректний прийом їжі.");
        }

        if (recipeId is null || recipeId == Guid.Empty)
        {
            return Fail("invalid_recipe", "Оберіть рецепт.");
        }

        var recipe = storage.FindOwnedRecipe(userId, recipeId.Value);

        if (recipe is null)
        {
            return Fail(
                "recipe_not_found",
                "Рецепт не знайдено у вашому довіднику.");
        }

        if (!storage.TryAddScheduleEntry(
            userId, day, meal, recipeId.Value, out var entry))
        {
            if (storage.FindOwnedRecipe(userId, recipeId.Value) is null)
            {
                return Fail(
                    "recipe_not_found",
                    "Рецепт не знайдено у вашому довіднику.");
            }

            return Fail(
                "slot_taken",
                "Цей прийом їжі вже заплановано.");
        }

        return new ScheduleResult(
            true,
            null,
            "Запис додано до розкладу.",
            ToDto(entry!));
    }

    public ScheduleResult Remove(Guid userId, string? dayText, string? mealText)
    {
        if (!TryParseName(dayText, out DayOfWeek day))
        {
            return Fail("invalid_day", "Оберіть коректний день тижня.");
        }

        if (!TryParseName(mealText, out MealType meal))
        {
            return Fail("invalid_meal", "Оберіть коректний прийом їжі.");
        }

        if (!storage.RemoveScheduleEntry(userId, day, meal))
        {
            return Fail(
                "entry_not_found",
                "У цьому слоті розкладу немає запису.");
        }

        return new ScheduleResult(
            true,
            null,
            "Запис прибрано з розкладу.",
            null);
    }

    public ScheduleResult Clear(Guid userId)
    {
        if (!storage.ClearSchedule(userId))
        {
            return Fail(
                "save_failed",
                "Не вдалося очистити розклад. Розклад не змінено.");
        }

        return new ScheduleResult(
            true,
            null,
            "Розклад очищено.",
            null);
    }

    public IReadOnlyList<ScheduleEntryDto> GetForUser(Guid userId)
    {
        return storage.GetScheduleEntries(userId)
            .OrderBy(e => ((int)e.Day + 6) % 7)
            .ThenBy(e => e.Meal)
            .Select(ToDto)
            .ToList();
    }

    public IReadOnlyCollection<ShoppingIngredient> GetIngredients(Guid userId)
    {
        return storage.GetScheduleEntries(userId)
            .SelectMany(entry => entry.Recipe.Ingredients)
            .Select(i => new ShoppingIngredient(i.Name, i.Quantity, i.Unit))
            .ToList();
    }

    private static bool TryParseName<T>(string? text, out T value)
        where T : struct, Enum
    {
        value = default;
        var name = text?.Trim();

        return !string.IsNullOrEmpty(name)
            && Enum.GetNames<T>().Any(n =>
                string.Equals(n, name, StringComparison.OrdinalIgnoreCase))
            && Enum.TryParse(name, ignoreCase: true, out value);
    }

    private static ScheduleEntryDto ToDto(ScheduleEntry entry)
    {
        return new ScheduleEntryDto(
            entry.Day.ToString(),
            entry.Meal.ToString(),
            entry.Recipe.Id,
            entry.Recipe.Name);
    }

    private static ScheduleResult Fail(string code, string message)
    {
        return new ScheduleResult(false, code, message, null);
    }
}