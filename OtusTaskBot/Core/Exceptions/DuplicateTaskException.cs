namespace OtusTaskBot.Core.Exceptions;

public class DuplicateTaskException(string task) : Exception()
{
    string TaskValue { get; } = task;

    public override string Message => $"Задача или список с таким названием уже существует: '{TaskValue}'";
}
