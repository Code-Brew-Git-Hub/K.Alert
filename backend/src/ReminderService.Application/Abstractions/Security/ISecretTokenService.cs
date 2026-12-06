namespace ReminderService.Application.Abstractions.Security;

public interface ISecretTokenService
{
    // Генерирует независимые 32 криптографически случайных байта,
    // представленные 43 символами Base64url без =.
    string GenerateToken();

    // Детерминированный односторонний хеш исходной строки с учётом регистра.
    // Токен не нормализуется, не хранится и не записывается в журнал.
    string HashToken(string token);
}
