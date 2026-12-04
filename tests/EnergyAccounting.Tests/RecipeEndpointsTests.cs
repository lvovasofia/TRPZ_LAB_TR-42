using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using EnergyAccounting.Api.Contracts;
using Microsoft.AspNetCore.Mvc.Testing;

namespace EnergyAccounting.Tests;

public class RecipeEndpointsTests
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

    private static CreateRecipeRequest Borsch(string name = "Борщ") =>
        new(name, new List<IngredientRequest>
        {
            new IngredientRequest("Буряк", 2m, "шт"),
            new IngredientRequest("Вода", 1.5m, "л")
        });

    private static StringContent Json(string text) =>
        new(text, Encoding.UTF8, "application/json");

    private static async Task<JsonElement> ReadJson(
        HttpResponseMessage response)
    {
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    [Fact]
    public async Task Post_WithoutLogin_Returns401()
    {
        using var factory = new TestAppFactory();
        using var client = CreateClient(factory);

        var response = await client.PostAsJsonAsync(
            "/api/recipes", Borsch());

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Get_WithoutLogin_Returns401()
    {
        using var factory = new TestAppFactory();
        using var client = CreateClient(factory);

        var response = await client.GetAsync("/api/recipes");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Get_NewUser_ReturnsEmptyList()
    {
        using var factory = new TestAppFactory();
        using var client = CreateClient(factory);
        await Login(client, "empty-recipes@example.com");

        var response = await client.GetAsync("/api/recipes");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await ReadJson(response);
        Assert.Equal(0, body.GetArrayLength());
    }

    [Fact]
    public async Task Post_ValidRecipe_Returns201AndAppearsInCatalog()
    {
        using var factory = new TestAppFactory();
        using var client = CreateClient(factory);
        await Login(client, "create-recipe@example.com");

        var response = await client.PostAsJsonAsync(
            "/api/recipes", Borsch());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var list = await ReadJson(
            await client.GetAsync("/api/recipes"));

        Assert.Equal(1, list.GetArrayLength());
        Assert.Equal("Борщ", list[0].GetProperty("name").GetString());
        Assert.Equal(
            2, list[0].GetProperty("ingredients").GetArrayLength());
    }

    [Fact]
    public async Task Post_DuplicateName_Returns409AndCatalogIsUnchanged()
    {
        using var factory = new TestAppFactory();
        using var client = CreateClient(factory);
        await Login(client, "duplicate-recipe@example.com");

        await client.PostAsJsonAsync("/api/recipes", Borsch());

        var response = await client.PostAsJsonAsync(
            "/api/recipes", Borsch("борщ"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);

        var error = await ReadJson(response);
        Assert.Equal("name_taken", error.GetProperty("code").GetString());
        Assert.False(
            string.IsNullOrWhiteSpace(
                error.GetProperty("message").GetString()));

        var list = await ReadJson(
            await client.GetAsync("/api/recipes"));
        Assert.Equal(1, list.GetArrayLength());
    }

    [Fact]
    public async Task Post_ZeroQuantity_Returns400AndCatalogIsUnchanged()
    {
        using var factory = new TestAppFactory();
        using var client = CreateClient(factory);
        await Login(client, "zero-quantity@example.com");

        var request = new CreateRecipeRequest(
            "Омлет",
            new List<IngredientRequest>
            {
                new IngredientRequest("Яйце", 0m, "шт")
            });

        var response = await client.PostAsJsonAsync(
            "/api/recipes", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var error = await ReadJson(response);
        Assert.Equal(
            "invalid_ingredient", error.GetProperty("code").GetString());

        var list = await ReadJson(
            await client.GetAsync("/api/recipes"));
        Assert.Equal(0, list.GetArrayLength());
    }

    [Fact]
    public async Task Post_EmptyName_Returns400()
    {
        using var factory = new TestAppFactory();
        using var client = CreateClient(factory);
        await Login(client, "empty-name@example.com");

        var response = await client.PostAsJsonAsync(
            "/api/recipes", Borsch("   "));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var error = await ReadJson(response);
        Assert.Equal("name_empty", error.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Post_NoIngredients_Returns400()
    {
        using var factory = new TestAppFactory();
        using var client = CreateClient(factory);
        await Login(client, "no-ingredients@example.com");

        var response = await client.PostAsJsonAsync(
            "/api/recipes",
            new CreateRecipeRequest(
                "Порожній", new List<IngredientRequest>()));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var error = await ReadJson(response);
        Assert.Equal(
            "no_ingredients", error.GetProperty("code").GetString());
    }

    [Theory]
    [InlineData("{ це не json")]
    [InlineData("")]
    [InlineData("{\"name\":\"Борщ\",\"ingredients\":[{\"name\":\"Буряк\",\"quantity\":\"багато\",\"unit\":\"кг\"}]}")]
    [InlineData("{\"name\":123,\"ingredients\":\"текст\"}")]
    public async Task Post_MalformedBody_Returns400WithMessage(string body)
    {
        using var factory = new TestAppFactory();
        using var client = CreateClient(factory);
        await Login(
            client, $"malformed-{Guid.NewGuid():N}@example.com");

        var response = await client.PostAsync(
            "/api/recipes", Json(body));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var error = await ReadJson(response);
        Assert.Equal(
            "invalid_request", error.GetProperty("code").GetString());

        var list = await ReadJson(
            await client.GetAsync("/api/recipes"));
        Assert.Equal(0, list.GetArrayLength());
    }

    [Fact]
    public async Task Get_ReturnsOnlyOwnRecipes()
    {
        using var factory = new TestAppFactory();
        using var first = CreateClient(factory);
        using var second = CreateClient(factory);

        await Login(first, "owner-one@example.com");
        await Login(second, "owner-two@example.com");

        await first.PostAsJsonAsync("/api/recipes", Borsch("Борщ"));
        await second.PostAsJsonAsync("/api/recipes", Borsch("Омлет"));

        var list = await ReadJson(await first.GetAsync("/api/recipes"));

        Assert.Equal(1, list.GetArrayLength());
        Assert.Equal("Борщ", list[0].GetProperty("name").GetString());
    }

    private static async Task<Guid> CreateRecipe(
        HttpClient client, string name)
    {
        var response = await client.PostAsJsonAsync(
            "/api/recipes", Borsch(name));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var json = await ReadJson(response);
        return json.GetProperty("id").GetGuid();
    }

    [Fact]
    public async Task Delete_WithoutLogin_Returns401()
    {
        using var factory = new TestAppFactory();
        using var client = CreateClient(factory);

        var response = await client.DeleteAsync(
            $"/api/recipes/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Delete_OwnRecipeNotInSchedule_Returns204AndRemovesIt()
    {
        using var factory = new TestAppFactory();
        using var client = CreateClient(factory);
        await Login(client, "delete-ok@example.com");
        var id = await CreateRecipe(client, "Салат");

        var response = await client.DeleteAsync($"/api/recipes/{id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var list = await ReadJson(await client.GetAsync("/api/recipes"));
        Assert.Equal(0, list.GetArrayLength());
    }

    [Fact]
    public async Task Delete_RecipeInSchedule_Returns409AndKeepsData()
    {
        using var factory = new TestAppFactory();
        using var client = CreateClient(factory);
        await Login(client, "delete-in-use@example.com");
        var id = await CreateRecipe(client, "Омлет");

        var add = await client.PostAsJsonAsync(
            "/api/schedule",
            new AddScheduleEntryRequest("Monday", "Breakfast", id));
        Assert.Equal(HttpStatusCode.Created, add.StatusCode);

        var response = await client.DeleteAsync($"/api/recipes/{id}");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);

        var json = await ReadJson(response);
        Assert.Equal("recipe_in_use", json.GetProperty("code").GetString());
        Assert.Equal(
            "Рецепт використовується в розкладі",
            json.GetProperty("message").GetString());

        var list = await ReadJson(await client.GetAsync("/api/recipes"));
        Assert.Equal(1, list.GetArrayLength());
    }

    [Fact]
    public async Task Delete_UnknownId_Returns404()
    {
        using var factory = new TestAppFactory();
        using var client = CreateClient(factory);
        await Login(client, "delete-unknown@example.com");
        await CreateRecipe(client, "Борщ");

        var response = await client.DeleteAsync(
            $"/api/recipes/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        var json = await ReadJson(response);
        Assert.Equal(
            "recipe_not_found", json.GetProperty("code").GetString());

        var list = await ReadJson(await client.GetAsync("/api/recipes"));
        Assert.Equal(1, list.GetArrayLength());
    }

    [Fact]
    public async Task Delete_ForeignRecipe_Returns404AndKeepsOwnersData()
    {
        using var factory = new TestAppFactory();
        using var owner = CreateClient(factory);
        using var other = CreateClient(factory);
        await Login(owner, "delete-owner@example.com");
        await Login(other, "delete-other@example.com");
        var id = await CreateRecipe(owner, "Борщ");

        var response = await other.DeleteAsync($"/api/recipes/{id}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        var list = await ReadJson(await owner.GetAsync("/api/recipes"));
        Assert.Equal(1, list.GetArrayLength());
    }

    private static async Task<HttpResponseMessage> PutRecipe(
        HttpClient client, Guid id, CreateRecipeRequest request)
    {
        return await client.PutAsJsonAsync($"/api/recipes/{id}", request);
    }

    private static CreateRecipeRequest CheeseOmelet(string name) =>
        new(name, new List<IngredientRequest>
        {
            new IngredientRequest("Яйця", 3m, "шт"),
            new IngredientRequest("Сир", 50m, "г")
        });

    [Fact]
    public async Task Put_WithoutLogin_Returns401()
    {
        using var factory = new TestAppFactory();
        using var client = CreateClient(factory);

        var response = await PutRecipe(
            client, Guid.NewGuid(), CheeseOmelet("Омлет"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Put_ValidData_Returns200AndChangesRecipe()
    {
        using var factory = new TestAppFactory();
        using var client = CreateClient(factory);
        await Login(client, "put-ok@example.com");
        var id = await CreateRecipe(client, "Омлет");

        var response = await PutRecipe(
            client, id, CheeseOmelet("Омлет з сиром"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await ReadJson(response);
        Assert.Equal(id, json.GetProperty("id").GetGuid());
        Assert.Equal(
            "Омлет з сиром", json.GetProperty("name").GetString());

        var list = await ReadJson(await client.GetAsync("/api/recipes"));
        Assert.Equal(1, list.GetArrayLength());
        Assert.Equal(
            "Омлет з сиром", list[0].GetProperty("name").GetString());
        Assert.Equal(
            "Сир",
            list[0].GetProperty("ingredients")[1]
                .GetProperty("name").GetString());
    }

    [Fact]
    public async Task Put_SameNameChangedIngredients_Returns200()
    {
        using var factory = new TestAppFactory();
        using var client = CreateClient(factory);
        await Login(client, "put-same@example.com");
        var id = await CreateRecipe(client, "Омлет");

        var response = await PutRecipe(client, id, CheeseOmelet("Омлет"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Put_NameTaken_Returns409AndKeepsData()
    {
        using var factory = new TestAppFactory();
        using var client = CreateClient(factory);
        await Login(client, "put-taken@example.com");
        await CreateRecipe(client, "Салат");
        var id = await CreateRecipe(client, "Омлет");

        var response = await PutRecipe(client, id, CheeseOmelet("салат"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);

        var json = await ReadJson(response);
        Assert.Equal("name_taken", json.GetProperty("code").GetString());

        var list = await ReadJson(await client.GetAsync("/api/recipes"));
        var names = list.EnumerateArray()
            .Select(r => r.GetProperty("name").GetString())
            .OrderBy(n => n)
            .ToList();
        Assert.Equal(new[] { "Омлет", "Салат" }, names);
    }

    [Fact]
    public async Task Put_InvalidData_Returns400AndKeepsData()
    {
        using var factory = new TestAppFactory();
        using var client = CreateClient(factory);
        await Login(client, "put-invalid@example.com");
        var id = await CreateRecipe(client, "Омлет");

        var emptyName = await PutRecipe(client, id, CheeseOmelet(""));
        var zeroQuantity = await PutRecipe(
            client,
            id,
            new CreateRecipeRequest(
                "Омлет з сиром",
                new List<IngredientRequest>
                {
                    new IngredientRequest("Яйця", 0m, "шт")
                }));

        Assert.Equal(HttpStatusCode.BadRequest, emptyName.StatusCode);
        Assert.Equal(
            "name_empty",
            (await ReadJson(emptyName)).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, zeroQuantity.StatusCode);
        Assert.Equal(
            "invalid_ingredient",
            (await ReadJson(zeroQuantity)).GetProperty("code").GetString());

        var list = await ReadJson(await client.GetAsync("/api/recipes"));
        Assert.Equal("Омлет", list[0].GetProperty("name").GetString());
        Assert.Equal(
            2, list[0].GetProperty("ingredients").GetArrayLength());
    }

    [Fact]
    public async Task Put_BrokenJson_Returns400()
    {
        using var factory = new TestAppFactory();
        using var client = CreateClient(factory);
        await Login(client, "put-broken@example.com");
        var id = await CreateRecipe(client, "Омлет");

        var response = await client.PutAsync(
            $"/api/recipes/{id}", Json("{ broken"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            "invalid_request",
            (await ReadJson(response)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Put_UnknownId_Returns404()
    {
        using var factory = new TestAppFactory();
        using var client = CreateClient(factory);
        await Login(client, "put-unknown@example.com");

        var response = await PutRecipe(
            client, Guid.NewGuid(), CheeseOmelet("Омлет"));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(
            "recipe_not_found",
            (await ReadJson(response)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Put_ForeignRecipe_Returns404AndKeepsOwnersData()
    {
        using var factory = new TestAppFactory();
        using var owner = CreateClient(factory);
        using var other = CreateClient(factory);
        await Login(owner, "put-owner@example.com");
        await Login(other, "put-other@example.com");
        var id = await CreateRecipe(owner, "Борщ");

        var response = await PutRecipe(other, id, CheeseOmelet("Омлет"));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        var list = await ReadJson(await owner.GetAsync("/api/recipes"));
        Assert.Equal("Борщ", list[0].GetProperty("name").GetString());
    }
}
