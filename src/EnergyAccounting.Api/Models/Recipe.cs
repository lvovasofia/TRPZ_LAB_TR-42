namespace EnergyAccounting.Api.Models;

public class Recipe
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public Guid OwnerId { get; init; }

    public string Name { get; set; } = string.Empty;

    public List<Ingredient> Ingredients { get; init; } = new();

    // Редагування рецепта (S2, A2): нова назва й повна заміна складу.
    // Копія списку потрібна, бо переданий список може бути тим самим,
    // що й Ingredients, а Clear() його спорожнив би.
    public void Update(string name, IEnumerable<Ingredient> ingredients)
    {
        var replacement = ingredients.ToList();

        Name = name;
        Ingredients.Clear();
        Ingredients.AddRange(replacement);
    }
}
