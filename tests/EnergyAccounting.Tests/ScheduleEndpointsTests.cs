using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using EnergyAccounting.Api.Contracts;
using Microsoft.AspNetCore.Mvc.Testing;

namespace EnergyAccounting.Tests;

public class ScheduleEndpointsTests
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

    private static async Task<JsonElement> GetSchedule(HttpClient client)
    {
        var response = await client.GetAsync("/api/schedule");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    [Fact]
    public async Task Delete_WithoutLogin_Returns401()
    {
        using var factory = new TestAppFactory();
        using var client = CreateClient(factory);

        var response = await client.DeleteAsync(
            "/api/schedule/Monday/Breakfast");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Delete_FilledSlot_Returns204AndEntryDisappears()
    {
        using var factory = new TestAppFactory();
        using var client = CreateClient(factory);
        await Login(client, "remove-entry@example.com");
        var omelette = await CreateRecipe(client, "Омлет", "Яйця");
        await AddToSchedule(client, "Monday", "Breakfast", omelette);
        await AddToSchedule(client, "Monday", "Dinner", omelette);

        var response = await client.DeleteAsync(
            "/api/schedule/Monday/Breakfast");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var schedule = await GetSchedule(client);
        Assert.Equal(1, schedule.GetArrayLength());
        Assert.Equal("Dinner", schedule[0].GetProperty("meal").GetString());
    }

    [Fact]
    public async Task Delete_EmptySlot_Returns404EntryNotFound()
    {
        using var factory = new TestAppFactory();
        using var client = CreateClient(factory);
        await Login(client, "remove-empty@example.com");

        var response = await client.DeleteAsync(
            "/api/schedule/Monday/Breakfast");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        var error = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(
            "entry_not_found", error.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(
            error.GetProperty("message").GetString()));
    }

    [Theory]
    [InlineData("Ponedilok", "Breakfast", "invalid_day")]
    [InlineData("8", "Breakfast", "invalid_day")]
    [InlineData("Monday", "Supper", "invalid_meal")]
    public async Task Delete_InvalidDayOrMeal_Returns400AndScheduleUnchanged(
        string day, string meal, string expectedCode)
    {
        using var factory = new TestAppFactory();
        using var client = CreateClient(factory);
        await Login(client, "remove-invalid@example.com");
        var omelette = await CreateRecipe(client, "Омлет", "Яйця");
        await AddToSchedule(client, "Monday", "Breakfast", omelette);

        var response = await client.DeleteAsync(
            $"/api/schedule/{day}/{meal}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var error = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(expectedCode, error.GetProperty("code").GetString());

        var schedule = await GetSchedule(client);
        Assert.Equal(1, schedule.GetArrayLength());
    }

    [Fact]
    public async Task Delete_OtherUsersEntry_Returns404AndTheirScheduleUnchanged()
    {
        using var factory = new TestAppFactory();
        using var owner = CreateClient(factory);
        using var stranger = CreateClient(factory);
        await Login(owner, "remove-owner@example.com");
        await Login(stranger, "remove-stranger@example.com");
        var omelette = await CreateRecipe(owner, "Омлет", "Яйця");
        await AddToSchedule(owner, "Monday", "Breakfast", omelette);

        var response = await stranger.DeleteAsync(
            "/api/schedule/Monday/Breakfast");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        var schedule = await GetSchedule(owner);
        Assert.Equal(1, schedule.GetArrayLength());
    }

    [Fact]
    public async Task Delete_ShoppingListLosesRemovedDishIngredients()
    {
        using var factory = new TestAppFactory();
        using var client = CreateClient(factory);
        await Login(client, "remove-shopping@example.com");
        var omelette = await CreateRecipe(client, "Омлет", "Яйця");
        var salad = await CreateRecipe(client, "Салат", "Огірок");
        await AddToSchedule(client, "Monday", "Breakfast", omelette);
        await AddToSchedule(client, "Monday", "Lunch", salad);

        var response = await client.DeleteAsync(
            "/api/schedule/Monday/Breakfast");
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var list = await client.GetFromJsonAsync<ShoppingListResult>(
            "/api/shopping-list");

        Assert.NotNull(list);
        var item = Assert.Single(list.Items);
        Assert.Equal("Огірок", item.Name);
        Assert.DoesNotContain(list.Items, i => i.Name == "Яйця");
    }
}