using OtusTaskBot.Core.Services;
using OtusTaskBot.Infrastructure.DataAccess;
using OtusTaskBot.TelegramBot;
using Otus.ToDoList.ConsoleBot;

namespace OtusTaskBot;

public class Program
{
    private const int MinTasksCount = 1;
    private const int MinTaskLength = 1;

    private static int _maxTasksCount = 8;
    private static int _maxTaskLength = 128;

    private static bool _initialized = false;

    static async Task Main()
    {
        try
        {
            if (!_initialized)
            {
                Console.WriteLine("Введите максимально допустимое количество задач: ");

                _maxTasksCount = ParseAndValidateInt(Console.ReadLine()!, MinTasksCount, _maxTasksCount);

                Console.WriteLine("Введите максимально допустимую длину задачи: ");

                _maxTaskLength = ParseAndValidateInt(Console.ReadLine()!, MinTaskLength, _maxTaskLength);

                _initialized = true;
            }

            Console.WriteLine("Для взаимодействия доступны команды: /help, /info");
            Console.WriteLine();

            var baseDir = @"C:\temp\otus";

            if (!Directory.Exists(baseDir))
                Directory.CreateDirectory(baseDir);

            var userIndexFilePath = Path.Combine(baseDir, "userIndex.json");

            if (!File.Exists(userIndexFilePath))
                await File.Create(userIndexFilePath).DisposeAsync();

            var itemIndexFilePath = Path.Combine(baseDir, "itemIndex.json");

            if (!File.Exists(itemIndexFilePath))
                await File.Create(itemIndexFilePath).DisposeAsync();

            using var cts = new CancellationTokenSource();
            var userRepository = new FileUserRepository(baseDir, userIndexFilePath);
            var userService = new UserService(userRepository);
            var toDoRepository = new FileToDoRepository(baseDir, itemIndexFilePath);
            var toDoService = new ToDoService(toDoRepository, _maxTasksCount, _maxTaskLength);
            var toDoReportService = new ToDoReportService(toDoRepository);
            var handler = new UpdateHandler(userService, toDoService, toDoReportService);
            var botClient = new ConsoleBotClient();
            
            botClient.StartReceiving(handler, cts.Token);
            await Task.Delay(Timeout.Infinite, cts.Token);
        }
        catch (Exception e)
        {
            Console.WriteLine($"Произошла непредвиденная ошибка:\n" +
                $"Type: {e.GetType}\n" +
                $"Message: {e.Message}\n" +
                $"Stacktrace: {e.StackTrace}\n" +
                $"InnerException: {e?.InnerException?.Message}");
        }
    }

    private static int ParseAndValidateInt(string? str, int min, int max)
    {
        if (int.TryParse(str!, out int parsedValue))
        {
            if (parsedValue >= min && parsedValue <= max)
            {
                return parsedValue;
            }
        }

        throw new ArgumentException($"Допустимое значение от {min} до {max}.");
    }
}