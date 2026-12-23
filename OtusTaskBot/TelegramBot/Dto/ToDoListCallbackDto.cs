namespace OtusTaskBot.TelegramBot.Dto;

public class ToDoListCallbackDto : CallbackDto
{
    public Guid? ToDoListId { get; set; }

    public static new ToDoListCallbackDto FromString(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
            throw new ArgumentNullException(nameof(input));

        if (!input.Contains('|'))
        {
            return new ToDoListCallbackDto()
            {
                Action = input,
                ToDoListId = null
            };
        }
        
        var inputs = input.Split('|');
        var action = inputs[0];

        if (Guid.TryParse(inputs[1], out Guid toDoListId))
        {
            return new ToDoListCallbackDto()
            {
                Action = action,
                ToDoListId = toDoListId
            };
        }
        else
        {
            throw new ArgumentException($"Некорректное значение: {inputs[1]}");
        }
    }

    public override string ToString()
    {
        return $"{base.ToString()}|{ToDoListId}";
    }
}
