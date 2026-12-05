using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using EnergyAccounting.Api.Contracts;
using Microsoft.AspNetCore.Mvc.Testing;

namespace EnergyAccounting.Tests;

public class ScheduleClearEndpointsTests
{
    private static HttpClient CreateClient(
        WebApplicationFactory<Program> factory)
    {
        return factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false,
                HandleCookies = true
            });
    }

    private static async Task Login(HttpClient client, string email)
    {
        const string password = "Test12345";

        var register = await client.PostAsJsonAsync(
            "/api/auth/register",
            new RegisterRequest(email, password));

        register.EnsureSuccessStatusCode();

        var login = await client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest(email, password));

        login.EnsureSuccessStatusCode();
    }

    private static async Task<Guid> CreateRecipe(
        HttpClient client, string name, string ingredient)
    {
        var response = await client.PostAsJsonAsync(
            "/api/recipes",
            new CreateRecipeRequest(name, new List<IngredientRequest>
            {
                new IngredientRequest(ingredient, 1m, "шт")
            }));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        return json.GetProperty("id").GetGuid();
    }

    private static async Task AddToSchedule(
        HttpClient client, string day, string meal, Guid recipeId)
    {
        var response = await client.PostAsJsonAsync(
            "/api/schedule",
            new AddScheduleEntryRequest(day, meal, recipeId));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    private static async Task<int> CountScheduleEntries(HttpClient client)
    {
        var response = await client.GetAsync("/api/schedule");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        return json.GetArrayLength();
    }

    [Fact]
    public async Task DeleteSchedule_WithoutLogin_Returns401()
    {
        using var factory = new TestAppFactory();
        using var client = CreateClient(factory);

        var response = await client.DeleteAsync("/api/schedule");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task DeleteSchedule_FilledSchedule_Returns204AndScheduleIsEmpty()
    {
        using var factory = new TestAppFactory();
        using var client = CreateClient(factory);
        await Login(client, "clear-filled@example.com");
        var omelette = await CreateRecipe(client, "Омлет", "Яйця");
        await AddToSchedule(client, "Monday", "Breakfast", omelette);
        await AddToSchedule(client, "Tuesday", "Dinner", omelette);

        var response = await client.DeleteAsync("/api/schedule");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(0, await CountScheduleEntries(client));
    }

    [Fact]
    public async Task DeleteSchedule_EmptySchedule_Returns204()
    {
        using var factory = new TestAppFactory();
        using var client = CreateClient(factory);
        await Login(client, "clear-empty@example.com");

        var response = await client.DeleteAsync("/api/schedule");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(0, await CountScheduleEntries(client));
    }

    [Fact]
    public async Task DeleteSchedule_OtherUsersSchedule_IsNotTouched()
    {
        using var factory = new TestAppFactory();
        using var owner = CreateClient(factory);
        using var stranger = CreateClient(factory);
        await Login(owner, "clear-owner@example.com");
        await Login(stranger, "clear-stranger@example.com");
        var omelette = await CreateRecipe(owner, "Омлет", "Яйця");
        await AddToSchedule(owner, "Monday", "Breakfast", omelette);

        var response = await stranger.DeleteAsync("/api/schedule");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(1, await CountScheduleEntries(owner));
    }

    [Fact]
    public async Task DeleteSchedule_RecipesStayAndShoppingListIsEmpty()
    {
        using var factory = new TestAppFactory();
        using var client = CreateClient(factory);
        await Login(client, "clear-shopping@example.com");
        var omelette = await CreateRecipe(client, "Омлет", "Яйця");
        await AddToSchedule(client, "Monday", "Breakfast", omelette);

        var response = await client.DeleteAsync("/api/schedule");
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var shopping = await client.GetAsync("/api/shopping-list");
        Assert.Equal(HttpStatusCode.BadRequest, shopping.StatusCode);

        var list = await shopping.Content
            .ReadFromJsonAsync<ShoppingListResult>();
        Assert.NotNull(list);
        Assert.False(list.Success);
        Assert.Empty(list.Items);

        var recipes = await client.GetFromJsonAsync<JsonElement>(
            "/api/recipes");
        Assert.Equal(1, recipes.GetArrayLength());
    }

    [Fact]
    public async Task DeleteSchedule_ThenRecipeCanBeDeleted()
    {
        using var factory = new TestAppFactory();
        using var client = CreateClient(factory);
        await Login(client, "clear-recipe@example.com");
        var omelette = await CreateRecipe(client, "Омлет", "Яйця");
        await AddToSchedule(client, "Monday", "Breakfast", omelette);

        var blocked = await client.DeleteAsync($"/api/recipes/{omelette}");
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);

        await client.DeleteAsync("/api/schedule");

        var allowed = await client.DeleteAsync($"/api/recipes/{omelette}");
        Assert.Equal(HttpStatusCode.NoContent, allowed.StatusCode);
    }
}
