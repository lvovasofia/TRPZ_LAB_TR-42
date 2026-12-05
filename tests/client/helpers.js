import { readFileSync } from "node:fs";
import { fileURLToPath, pathToFileURL } from "node:url";
import path from "node:path";
import { JSDOM, VirtualConsole } from "jsdom";

const here = path.dirname(fileURLToPath(import.meta.url));

export const wwwroot = path.resolve(
    here, "..", "..", "src", "EnergyAccounting.Api", "wwwroot");

export function reply(status, body) {
    return { status, body };
}

export async function openPage(page, { routes = {}, confirmAnswer = true } = {}) {
    const calls = [];
    const confirms = [];
    const unexpected = [];
    const counters = new Map();

    const virtualConsole = new VirtualConsole();
    virtualConsole.on("jsdomError", () => { });

    const file = path.join(wwwroot, page);
    const html = readFileSync(file, "utf8");

    const dom = new JSDOM(html, {
        url: pathToFileURL(file).href,
        runScripts: "dangerously",
        resources: "usable",
        pretendToBeVisual: true,
        virtualConsole,
        beforeParse(window) {
            window.Element.prototype.scrollIntoView = () => { };

            window.confirm = (text) => {
                confirms.push(text);
                return confirmAnswer;
            };

            window.fetch = async (input, init = {}) => {
                const raw = typeof input === "string" ? input : input.url;
                const url = new URL(raw, "http://localhost");
                const method = (init.method ?? input.method ?? "GET").toUpperCase();
                const headers = Object.fromEntries(
                    new Headers(init.headers ?? {}).entries());

                const call = {
                    method,
                    path: url.pathname + url.search,
                    credentials: init.credentials ?? input.credentials,
                    headers,
                    body: init.body === undefined ? undefined : JSON.parse(init.body),
                };

                calls.push(call);

                const key = `${method} ${call.path}`;
                let route = routes[key];

                if (route === undefined) {
                    unexpected.push(key);
                    throw new Error(`Тест не очікував запиту ${key}`);
                }

                if (Array.isArray(route)) {
                    const index = counters.get(key) ?? 0;
                    counters.set(key, index + 1);
                    route = route[Math.min(index, route.length - 1)];
                }

                if (typeof route === "function") {
                    route = route(call);
                }

                if (route instanceof Error) {
                    throw route;
                }

                const body = route.body === undefined
                    ? null
                    : JSON.stringify(route.body);

                return new Response(body, {
                    status: route.status,
                    headers: { "Content-Type": "application/json" },
                });
            };
        },
    });

    const { window } = dom;

    if (window.document.readyState !== "complete") {
        await new Promise((resolve) =>
            window.addEventListener("load", resolve, { once: true }));
    }

    await settle();

    return {
        window,
        document: window.document,
        calls,
        confirms,
        unexpected,
        $: (selector) => window.document.querySelector(selector),
        $$: (selector) => [...window.document.querySelectorAll(selector)],
        take() {
            return calls.splice(0, calls.length);
        },
        close() {
            window.close();
        },
    };
}

export async function settle() {
    for (let i = 0; i < 10; i++) {
        await new Promise((resolve) => setTimeout(resolve, 0));
    }
}

export function type(element, value) {
    element.value = value;
    element.dispatchEvent(
        new element.ownerDocument.defaultView.Event("input", { bubbles: true }));
}

export async function click(element) {
    element.click();
    await settle();
}

export async function submit(form) {
    form.requestSubmit();
    await settle();
}

export function buttonByText(root, text) {
    return [...root.querySelectorAll("button")]
        .find((button) => button.textContent.trim() === text);
}