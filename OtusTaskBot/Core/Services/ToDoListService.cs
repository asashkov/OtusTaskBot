using OtusTaskBot.Core.DataAccess;
using OtusTaskBot.Core.Entities;
using OtusTaskBot.Core.Exceptions;

namespace OtusTaskBot.Core.Services;

public class ToDoListService(IToDoListRepository repository, int maxListNameLength) : IToDoListService
{
    private readonly int _maxListNameLength = maxListNameLength;

    public async Task<ToDoList> Add(ToDoUser user, string name, CancellationToken ct)
    {
        if (name!.Length > _maxListNameLength)
            throw new TaskLengthLimitException(name!.Length, _maxListNameLength);

        if (await repository.ExistsByName(user.UserId, name, ct))
            throw new DuplicateTaskException(name);

        var toDoList = new ToDoList()
        {
            User = user,
            Name = name
        };

        await repository.Add(toDoList, ct);

        return toDoList;
    }

    public async Task<ToDoList?> Get(Guid id, CancellationToken ct)
    {
        return await repository.Get(id, ct);
    }

    public async Task Delete(Guid id, CancellationToken ct)
    {
        await repository.Delete(id, ct);
    }

    public async Task<IReadOnlyList<ToDoList>> GetUserLists(Guid userId, CancellationToken ct)
    {
        return await repository.GetByUserId(userId, ct);
    }
}
