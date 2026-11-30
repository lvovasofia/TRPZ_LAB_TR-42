namespace EnergyAccounting.Api.Models;

public class Recipe
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public Guid OwnerId { get; init; }

    public string Name { get; init; } = string.Empty;

    public List<Ingredient> Ingredients { get; init; } = new();
}