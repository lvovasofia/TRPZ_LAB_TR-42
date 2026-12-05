// S3-1 (#48): характеризаційні тести сторінки recipes.html —
// перегляд, створення, редагування й видалення рецептів.

import { test } from "node:test";
import assert from "node:assert/strict";
import {
    openPage, reply, submit, click, type, buttonByText,
} from "./helpers.js";

const OMELETTE_ID = "11111111-1111-1111-1111-111111111111";
const SALAD_ID = "22222222-2222-2222-2222-222222222222";

const recipes = [
    {
        id: OMELETTE_ID,
        name: "Омлет",
        ingredients: [{ name: "Яйця", quantity: 2, unit: "шт" }],
    },
    {
        id: SALAD_ID,
        name: "Салат",
        ingredients: [{ name: "Огірок", quantity: 1.5, unit: "шт" }],
    },
];

function recipeBlock(page, name) {
    return page.$$("#recipeList .recipe")
        .find((block) => block.querySelector("h3").textContent === name);
}

function fillIngredient(page, index, name, quantity, unit) {
    const row = page.$$("#ingredientRows .ingredient-row")[index];
    type(row.querySelector(".ing-name"), name);
    type(row.querySelector(".ing-quantity"), quantity);
    type(row.querySelector(".ing-unit"), unit);
}

test("завантаження: GET /api/recipes і показ довідника", async () => {
    const page = await openPage("recipes.html", {
        routes: { "GET /api/recipes": reply(200, recipes) },
    });

    const [call] = page.take();
    assert.equal(call.method, "GET");
    assert.equal(call.path, "/api/recipes");
    assert.equal(call.credentials, "same-origin");

    assert.deepEqual(
        page.$$("#recipeList h3").map((h) => h.textContent), ["Омлет", "Салат"]);
    assert.equal(recipeBlock(page, "Омлет").querySelector("li").textContent, "Яйця — 2 шт");
    assert.equal(recipeBlock(page, "Салат").querySelector("li").textContent, "Огірок — 1.5 шт");
    page.close();
});

test("завантаження: порожній довідник", async () => {
    const page = await openPage("recipes.html", {
        routes: { "GET /api/recipes": reply(200, []) },
    });

    assert.equal(page.$("#recipeList").textContent, "Довідник порожній.");
    page.close();
});

test("завантаження: без входу — 401", async () => {
    const page = await openPage("recipes.html", {
        routes: { "GET /api/recipes": reply(401) },
    });

    assert.equal(page.$("#recipeList").textContent, "Спочатку увійдіть у систему.");
    page.close();
});

test("створення: POST /api/recipes з назвою й інгредієнтами", async () => {
    const page = await openPage("recipes.html", {
        routes: {
            "GET /api/recipes": [reply(200, []), reply(200, recipes)],
            "POST /api/recipes": reply(201, recipes[0]),
        },
    });
    page.take();

    type(page.$("#recipeName"), "Омлет");
    fillIngredient(page, 0, "Яйця", "2,5", "шт");
    await submit(page.$("#recipeForm"));

    const [create, reload] = page.take();
    assert.equal(create.method, "POST");
    assert.equal(create.path, "/api/recipes");
    assert.equal(create.credentials, "same-origin");
    assert.equal(create.headers["content-type"], "application/json");
    assert.deepEqual(create.body, {
        name: "Омлет",
        ingredients: [{ name: "Яйця", quantity: 2.5, unit: "шт" }],
    });

    assert.equal(reload.method, "GET");
    assert.equal(reload.path, "/api/recipes");
    assert.equal(page.$("#message").textContent, "Рецепт успішно створено.");
    assert.equal(page.$("#message").className, "success");
    assert.equal(page.$("#recipeName").value, "");
    assert.equal(page.$$("#recipeList h3").length, 2);
    page.close();
});

