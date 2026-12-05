import { test } from "node:test";
import assert from "node:assert/strict";
import { openPage, reply, click } from "./helpers.js";

test("список покупок: GET /api/shopping-list і таблиця позицій", async () => {
    const page = await openPage("shopping.html", {
        routes: {
            "GET /api/shopping-list": reply(200, {
                success: true,
                message: "Список покупок сформовано.",
                items: [
                    { name: "Яйця", totalQuantity: 5, unit: "шт" },
                    { name: "Молоко", totalQuantity: 0.25, unit: "л" },
                ],
            }),
        },
    });

    assert.equal(page.take().length, 0, "сторінка нічого не запитує до натискання");

    await click(page.$("#generateButton"));

    const [call] = page.take();
    assert.equal(call.method, "GET");
    assert.equal(call.path, "/api/shopping-list");
    assert.equal(call.credentials, "same-origin");

    assert.equal(page.$("#shoppingTable").hidden, false);
    assert.deepEqual(
        page.$$("#shoppingItems tr").map((tr) =>
            [...tr.querySelectorAll("td")].map((td) => td.textContent)),
        [["Яйця", "5,000", "шт"], ["Молоко", "0,250", "л"]]);
    assert.equal(page.$("#message").textContent, "Список покупок сформовано.");
    assert.equal(page.$("#message").className, "success");
    page.close();
});

test("список покупок: порожній розклад — повідомлення сервера", async () => {
    const page = await openPage("shopping.html", {
        routes: {
            "GET /api/shopping-list": reply(400, {
                success: false,
                message: "Розклад порожній — немає страв для списку покупок.",
            }),
        },
    });

    await click(page.$("#generateButton"));

    assert.equal(page.$("#shoppingTable").hidden, true);
    assert.equal(page.$("#message").textContent,
        "Розклад порожній — немає страв для списку покупок.");
    assert.equal(page.$("#message").className, "error");
    page.close();
});

test("список покупок: без входу — 401", async () => {
    const page = await openPage("shopping.html", {
        routes: { "GET /api/shopping-list": reply(401) },
    });

    await click(page.$("#generateButton"));

    assert.equal(page.$("#shoppingTable").hidden, true);
    assert.equal(page.$("#message").textContent, "Спочатку увійдіть у систему.");
    assert.equal(page.$("#message").className, "error");
    page.close();
});

test("список покупок: сервер недоступний", async () => {
    const page = await openPage("shopping.html", {
        routes: { "GET /api/shopping-list": new Error("network") },
    });

    await click(page.$("#generateButton"));

    assert.equal(page.$("#message").textContent, "Не вдалося отримати відповідь сервера.");
    assert.equal(page.$("#message").className, "error");
    assert.equal(page.$("#generateButton").disabled, false);
    page.close();
});
