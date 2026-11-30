namespace EnergyAccounting.Api.Models;

public class Ingredient
{
    public int Id { get; set; }

    public Guid RecipeId { get; set; }

    public string Name { get; init; } = string.Empty;
    public decimal Quantity { get; init; }
    public string Unit { get; init; } = string.Empty;
}