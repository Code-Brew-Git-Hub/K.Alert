using ReminderService.Application.Auth;
using ReminderService.Domain.Entities;

namespace ReminderService.Application.Abstractions.Persistence;

public interface IUserAuthStore
{
    // Обе записи добавляются в общую транзакцию. Нарушение ограничения уникальности
    // email без учёта регистра преобразуется в EmailAlreadyExists, включая ошибку при commit.
    Task AddAsync(User user, UserAccount account, CancellationToken cancellationToken);

    // Снимок учётной записи и профиля. Поиск email без учёта регистра.
    Task<UserCredentials?> FindCredentialsAsync(string email, CancellationToken cancellationToken);

    Task<UserDetails?> GetProfileAsync(Guid userId, CancellationToken cancellationToken);
}

public sealed class UserCredentials(UserDetails user, string passwordHash)
{
    public UserDetails User { get; } = user;
    public string PasswordHash { get; } = passwordHash;
}
