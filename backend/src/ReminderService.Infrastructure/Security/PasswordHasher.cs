using Microsoft.AspNetCore.Identity;
using ReminderService.Application.Abstractions.Security;

namespace ReminderService.Infrastructure.Security;

internal sealed class PasswordHasher : IPasswordHasher
{
    // Стандартный хешер Identity не использует данные пользователя.
    private static readonly object User = new();
    private readonly string _dummyHash;
    private readonly IPasswordHasher<object> _hasher;

    public PasswordHasher(IPasswordHasher<object> hasher)
    {
        _hasher = hasher;
        _dummyHash = Hash(Guid.NewGuid().ToString());
    }

    public string Hash(string password)
    {
        return _hasher.HashPassword(User, password);
    }

    public bool Verify(string password, string? passwordHash)
    {
        ArgumentNullException.ThrowIfNull(password);

        if (!string.IsNullOrEmpty(passwordHash))
            try
            {
                var result = _hasher.VerifyHashedPassword(User, passwordHash, password);
                return result is PasswordVerificationResult.Success or PasswordVerificationResult.SuccessRehashNeeded;
            }
            catch (FormatException)
            {
                // Повреждённая Base64-строка обрабатывается как отсутствующий хеш.
            }

        // Для неизвестного пользователя также выполняем дорогостоящую проверку.
        _hasher.VerifyHashedPassword(User, _dummyHash, password);
        return false;
    }
}
