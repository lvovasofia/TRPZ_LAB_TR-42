using EnergyAccounting.Api.Services;
using EnergyAccounting.Api.Storage;

namespace EnergyAccounting.Tests;

public class RegisterEmailDomainTests
{
    [Theory]
    [InlineData("maria@gmail")]      
    [InlineData("maria@gmail_com")]   
    [InlineData("maria@gmail.com.")]  
    [InlineData("maria@-gmail.com")]  
    public void Register_EmailWithInvalidDomain_IsRejected(string email)
    {
        var service = new AuthService(new InMemoryStorage());

        var result = service.Register(email, "Test12345");

        Assert.False(result.Success);
        Assert.Equal("Некоректна електронна пошта.", result.Message);
        Assert.Equal(0, service.UserCount);
    }

    [Theory]
    [InlineData("test@example.com")]
    [InlineData("a.b@mail.kpi.ua")]
    [InlineData("марія@приклад.укр")]
    public void Register_EmailWithValidDomain_Succeeds(string email)
    {
        var service = new AuthService(new InMemoryStorage());

        var result = service.Register(email, "Test12345");

        Assert.True(result.Success);
        Assert.Equal(1, service.UserCount);
    }
}