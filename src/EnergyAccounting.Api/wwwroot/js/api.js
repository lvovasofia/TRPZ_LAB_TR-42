class ApiClient {
    static async getShoppingList() {
        return fetch("/api/shopping-list", {
            method: "GET",
            credentials: "same-origin"
        });
    }

    static async login(email, password) {
        return this.#authRequest("login", email, password);
    }

    static async register(email, password) {
        return this.#authRequest("register", email, password);
    }

    static async #authRequest(mode, email, password) {
        return fetch(`/api/auth/${mode}`, {
            method: "POST",
            headers: {
                "Content-Type": "application/json"
            },
            credentials: "same-origin",
            body: JSON.stringify({
                email,
                password
            })
        });
    }

    static async getRecipes() {
        return fetch("/api/recipes", {
            method: "GET",
            credentials: "same-origin"
        });
    }

    static async deleteRecipe(id) {
        return fetch(`/api/recipes/${id}`, {
            method: "DELETE",
            credentials: "same-origin"
        });
    }

    static async createRecipe(payload) {
        return this.#saveRecipe("/api/recipes", "POST", payload);
    }

    static async updateRecipe(id, payload) {
        return this.#saveRecipe(`/api/recipes/${id}`, "PUT", payload);
    }

    static async #saveRecipe(url, method, payload) {
        return fetch(url, {
            method: method,
            credentials: "same-origin",
            headers: {
                "Content-Type": "application/json"
            },
            body: JSON.stringify(payload)
        });
    }
    static async getSchedule() {
        return fetch("/api/schedule", {
            method: "GET",
            credentials: "same-origin"
        });
    }

    static async deleteScheduleEntry(day, meal) {
        return fetch(
            `/api/schedule/${encodeURIComponent(day)}/${encodeURIComponent(meal)}`,
            {
                method: "DELETE",
                credentials: "same-origin"
            }
        );
    }

    static async clearSchedule() {
        return fetch("/api/schedule", {
            method: "DELETE",
            credentials: "same-origin"
        });
    }

    static async addScheduleEntry(day, meal, recipeId) {
        return fetch("/api/schedule", {
            method: "POST",
            credentials: "same-origin",
            headers: {
                "Content-Type": "application/json"
            },
            body: JSON.stringify({
                day,
                meal,
                recipeId
            })
        });
    }
}