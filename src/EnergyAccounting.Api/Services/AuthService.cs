
using System.Net.Mail;
using EnergyAccounting.Api.Models;
using EnergyAccounting.Api.Storage;
using Microsoft.AspNetCore.Identity;

namespace EnergyAccounting.Api.Services;

public class AuthService
{
    private readonly IStorage _storage;
    private readonly PasswordHasher<User> _hasher = new();

    public AuthService(IStorage storage)
    {
        _storage = storage;
    }

    public (bool Success, string Message) Register(
        string? email, string? password)
    {
        email = email?.Trim();

        if (string.IsNullOrWhiteSpace(email) ||
            string.IsNullOrWhiteSpace(password))
        {
            return (false, "Заповніть усі поля.");
        }

        if (!MailAddress.TryCreate(email, out var address) ||
            address.Address != email ||
            !HasValidDomain(address.Host))
        {
            return (false, "Некоректна електронна пошта.");
        }

        if (password.Length < 8)
        {
            return (false, "Пароль має містити мінімум 8 символів.");
        }

        if (_storage.FindUserByEmail(email) != null)
        {
            return (false, "Користувач вже існує.");
        }

        var user = new User
        {
            Email = email
        };

        user.PasswordHash = _hasher.HashPassword(user, password);

        if (!_storage.TryAddUser(user))
        {
            return (false, "Користувач вже існує.");
        }

        return (true, "Реєстрація успішна.");
    }

    public (bool Success, string Message, Guid? UserId) Login(
        string? email, string? password)
    {
        if (string.IsNullOrWhiteSpace(email) ||
            string.IsNullOrWhiteSpace(password))
        {
            return (false, "Заповніть усі поля.", null);
        }

        var user = _storage.FindUserByEmail(email.Trim());

        if (user == null)
        {
            return (false, "Неправильна пошта або пароль.", null);
        }

        var result = _hasher.VerifyHashedPassword(
            user, user.PasswordHash, password);

        if (result == PasswordVerificationResult.Failed)
        {
            return (false, "Неправильна пошта або пароль.", null);
        }

        return (true, "Вхід успішний.", user.Id);
    }

    private static bool HasValidDomain(string host)
    {
        var labels = host.Split('.');

        if (labels.Length < 2)
        {
            return false;
        }

        foreach (var label in labels)
        {
            if (label.Length == 0 || label.Length > 63 ||
                label[0] == '-' || label[^1] == '-')
            {
                return false;
            }

            foreach (var c in label)
            {
                if (!char.IsLetterOrDigit(c) && c != '-')
                {
                    return false;
                }
            }
        }

        var topLevel = labels[^1];

        if (topLevel.Length < 2)
        {
            return false;
        }

        foreach (var c in topLevel)
        {
            if (!char.IsLetter(c))
            {
                return false;
            }
        }

        return true;
    }

    public int UserCount => _storage.UserCount;

    public bool UserExists(Guid userId)
    {
        return _storage.UserExists(userId);
    }
}