test("створення: відмова сервера (409) — повідомлення, форма не очищується", async () => {
    const page = await openPage("recipes.html", {
        routes: {
            "GET /api/recipes": reply(200, recipes),
            "POST /api/recipes": reply(409, {
                code: "name_taken",
                message: "Рецепт із такою назвою вже є у вашому довіднику.",
            }),
        },
    });
    page.take();

    type(page.$("#recipeName"), "Омлет");
    fillIngredient(page, 0, "Яйця", "2", "шт");
    await submit(page.$("#recipeForm"));

    assert.equal(page.take().length, 1);
    assert.equal(page.$("#message").textContent,
        "Рецепт із такою назвою вже є у вашому довіднику.");
    assert.equal(page.$("#message").className, "error");
    assert.equal(page.$("#recipeName").value, "Омлет");
    page.close();
});

test("збереження: без входу — 401", async () => {
    const page = await openPage("recipes.html", {
        routes: {
            "GET /api/recipes": reply(200, []),
            "POST /api/recipes": reply(401),
        },
    });

    type(page.$("#recipeName"), "Омлет");
    fillIngredient(page, 0, "Яйця", "2", "шт");
    await submit(page.$("#recipeForm"));

    assert.equal(page.$("#message").textContent, "Спочатку увійдіть у систему.");
    assert.equal(page.$("#message").className, "error");
    page.close();
});

test("редагування: форма заповнюється, PUT /api/recipes/{id}", async () => {
    const updated = {
        id: OMELETTE_ID,
        name: "Омлет з сиром",
        ingredients: [
            { name: "Яйця", quantity: 3, unit: "шт" },
            { name: "Сир", quantity: 50, unit: "г" },
        ],
    };

    const page = await openPage("recipes.html", {
        routes: {
            "GET /api/recipes": [reply(200, recipes), reply(200, [updated, recipes[1]])],
            [`PUT /api/recipes/${OMELETTE_ID}`]: reply(200, updated),
        },
    });
    page.take();

    await click(buttonByText(recipeBlock(page, "Омлет"), "Редагувати"));

    assert.equal(page.$("#formTitle").textContent, "Редагування рецепта");
    assert.equal(page.$("#saveButton").textContent, "Зберегти зміни");
    assert.equal(page.$("#cancelButton").hidden, false);
    assert.equal(page.$("#recipeName").value, "Омлет");
    assert.equal(page.$(".ing-name").value, "Яйця");
    assert.equal(page.$(".ing-quantity").value, "2");
    assert.equal(page.$(".ing-unit").value, "шт");

    type(page.$("#recipeName"), "Омлет з сиром");
    fillIngredient(page, 0, "Яйця", "3", "шт");
    await click(page.$("#addIngredient"));
    fillIngredient(page, 1, "Сир", "50", "г");
    await submit(page.$("#recipeForm"));

    const [put, reload] = page.take();
    assert.equal(put.method, "PUT");
    assert.equal(put.path, `/api/recipes/${OMELETTE_ID}`);
    assert.equal(put.credentials, "same-origin");
    assert.equal(put.headers["content-type"], "application/json");
    assert.deepEqual(put.body, {
        name: "Омлет з сиром",
        ingredients: [
            { name: "Яйця", quantity: 3, unit: "шт" },
            { name: "Сир", quantity: 50, unit: "г" },
        ],
    });
    assert.equal(reload.path, "/api/recipes");

    assert.equal(page.$("#message").textContent, "Рецепт успішно оновлено.");
    assert.equal(page.$("#formTitle").textContent, "Новий рецепт");
    assert.equal(page.$("#cancelButton").hidden, true);
    assert.ok(recipeBlock(page, "Омлет з сиром"));
    page.close();
});

