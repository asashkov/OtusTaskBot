using OtusTaskBot.Core.Entities;

namespace OtusTaskBot.Core.DataAccess;

public interface IUserRepository
{
    Task<ToDoUser?> GetUser(Guid userId, CancellationToken ct);
    Task<ToDoUser?> GetUserByTelegramUserId(long telegramUserId, CancellationToken ct);
    Task Add(ToDoUser user, CancellationToken ct);
}
