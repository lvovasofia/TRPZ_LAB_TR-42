namespace EnergyAccounting.Api.Models;

public class WeeklySchedule
{
    private readonly List<ScheduleEntry> _entries = new();

    public Guid UserId { get; init; }
    public IReadOnlyList<ScheduleEntry> Entries => _entries;

    public bool IsSlotAvailable(DayOfWeek day, MealType meal) =>
        !_entries.Any(e => e.Day == day && e.Meal == meal);

    public void AddEntry(DayOfWeek day, MealType meal, Recipe recipe) =>
        _entries.Add(new ScheduleEntry
        {
            UserId = UserId,
            Day = day,
            Meal = meal,
            RecipeId = recipe.Id,
            Recipe = recipe
        });

    public bool RemoveEntry(DayOfWeek day, MealType meal) =>
        _entries.RemoveAll(e => e.Day == day && e.Meal == meal) > 0;

    public void Clear() => _entries.Clear();
}