test("редагування: відмова (400) — повідомлення, режим редагування лишається", async () => {
    const page = await openPage("recipes.html", {
        routes: {
            "GET /api/recipes": reply(200, recipes),
            [`PUT /api/recipes/${OMELETTE_ID}`]: reply(400, {
                code: "invalid_ingredient",
                message: "Інгредієнт №1: кількість має бути більшою за нуль.",
            }),
        },
    });
    page.take();

    await click(buttonByText(recipeBlock(page, "Омлет"), "Редагувати"));
    fillIngredient(page, 0, "Яйця", "0", "шт");
    await submit(page.$("#recipeForm"));

    assert.equal(page.$("#message").textContent,
        "Інгредієнт №1: кількість має бути більшою за нуль.");
    assert.equal(page.$("#message").className, "error");
    assert.equal(page.$("#formTitle").textContent, "Редагування рецепта");
    page.close();
});

test("редагування: «Скасувати» повертає форму без запитів", async () => {
    const page = await openPage("recipes.html", {
        routes: { "GET /api/recipes": reply(200, recipes) },
    });
    page.take();

    await click(buttonByText(recipeBlock(page, "Салат"), "Редагувати"));
    await click(page.$("#cancelButton"));

    assert.equal(page.take().length, 0);
    assert.equal(page.$("#formTitle").textContent, "Новий рецепт");
    assert.equal(page.$("#recipeName").value, "");
    page.close();
});

test("видалення: підтвердження, DELETE /api/recipes/{id} → 204", async () => {
    const page = await openPage("recipes.html", {
        routes: {
            "GET /api/recipes": [reply(200, recipes), reply(200, [recipes[1]])],
            [`DELETE /api/recipes/${OMELETTE_ID}`]: reply(204),
        },
    });
    page.take();

    await click(buttonByText(recipeBlock(page, "Омлет"), "Видалити"));

    assert.deepEqual(page.confirms, ["Видалити рецепт «Омлет»?"]);
    const [del, reload] = page.take();
    assert.equal(del.method, "DELETE");
    assert.equal(del.path, `/api/recipes/${OMELETTE_ID}`);
    assert.equal(del.credentials, "same-origin");
    assert.equal(del.body, undefined);
    assert.equal(reload.path, "/api/recipes");

    assert.equal(page.$("#deleteMessage").textContent, "Рецепт успішно видалено.");
    assert.equal(page.$("#deleteMessage").className, "success");
    assert.deepEqual(page.$$("#recipeList h3").map((h) => h.textContent), ["Салат"]);
    page.close();
});

test("видалення: рецепт у розкладі (409) — повідомлення сервера", async () => {
    const page = await openPage("recipes.html", {
        routes: {
            "GET /api/recipes": reply(200, recipes),
            [`DELETE /api/recipes/${OMELETTE_ID}`]: reply(409, {
                code: "recipe_in_use",
                message: "Рецепт використовується в розкладі.",
            }),
        },
    });
    page.take();

    await click(buttonByText(recipeBlock(page, "Омлет"), "Видалити"));

    assert.equal(page.$("#deleteMessage").textContent, "Рецепт використовується в розкладі.");
    assert.equal(page.$("#deleteMessage").className, "error");
    assert.equal(page.$$("#recipeList h3").length, 2);
    page.close();
});

test("видалення: без входу — 401", async () => {
    const page = await openPage("recipes.html", {
        routes: {
            "GET /api/recipes": reply(200, recipes),
            [`DELETE /api/recipes/${OMELETTE_ID}`]: reply(401),
        },
    });

    await click(buttonByText(recipeBlock(page, "Омлет"), "Видалити"));

    assert.equal(page.$("#deleteMessage").textContent, "Спочатку увійдіть у систему.");
    assert.equal(page.$("#deleteMessage").className, "error");
    page.close();
});

test("видалення: «Скасувати» в підтвердженні — запиту немає", async () => {
    const page = await openPage("recipes.html", {
        routes: { "GET /api/recipes": reply(200, recipes) },
        confirmAnswer: false,
    });
    page.take();

    await click(buttonByText(recipeBlock(page, "Омлет"), "Видалити"));

    assert.equal(page.take().length, 0);
    assert.equal(page.$$("#recipeList h3").length, 2);
    page.close();
});