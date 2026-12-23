namespace OtusTaskBot.TelegramBot.Dto;

public class CallbackDto()
{
    public required string Action { get; set; }

    public static CallbackDto FromString(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
            throw new ArgumentNullException(nameof(input));

        string action;

        if (input.Contains('|'))
            action = input.Split('|')[0];
        else
            action = input;
        
        return new CallbackDto()
        {
            Action = action
        };
    }

    public override string ToString()
    {
        return this.Action;
    }
}
