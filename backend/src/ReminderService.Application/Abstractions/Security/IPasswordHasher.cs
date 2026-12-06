namespace ReminderService.Application.Abstractions.Security;

public interface IPasswordHasher
{
    // Использует алгоритм хеширования паролей с индивидуальной случайной солью.
    string Hash(string password);

    // Для null выполняет сопоставимую по стоимости проверку с фиктивным хешем и возвращает false.
    bool Verify(string password, string? passwordHash);
}
