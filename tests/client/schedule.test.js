// S3-1 (#48): характеризаційні тести сторінки schedule.html —
// завантаження рецептів і розкладу, додавання та прибирання запису.

import { test } from "node:test";
import assert from "node:assert/strict";
import { openPage, reply, submit, click, buttonByText } from "./helpers.js";

const OMELETTE_ID = "11111111-1111-1111-1111-111111111111";
const SALAD_ID = "22222222-2222-2222-2222-222222222222";

const recipes = [
    { id: OMELETTE_ID, name: "Омлет", ingredients: [] },
    { id: SALAD_ID, name: "Салат", ingredients: [] },
];

const mondayBreakfast = {
    day: "Monday", meal: "Breakfast", recipeId: OMELETTE_ID, recipeName: "Омлет",
};

// Клітинка таблиці розкладу: рядок дня × стовпець прийому їжі.
function cell(page, dayLabel, mealIndex) {
    const row = page.$$("#scheduleTable tr")
        .find((tr) => tr.querySelector("th")?.textContent === dayLabel);
    return row.querySelectorAll("td")[mealIndex];
}

test("завантаження: GET /api/recipes і GET /api/schedule, показ таблиці", async () => {
    const page = await openPage("schedule.html", {
        routes: {
            "GET /api/recipes": reply(200, recipes),
            "GET /api/schedule": reply(200, [mondayBreakfast]),
        },
    });

    const calls = page.take();
    assert.deepEqual(
        calls.map((c) => `${c.method} ${c.path} ${c.credentials}`).sort(),
        ["GET /api/recipes same-origin", "GET /api/schedule same-origin"]);

    assert.deepEqual(
        [...page.$("#recipe").options].map((o) => [o.value, o.textContent]),
        [[OMELETTE_ID, "Омлет"], [SALAD_ID, "Салат"]]);
    assert.equal(page.$("#addButton").disabled, false);

    const filled = cell(page, "Понеділок", 0);
    assert.equal(filled.querySelector("span").textContent, "Омлет");
    assert.ok(buttonByText(filled, "Прибрати"));
    assert.equal(cell(page, "Понеділок", 1).textContent, "—");
    page.close();
});

test("завантаження: порожній довідник — додавання вимкнено", async () => {
    const page = await openPage("schedule.html", {
        routes: {
            "GET /api/recipes": reply(200, []),
            "GET /api/schedule": reply(200, []),
        },
    });

    assert.equal(page.$("#message").textContent, "Довідник порожній. Спочатку створіть рецепт.");
    assert.equal(page.$("#message").className, "error");
    assert.equal(page.$("#addButton").disabled, true);
    page.close();
});

test("завантаження: без входу — 401", async () => {
    const page = await openPage("schedule.html", {
        routes: {
            "GET /api/recipes": reply(401),
            "GET /api/schedule": reply(401),
        },
    });

    assert.equal(page.$("#scheduleTable").textContent, "Спочатку увійдіть у систему.");
    page.close();
});

test("додавання: POST /api/schedule з днем, прийомом їжі й рецептом", async () => {
    const page = await openPage("schedule.html", {
        routes: {
            "GET /api/recipes": reply(200, recipes),
            "GET /api/schedule": [reply(200, []), reply(200, [mondayBreakfast])],
            "POST /api/schedule": reply(201, mondayBreakfast),
        },
    });
    page.take();

    page.$("#day").value = "Monday";
    page.$("#meal").value = "Breakfast";
    page.$("#recipe").value = OMELETTE_ID;
    await submit(page.$("#scheduleForm"));

    const [add, reload] = page.take();
    assert.equal(add.method, "POST");
    assert.equal(add.path, "/api/schedule");
    assert.equal(add.credentials, "same-origin");
    assert.equal(add.headers["content-type"], "application/json");
    assert.deepEqual(add.body, { day: "Monday", meal: "Breakfast", recipeId: OMELETTE_ID });
    assert.equal(reload.path, "/api/schedule");

    assert.equal(page.$("#message").textContent, "Запис додано до розкладу.");
    assert.equal(page.$("#message").className, "success");
    assert.equal(cell(page, "Понеділок", 0).querySelector("span").textContent, "Омлет");
    page.close();
});

