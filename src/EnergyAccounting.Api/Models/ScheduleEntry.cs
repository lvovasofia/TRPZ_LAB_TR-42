namespace EnergyAccounting.Api.Models;

public class ScheduleEntry
{
    public int Id { get; set; }

    public Guid UserId { get; set; }

    public DayOfWeek Day { get; init; }
    public MealType Meal { get; init; }

    public Guid RecipeId { get; set; }

    public Recipe Recipe { get; init; } = null!;
}