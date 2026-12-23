namespace OtusTaskBot.Core.Entities;

public class ToDoList
{
    public Guid Id { get; set; }
    public string Name { get; set; }
    public ToDoUser User { get; set; }
    public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;
}