test("додавання: слот зайнятий (409) — повідомлення сервера", async () => {
    const page = await openPage("schedule.html", {
        routes: {
            "GET /api/recipes": reply(200, recipes),
            "GET /api/schedule": reply(200, [mondayBreakfast]),
            "POST /api/schedule": reply(409, {
                code: "slot_taken",
                message: "Цей прийом їжі вже заплановано.",
            }),
        },
    });
    page.take();

    page.$("#day").value = "Monday";
    page.$("#meal").value = "Breakfast";
    page.$("#recipe").value = SALAD_ID;
    await submit(page.$("#scheduleForm"));

    assert.equal(page.take().length, 1);
    assert.equal(page.$("#message").textContent, "Цей прийом їжі вже заплановано.");
    assert.equal(page.$("#message").className, "error");
    page.close();
});

test("додавання: без входу — 401", async () => {
    const page = await openPage("schedule.html", {
        routes: {
            "GET /api/recipes": reply(200, recipes),
            "GET /api/schedule": reply(200, []),
            "POST /api/schedule": reply(401),
        },
    });

    await submit(page.$("#scheduleForm"));

    assert.equal(page.$("#message").textContent, "Спочатку увійдіть у систему.");
    assert.equal(page.$("#message").className, "error");
    page.close();
});

test("прибирання: підтвердження, DELETE /api/schedule/{day}/{meal} → 204", async () => {
    const page = await openPage("schedule.html", {
        routes: {
            "GET /api/recipes": reply(200, recipes),
            "GET /api/schedule": [reply(200, [mondayBreakfast]), reply(200, [])],
            "DELETE /api/schedule/Monday/Breakfast": reply(204),
        },
    });
    page.take();

    await click(buttonByText(cell(page, "Понеділок", 0), "Прибрати"));

    assert.deepEqual(page.confirms, ["Прибрати «Омлет» (Понеділок, Сніданок) з розкладу?"]);
    const [del, reload] = page.take();
    assert.equal(del.method, "DELETE");
    assert.equal(del.path, "/api/schedule/Monday/Breakfast");
    assert.equal(del.credentials, "same-origin");
    assert.equal(del.body, undefined);
    assert.equal(reload.path, "/api/schedule");

    assert.equal(page.$("#message").textContent, "Запис прибрано з розкладу.");
    assert.equal(page.$("#message").className, "success");
    assert.equal(cell(page, "Понеділок", 0).textContent, "—");
    page.close();
});

test("прибирання: запис уже прибрано (404) — повідомлення й оновлення таблиці", async () => {
    const page = await openPage("schedule.html", {
        routes: {
            "GET /api/recipes": reply(200, recipes),
            "GET /api/schedule": [reply(200, [mondayBreakfast]), reply(200, [])],
            "DELETE /api/schedule/Monday/Breakfast": reply(404, {
                code: "entry_not_found",
                message: "У цьому слоті розкладу немає запису.",
            }),
        },
    });
    page.take();

    await click(buttonByText(cell(page, "Понеділок", 0), "Прибрати"));

    const calls = page.take();
    assert.deepEqual(calls.map((c) => `${c.method} ${c.path}`),
        ["DELETE /api/schedule/Monday/Breakfast", "GET /api/schedule"]);
    assert.equal(page.$("#message").textContent, "У цьому слоті розкладу немає запису.");
    assert.equal(page.$("#message").className, "error");
    assert.equal(cell(page, "Понеділок", 0).textContent, "—");
    page.close();
});

test("прибирання: «Скасувати» в підтвердженні — запиту немає", async () => {
    const page = await openPage("schedule.html", {
        routes: {
            "GET /api/recipes": reply(200, recipes),
            "GET /api/schedule": reply(200, [mondayBreakfast]),
        },
        confirmAnswer: false,
    });
    page.take();

    await click(buttonByText(cell(page, "Понеділок", 0), "Прибрати"));

    assert.equal(page.take().length, 0);
    assert.equal(cell(page, "Понеділок", 0).querySelector("span").textContent, "Омлет");
    page.close();
});

