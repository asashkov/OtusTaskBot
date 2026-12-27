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

        if (string.IsNullOrEmpty(inputs[1]))
        {
            return new ToDoListCallbackDto
            {
                Action = action,
                ToDoListId = null
            };
        }

        if (Guid.TryParse(inputs[1], out var toDoListId))
        {
            return new ToDoListCallbackDto
            {
                Action = action,
                ToDoListId = toDoListId
            };
        }

        throw new ArgumentException($"Некорректное значение: {inputs[1]}");
    }

    public override string ToString()
    {
        return $"{base.ToString()}|{ToDoListId}";
    }
}
