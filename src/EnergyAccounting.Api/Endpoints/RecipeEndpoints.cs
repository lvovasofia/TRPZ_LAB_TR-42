using System.Security.Claims;
using System.Text.Json;
using EnergyAccounting.Api.Contracts;
using EnergyAccounting.Api.Services;

namespace EnergyAccounting.Api.Endpoints;

public static class RecipeEndpoints
{
    public static void MapRecipeEndpoints(this WebApplication app)
    {
        // UC-03: створити рецепт.
        app.MapPost("/api/recipes",
            async Task<IResult> (HttpContext context, RecipeService recipes) =>
        {
            if (!TryGetUserId(context.User, out var userId))
            {
                return Results.Unauthorized();
            }

            CreateRecipeRequest? request;

            try
            {
                request = await context.Request
                    .ReadFromJsonAsync<CreateRecipeRequest>();
            }
            catch (Exception ex) when (
                ex is JsonException ||
                ex is InvalidOperationException ||
                ex is BadHttpRequestException)
            {
                return Error(
                    400,
                    "invalid_request",
                    "Некоректні дані рецепта. Перевірте назву та кількість інгредієнтів.");
            }

            if (request is null)
            {
                return Error(
                    400,
                    "invalid_request",
                    "Порожній запит.");
            }

            var result = recipes.Create(
                userId, request.Name, request.Ingredients);

            if (result.Success)
            {
                return Results.Created(
                    $"/api/recipes/{result.Recipe!.Id}",
                    result.Recipe);
            }

            var status = result.Code == "name_taken" ? 409 : 400;

            return Error(status, result.Code!, result.Message);
        })
        .RequireAuthorization();

        // UC-04: довідник рецептів.
        app.MapGet("/api/recipes",
            (HttpContext context, RecipeService recipes) =>
        {
            if (!TryGetUserId(context.User, out var userId))
            {
                return Results.Unauthorized();
            }

            return Results.Ok(recipes.GetAll(userId));
        })
        .RequireAuthorization();

        // Редагування рецепта: 200 / 400 / 404 / 409.
        // Тіло запиту таке саме, як у POST /api/recipes.
        app.MapPut("/api/recipes/{id:guid}",
            async Task<IResult> (
                Guid id, HttpContext context, RecipeService recipes) =>
        {
            if (!TryGetUserId(context.User, out var userId))
            {
                return Results.Unauthorized();
            }

            CreateRecipeRequest? request;

            try
            {
                request = await context.Request
                    .ReadFromJsonAsync<CreateRecipeRequest>();
            }
            catch (Exception ex) when (
                ex is JsonException ||
                ex is InvalidOperationException ||
                ex is BadHttpRequestException)
            {
                return Error(
                    400,
                    "invalid_request",
                    "Некоректні дані рецепта. Перевірте назву та кількість інгредієнтів.");
            }

            if (request is null)
            {
                return Error(400, "invalid_request", "Порожній запит.");
            }

            var result = recipes.Update(
                userId, id, request.Name, request.Ingredients);

            if (result.Success)
            {
                return Results.Ok(result.Recipe);
            }

            var status = result.Code switch
            {
                "recipe_not_found" => 404,
                "name_taken" => 409,
                "save_failed" => 500,
                _ => 400
            };

            return Error(status, result.Code!, result.Message);
        })
        .RequireAuthorization();

        // Видалення рецепта: 204 / 409 recipe_in_use / 404.
        app.MapDelete("/api/recipes/{id:guid}",
            (Guid id, HttpContext context, RecipeService recipes) =>
        {
            if (!TryGetUserId(context.User, out var userId))
            {
                return Results.Unauthorized();
            }

            var result = recipes.Delete(userId, id);

            if (result.Success)
            {
                return Results.NoContent();
            }

            var status = result.Code == "recipe_in_use" ? 409 : 404;

            return Error(status, result.Code!, result.Message);
        })
        .RequireAuthorization();
    }

    private static bool TryGetUserId(ClaimsPrincipal user, out Guid userId)
    {
        return Guid.TryParse(
            user.FindFirst(ClaimTypes.NameIdentifier)?.Value,
            out userId);
    }

    private static IResult Error(int status, string code, string message)
    {
        return Results.Json(new { code, message }, statusCode: status);
    }
}