const CLEAR_QUESTION =
    "Очистити весь розклад? Усі страви буде прибрано з розкладу, рецепти в довіднику залишаться.";

test("очищення: підтвердження, DELETE /api/schedule → 204, таблиця порожня", async () => {
    const page = await openPage("schedule.html", {
        routes: {
            "GET /api/recipes": reply(200, recipes),
            "GET /api/schedule": [reply(200, [mondayBreakfast]), reply(200, [])],
            "DELETE /api/schedule": reply(204),
        },
    });
    page.take();

    await click(buttonByText(page.document, "Очистити розклад"));

    assert.deepEqual(page.confirms, [CLEAR_QUESTION]);
    const [del, reload] = page.take();
    assert.equal(del.method, "DELETE");
    assert.equal(del.path, "/api/schedule");
    assert.equal(del.credentials, "same-origin");
    assert.equal(del.body, undefined);
    assert.equal(reload.method, "GET");
    assert.equal(reload.path, "/api/schedule");

    assert.equal(page.$("#message").textContent, "Розклад очищено.");
    assert.equal(page.$("#message").className, "success");
    assert.equal(cell(page, "Понеділок", 0).textContent, "—");
    page.close();
});

test("очищення: розклад уже порожній — 204, помилки немає", async () => {
    const page = await openPage("schedule.html", {
        routes: {
            "GET /api/recipes": reply(200, recipes),
            "GET /api/schedule": reply(200, []),
            "DELETE /api/schedule": reply(204),
        },
    });
    page.take();

    await click(buttonByText(page.document, "Очистити розклад"));

    assert.equal(page.take().length, 2);
    assert.equal(page.$("#message").textContent, "Розклад очищено.");
    assert.equal(page.$("#message").className, "success");
    page.close();
});

test("очищення: «Скасувати» в підтвердженні — запиту немає", async () => {
    const page = await openPage("schedule.html", {
        routes: {
            "GET /api/recipes": reply(200, recipes),
            "GET /api/schedule": reply(200, [mondayBreakfast]),
        },
        confirmAnswer: false,
    });
    page.take();

    await click(buttonByText(page.document, "Очистити розклад"));

    assert.deepEqual(page.confirms, [CLEAR_QUESTION]);
    assert.equal(page.take().length, 0);
    assert.equal(cell(page, "Понеділок", 0).querySelector("span").textContent, "Омлет");
    page.close();
});

test("очищення: без входу — 401", async () => {
    const page = await openPage("schedule.html", {
        routes: {
            "GET /api/recipes": reply(200, recipes),
            "GET /api/schedule": reply(200, [mondayBreakfast]),
            "DELETE /api/schedule": reply(401),
        },
    });
    page.take();

    await click(buttonByText(page.document, "Очистити розклад"));

    const calls = page.take();
    assert.deepEqual(calls.map((c) => `${c.method} ${c.path}`), ["DELETE /api/schedule"]);
    assert.equal(page.$("#message").textContent, "Спочатку увійдіть у систему.");
    assert.equal(page.$("#message").className, "error");
    page.close();
});

test("очищення: помилка збереження (500) — повідомлення сервера й оновлення таблиці", async () => {
    const page = await openPage("schedule.html", {
        routes: {
            "GET /api/recipes": reply(200, recipes),
            "GET /api/schedule": reply(200, [mondayBreakfast]),
            "DELETE /api/schedule": reply(500, {
                code: "save_failed",
                message: "Не вдалося очистити розклад. Розклад не змінено.",
            }),
        },
    });
    page.take();

    await click(buttonByText(page.document, "Очистити розклад"));

    const calls = page.take();
    assert.deepEqual(calls.map((c) => `${c.method} ${c.path}`),
        ["DELETE /api/schedule", "GET /api/schedule"]);
    assert.equal(page.$("#message").textContent, "Не вдалося очистити розклад. Розклад не змінено.");
    assert.equal(page.$("#message").className, "error");
    assert.equal(cell(page, "Понеділок", 0).querySelector("span").textContent, "Омлет");
    assert.equal(buttonByText(page.document, "Очистити розклад").disabled, false);
    page.close();
});
