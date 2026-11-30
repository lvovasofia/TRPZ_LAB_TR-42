using EnergyAccounting.Api.Storage;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace EnergyAccounting.Tests;

// Застосунок для HTTP-тестів. Сервер за замовчуванням працює з файлом SQLite,
// а тести не повинні змінювати робочу базу. Тому тут сховище замінено на
// InMemoryStorage — реалізацію того самого контракту IStorage.
// Кожна фабрика отримує власне порожнє сховище.
public class TestAppFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IStorage>();
            services.AddSingleton<IStorage, InMemoryStorage>();
        });
    }
}
