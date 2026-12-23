using OtusTaskBot.Core.DataAccess;
using OtusTaskBot.Core.Services;
using OtusTaskBot.Infrastructure.DataAccess;
using OtusTaskBot.TelegramBot;
using OtusTaskBot.TelegramBot.Scenarios;
using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types.Enums;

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
            string token = Environment.GetEnvironmentVariable("OTUS_TG_BOT_TOKEN", EnvironmentVariableTarget.User)!;
            ITelegramBotClient botClient = new TelegramBotClient(token);

            if (!_initialized)
            {
                Console.WriteLine("Введите максимально допустимое количество задач: ");

                _maxTasksCount = ParseAndValidateInt(Console.ReadLine()!, MinTasksCount, _maxTasksCount);

                Console.WriteLine("Введите максимально допустимую длину названия задачи/списка: ");

                _maxTaskLength = ParseAndValidateInt(Console.ReadLine()!, MinTaskLength, _maxTaskLength);

                _initialized = true;
            }

            var baseDir = @"C:\temp\otus";

            if (!Directory.Exists(baseDir))
                Directory.CreateDirectory(baseDir);

            var userIndexFilePath = Path.Combine(baseDir, "userIndex.json");

            if (!File.Exists(userIndexFilePath))
                await File.Create(userIndexFilePath).DisposeAsync();

            var itemIndexFilePath = Path.Combine(baseDir, "itemIndex.json");

            if (!File.Exists(itemIndexFilePath))
                await File.Create(itemIndexFilePath).DisposeAsync();

            var itemListIndexFilePath = Path.Combine(baseDir, "itemListIndex.json");

            if (!File.Exists(itemListIndexFilePath))
                await File.Create(itemListIndexFilePath).DisposeAsync();

            using var cts = new CancellationTokenSource();
            var userRepository = new FileUserRepository(baseDir, userIndexFilePath);
            var userService = new UserService(userRepository);
            var toDoRepository = new FileToDoRepository(baseDir, itemIndexFilePath);
            var toDoService = new ToDoService(toDoRepository, _maxTasksCount, _maxTaskLength);
            var toDoReportService = new ToDoReportService(toDoRepository);
            var scenarioContextRepository = new InMemoryScenarioContextRepository();
            var toDoListRepository = new FileToDoListRepository(baseDir, itemListIndexFilePath);
            var toDoListService = new ToDoListService(toDoListRepository, _maxTaskLength);
            
            IEnumerable<IScenario> scenarios = new List<IScenario>
            {
                new AddTaskScenario(userService, toDoService),
                new AddListScenario(userService, toDoListService),
                new DeleteListScenario(userService, toDoListService, toDoService)
            };

            var updateHandler = new UpdateHandler(userService, toDoService, toDoReportService, scenarios, scenarioContextRepository, toDoListService);
            var receiverOptions = new ReceiverOptions
            {
                AllowedUpdates = [UpdateType.Message, UpdateType.CallbackQuery],
                DropPendingUpdates = true
            };

            botClient.StartReceiving(updateHandler, receiverOptions, cts.Token);

            Console.WriteLine();
            Console.WriteLine("Нажмите 'A' для выхода");
            
            if (Console.ReadKey().Key.Equals(ConsoleKey.A))
            {
                Console.CancelKeyPress += (sender, eventArgs) =>
                {
                    eventArgs.Cancel = true;
                    cts.Cancel();
                };

                Console.WriteLine();
                Console.WriteLine("Завершение работы бота...");
                return;
            }
            else
            {
                var me = await botClient.GetMe();

                Console.WriteLine();
                Console.WriteLine($"Бот запущен: @{me.Username}");
                Console.WriteLine("Для взаимодействия доступны команды: /help, /info");
            }            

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