namespace OtusTaskBot.Core.Entities;

public class ToDoList(ToDoUser user, string name)
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; private set; } = name;
    public ToDoUser User { get; private set; } = user;
    public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;
}
