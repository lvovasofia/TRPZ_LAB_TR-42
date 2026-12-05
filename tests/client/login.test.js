import { test } from "node:test";
import assert from "node:assert/strict";
import { openPage, reply, submit, click, type } from "./helpers.js";

const jsonRequest = {
    credentials: "same-origin",
    contentType: "application/json",
};

async function fillAndSubmit(page, email, password) {
    type(page.$("#email"), email);
    type(page.$("#password"), password);
    await submit(page.$("#authForm"));
}

test("вхід: POST /api/auth/login з поштою й паролем, пароль очищується", async () => {
    const page = await openPage("login.html", {
        routes: {
            "POST /api/auth/login": reply(200, { message: "Вхід виконано." }),
        },
    });

    await fillAndSubmit(page, "user@example.com", "Test12345");

    const [call] = page.take();
    assert.equal(call.method, "POST");
    assert.equal(call.path, "/api/auth/login");
    assert.equal(call.credentials, jsonRequest.credentials);
    assert.equal(call.headers["content-type"], jsonRequest.contentType);
    assert.deepEqual(call.body, { email: "user@example.com", password: "Test12345" });
    assert.equal(page.$("#message").textContent, "Вхід виконано.");
    assert.equal(page.$("#message").className, "success");
    assert.equal(page.$("#password").value, "");
    page.close();
});

test("вхід: відмова сервера показується як помилка", async () => {
    const page = await openPage("login.html", {
        routes: {
            "POST /api/auth/login": reply(401, {
                code: "invalid_credentials",
                message: "Неправильна пошта або пароль.",
            }),
        },
    });

    await fillAndSubmit(page, "user@example.com", "wrong");

    assert.equal(page.$("#message").textContent, "Неправильна пошта або пароль.");
    assert.equal(page.$("#message").className, "error");
    assert.equal(page.$("#password").value, "wrong");
    page.close();
});

test("реєстрація: POST /api/auth/register і повернення до форми входу", async () => {
    const page = await openPage("login.html", {
        routes: {
            "POST /api/auth/register": reply(201, { message: "Користувача створено." }),
        },
    });

    await click(page.$("#registerTab"));
    assert.equal(page.$("#submitButton").textContent, "Зареєструватися");

    await fillAndSubmit(page, "new@example.com", "Test12345");

    const [call] = page.take();
    assert.equal(call.method, "POST");
    assert.equal(call.path, "/api/auth/register");
    assert.equal(call.credentials, "same-origin");
    assert.deepEqual(call.body, { email: "new@example.com", password: "Test12345" });
    assert.equal(page.$("#message").textContent,
        "Реєстрація успішна. Тепер увійдіть у систему.");
    assert.equal(page.$("#message").className, "success");
    assert.equal(page.$("#submitButton").textContent, "Увійти");
    page.close();
});

test("реєстрація: зайнята пошта — повідомлення сервера", async () => {
    const page = await openPage("login.html", {
        routes: {
            "POST /api/auth/register": reply(409, {
                code: "email_taken",
                message: "Користувач із такою поштою вже існує.",
            }),
        },
    });

    await click(page.$("#registerTab"));
    await fillAndSubmit(page, "user@example.com", "Test12345");

    assert.equal(page.$("#message").textContent, "Користувач із такою поштою вже існує.");
    assert.equal(page.$("#message").className, "error");
    assert.equal(page.$("#submitButton").textContent, "Зареєструватися");
    page.close();
});

test("вхід: сервер недоступний", async () => {
    const page = await openPage("login.html", {
        routes: { "POST /api/auth/login": new Error("network") },
    });

    await fillAndSubmit(page, "user@example.com", "Test12345");

    assert.equal(page.$("#message").textContent, "Не вдалося отримати відповідь сервера.");
    assert.equal(page.$("#message").className, "error");
    assert.equal(page.$("#submitButton").disabled, false);
    page.close();
});
