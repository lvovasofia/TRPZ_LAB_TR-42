# Ризики продукту та перевірки

Перелік пов'язує важливі ризики «Планувальника меню» з вимогами з `docs/requirements.md`, рівнем перевірки та тестом, який її виконує. Рівні — за табл. 8.3 методички: модульний, інтеграційний, системний (HTTP через `TestAppFactory`), наскрізний (клієнт → сервер → база).

| # | Ризик (що може зламатися і наслідок) | Вимога | Рівень перевірки | Тест / перевірка | Очікуваний результат |
|---|---|---|---|---|---|
| R1 | Реєстрація приймає пошту з некоректним доменом (`maria@gmail`) — користувач не може увійти з правильною адресою (дефект #75) | FR-02 / AC-02 | Модульний | `RegisterEmailDomainTests.Register_EmailWithInvalidDomain_IsRejected`, `RegisterEmailDomainTests.Register_EmailWithValidDomain_Succeeds` | Відмова «Некоректна електронна пошта.», `UserCount = 0`; коректні адреси (зокрема кириличні) приймаються |
| R2 | Повторна реєстрація або короткий пароль створюють обліковий запис | FR-02 / AC-02 | Модульний | `AuthServiceTests.Register_DuplicateEmail_DoesNotChangeState`, `AuthServiceTests.Register_ShortPassword_IsRejected` | Відмова, кількість користувачів не змінюється |
| R3 | Вхід із неправильним паролем або незареєстрованою поштою дає доступ | FR-04 / AC-04 | Модульний | `AuthServiceTests.Login_InvalidCredentials_IsRejected` | Відмова «Неправильна пошта або пароль.», без `UserId` |
| R4 | Користувач бачить або змінює чужі рецепти чи розклад | FR-07, FR-10 | Системний | `RecipeEndpointsTests.Get_ReturnsOnlyOwnRecipes`, `RecipeEndpointsTests.Put_ForeignRecipe_Returns404AndKeepsOwnersData`, `ScheduleEndpointsTests.Delete_OtherUsersEntry_Returns404AndTheirScheduleUnchanged`, `ScheduleClearEndpointsTests.DeleteSchedule_OtherUsersSchedule_IsNotTouched` | 404 для чужих даних; дані власника не змінюються |
| R5 | Некоректний рецепт (порожня назва, дубль, кількість ≤ 0) потрапляє в довідник | FR-06 / AC-06 | Модульний + системний | `RecipeServiceTests.Create_DuplicateName_IsRejectedWithoutChangingState`, `RecipeServiceTests.Create_InvalidIngredient_IsRejectedWithoutChangingState`, `RecipeEndpointsTests.Post_ZeroQuantity_Returns400AndCatalogIsUnchanged` | 400 / 409, довідник без змін |
| R6 | Відмова бази під час зміни залишає дані частково зміненими | NFR-01, NFR-03 | Інтеграційний (SQLite) | `SqliteStorageTests.UpdateRecipe_WhenSavingIngredientsFails_KeepsOldNameAndIngredients`, `SqliteScheduleClearTests.ClearSchedule_WhenDeletingFails_KeepsAllEntries` | Операція повертає відмову; у базі старі дані повністю |
| R7 | Дані зникають після перезапуску сервера | NFR-01 / AC-NFR-01 | Інтеграційний (SQLite) | `SqliteStorageTests.DataInFile_IsAvailableAfterReopen` | Записи читаються новим підключенням до того самого файлу |
| R8 | Список покупок неправильно підсумовує дробові кількості | FR-11, NFR-02 | Модульний | `ShoppingListServiceTests.Generate_ValidIngredients_ReturnsCorrectList`, `ShoppingListServiceTests.Generate_Quantity_RoundsToThreeDecimals` | Однакові назва й одиниця — один рядок; сума до 3 знаків без втрат |
| R9 | Список покупок формується з порожнього розкладу | FR-12 / AC-12 | Модульний + системний | `ShoppingListServiceTests.Generate_EmptyIngredients_IsRejected`, `ShoppingListEndpointsTests.Get_EmptySchedule_Returns400` | 400 і повідомлення, що розклад порожній |
| R10 | Клієнт надсилає не той запит або не показує помилку сервера | FR-01–FR-12 (клієнт) | Модульний (клієнт, jsdom) | `tests/client/*.test.js` (36 тестів, замінник `fetch`) | Метод, адреса, тіло, `credentials`; повідомлення при 401 і помилці `{code, message}` |
| R11 | Пароль зберігається у відкритому вигляді | NFR-04 / AC-NFR-04 | Інтеграційний | **Тесту немає** — запланувати: після `Register` прочитати користувача зі сховища й перевірити, що `PasswordHash` не дорівнює паролю | Хеш, а не пароль |

## Прогалина

R11: вимога NFR-04 зараз перевіряється лише переглядом коду (`AuthService` використовує `PasswordHasher<User>`). Окремий тест варто додати наступною задачею.
