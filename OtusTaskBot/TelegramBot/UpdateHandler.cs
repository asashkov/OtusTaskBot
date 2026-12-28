using OtusTaskBot.Core.Entities;
using OtusTaskBot.Core.Exceptions;
using OtusTaskBot.Core.Services;
using OtusTaskBot.TelegramBot.Dto;
using OtusTaskBot.TelegramBot.Scenarios;
using System.Text;
using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.ReplyMarkups;

namespace OtusTaskBot.TelegramBot;

internal class UpdateHandler(
    IUserService userService,
    IToDoService toDoService,
    IToDoReportService toDoReportService,
    IEnumerable<IScenario> scenarios,
    IScenarioContextRepository contextRepository,
    IToDoListService toDoListService
) : IUpdateHandler
{
    private static readonly DateOnly _creationDate = new(2026, 9, 5);
    private const string AppVersion = "0.7.3";

    private const string StartEndpoint = "/start";
    private const string HelpEndpoint = "/help";
    private const string InfoEndpoint = "/info";
    private const string ExitEndpoint = "/exit";

    private const string AddTaskEndpoint = "/addtask";
    private const string ShowTasksEndpoint = "/show";
    private const string RemoveTaskEndpoint = "/removetask";
    private const string CompleteTaskEndpoint = "/completetask";
    private const string FindEndpoint = "/find";
    private const string ReportEndpoint = "/report";
    private const string CancelEndpoint = "/cancel";

    private static readonly string[] _availableReplyKeyboardButtons =
    {
        StartEndpoint,
        AddTaskEndpoint,
        ShowTasksEndpoint,
        ReportEndpoint
    };

    private static readonly string[] _availableCommands =
    {
        StartEndpoint,
        AddTaskEndpoint,
        ShowTasksEndpoint,
        RemoveTaskEndpoint,
        CompleteTaskEndpoint,
        FindEndpoint,
        ReportEndpoint,
        HelpEndpoint,
        InfoEndpoint,
        ExitEndpoint
    };

    private static readonly string[] _commandsDescriptions =
    {
        "Запустить бота",
        "Добавить новую задачу",
        "Показать активные задачи",
        "Удалить задачу по ее ID",
        "Завершить задачу по ее ID",
        "Найти задачу по первым символам названия",
        "Сгенерировать отчет по задачам",
        "Отобразить справочную информацию по командам",
        "Вывести версию и дату создания приложения",
        "Завершение работы с ботом"
    };

    private static TaskCompletionSource? tcs;

    private static ScenarioContext? scenarioContext;

    public async Task HandleUpdateAsync(ITelegramBotClient botClient, Update update, CancellationToken ct)
    {
        tcs = new();

        var commands = await GetMenuCommands(update, userService, ct);
        await botClient.SetMyCommands(commands, cancellationToken: ct);

        var keyboardButtons = await GetKeyboardButtons(update, userService, ct);
        ReplyKeyboardMarkup keyboard = new([keyboardButtons]) { };

        try
        {
            await (update switch
            {
                { Message: { } message } => OnMessage(botClient, update, message, keyboard, ct),
                { CallbackQuery: { } callbackQuery } => OnCallbackQuery(botClient, update, callbackQuery, keyboard, ct),
                _ => OnUnknown()
            });
        }
        catch (Exception e) when (e is TaskCountLimitException or TaskLengthLimitException or DuplicateTaskException or ArgumentException)
        {
            await HandleErrorAsync(botClient, e, HandleErrorSource.HandleUpdateError, ct);
        }
    }

    private async Task OnMessage(ITelegramBotClient botClient, Update update, Message message, ReplyMarkup replyMarkup, CancellationToken ct)
    {
        var input = message.Text;
        string[] inputParams = [];

        if (!string.IsNullOrWhiteSpace(input))
        {
            var inputWithParams = input.Trim().Split(' ');
            input = inputWithParams[0];
            inputParams = [.. inputWithParams.Skip(1)];
        }

        scenarioContext = await contextRepository.GetContext(message.From!.Id, ct);

        if (scenarioContext is not null
            && scenarioContext.CurrentScenario != ScenarioType.None
            && scenarioContext.CurrentStep != null)
        {
            if (input!.Equals(CancelEndpoint))
            {
                await contextRepository.ResetContext(message.From!.Id, ct);
                await botClient.SendMessage(message.Chat, "Добавление задачи отменено.", replyMarkup: replyMarkup, cancellationToken: ct);
                return;
            }

            await ProcessScenario(scenarioContext, botClient, update, ct);
            return;
        }

        switch (input)
        {
            case StartEndpoint:
                await Start(botClient, update, userService, replyMarkup, ct);
                break;
            case HelpEndpoint:
                await Help(botClient, update, userService, ct);
                break;
            case InfoEndpoint:
                await Info(botClient, update, ct);
                break;
            case AddTaskEndpoint:
                await AddTask(botClient, update, userService, replyMarkup, ct);
                break;
            case ShowTasksEndpoint:
                await ShowTasks(botClient, update, toDoListService, userService, ct);
                break;
            case RemoveTaskEndpoint:
                await RemoveTask(botClient, update, toDoService, inputParams, ct);
                break;
            case CompleteTaskEndpoint:
                await CompleteTask(botClient, update, toDoService, inputParams, ct);
                break;
            case ReportEndpoint:
                await Report(botClient, update, userService, toDoReportService, replyMarkup, ct);
                break;
            case FindEndpoint:
                await Find(botClient, update, toDoService, userService, inputParams, ct);
                break;
            case ExitEndpoint:
                await botClient.DeleteMyCommands(cancellationToken: ct);
                await botClient.SendMessage(message.Chat, "Завершение работы бота...", replyMarkup: new ReplyKeyboardRemove(), cancellationToken: ct);
                await tcs!.Task;
                tcs = null;

                return;
            default:
                await botClient.SendMessage(message.Chat, "Вы ввели некорректную команду. Для просмотра доступных команд введите /help", cancellationToken: ct);
                break;
        }
    }

    private async Task OnCallbackQuery(ITelegramBotClient botClient, Update update, CallbackQuery callbackQuery, ReplyMarkup replyMarkup, CancellationToken ct)
    {
        var user = await userService.GetUser(update.CallbackQuery!.From.Id, ct);

        if (user is not null)
        {
            ToDoListCallbackDto callbackDto = ToDoListCallbackDto.FromString(callbackQuery.Data!);

            switch (callbackDto.Action)
            {
                case "show":
                    Guid? listId = callbackDto.ToDoListId;
                    var tasks = await toDoService.GetByUserIdAndList(user.UserId, listId, ct);

                    var sb = new StringBuilder();

                    for (int i = 0; i < tasks.Count; i++)
                    {
                        sb.Append($"\n{tasks[i].ToString()}");
                    }

                    await botClient.SendMessage(
                        update.CallbackQuery.Message!.Chat,
                        tasks.Count > 0 ? $"Активные задачи в списке:{sb}" : "Активные задачи в списке отсутствуют.",
                        replyMarkup: replyMarkup,
                        cancellationToken: ct
                    );
                    break;
                case "addlist":
                    scenarioContext = new(ScenarioType.AddList);
                    scenarioContext.Data["keyboard"] = replyMarkup;
                    scenarioContext.Data["callbackDto"] = callbackDto;
                    
                    await ProcessScenario(scenarioContext!, botClient, update, ct);
                    break;
                case "deletelist":
                    scenarioContext = new(ScenarioType.DeleteList);
                    scenarioContext.Data["keyboard"] = replyMarkup;
                    scenarioContext.Data["callbackDto"] = callbackDto;

                    await ProcessScenario(scenarioContext!, botClient, update, ct);
                    break;
                default:
                    scenarioContext = await contextRepository.GetContext(user.TelegramUserId, ct);

                    if (scenarioContext is not null
                        && scenarioContext.CurrentScenario != ScenarioType.None
                        && scenarioContext.CurrentStep != null)
                    {
                        await ProcessScenario(scenarioContext, botClient, update, ct);
                    }

                    break;
            }
        }
    }

    private static Task OnUnknown()
    {
        throw new ArgumentException("Некорректный тип сообщения, повторите попытку.");
    }

    public async Task HandleErrorAsync(ITelegramBotClient botClient, Exception exception, HandleErrorSource source, CancellationToken cancellationToken)
    {
        Console.WriteLine($"HandleError: {exception.Message}");
        await Task.CompletedTask;
    }
    
    private static void ValidateString(string? str)
    {
        if (string.IsNullOrWhiteSpace(str))
        {
            throw new ArgumentException("Значение должно быть не null, не пустой строкой и иметь символы кроме пробела.");
        }
    }

    private static async Task Start(ITelegramBotClient botClient, Update update, IUserService userService, ReplyMarkup replyMarkup, CancellationToken ct)
    {
        var user = await userService.GetUser(update.Message!.From!.Id, ct) ??
            await userService.RegisterUser(update.Message!.From!.Id, update.Message.From.Username!, ct);

        await botClient.SendMessage(
            update.Message?.Chat,
            $"{user.TelegramUserName}, введите команду для взаимодействия: ",
            replyMarkup: replyMarkup,
            cancellationToken: ct
        );
    }

    private static async Task Info(ITelegramBotClient botClient, Update update, CancellationToken ct)
    {
        await botClient.SendMessage(update.Message!.Chat, $"OtusTaskBot {AppVersion}\nДата создания: {_creationDate}", cancellationToken: ct);
    }

    private static async Task Help(ITelegramBotClient botClient, Update update, IUserService userService, CancellationToken ct)
    {
        string startEndpointText = $"{StartEndpoint}\t\t - Запустить бота.\n";
        string helpEndpointText = $"{HelpEndpoint}\t\t - Отобразить справочную информацию по командам.\n";
        string infoEndpointText = $"{InfoEndpoint}\t\t - Вывести версию и дату создания приложения.\n";
        string addTaskEndpointText = string.Empty;
        string showTasksEndpointText = string.Empty;
        string removeEndpointText = string.Empty;
        string completeEndpointText = string.Empty;
        string findEndpointText = string.Empty;
        string reportEndpointText = string.Empty;
        string cancelEndpointText = string.Empty;
        string exitEndpointText = $"{ExitEndpoint}\t\t - Завершение работы с ботом.";

        var user = await userService.GetUser(update.Message!.From!.Id, ct);

        if (user is not null)
        {
            addTaskEndpointText =
                $"{AddTaskEndpoint}\t - Добавить новую задачу.\n";

            showTasksEndpointText =
                $"{ShowTasksEndpoint}\t - Показать активные задачи или задачи в списках. Можно добавить или удалить список со всеми задачами в нем.\n";

            removeEndpointText =
                $"{RemoveTaskEndpoint}\t - Удалить задачу по ее ID.\n";

            completeEndpointText =
                $"{CompleteTaskEndpoint}\t - Завершить задачу по ее ID.\n";

            findEndpointText =
                $"{FindEndpoint}\t - Найти задачу по первым символам названия.\n";

            reportEndpointText =
                $"{ReportEndpoint}\t - Сгенерировать отчет по задачам.\n";

            cancelEndpointText =
                $"{CancelEndpoint}\t - Отменить создание задачи.\n";
        }

        await botClient.SendMessage(update.Message.Chat, "Для взаимодействия используйте следующие команды:\n" +
            startEndpointText +
            helpEndpointText +
            infoEndpointText +
            addTaskEndpointText +
            showTasksEndpointText +
            removeEndpointText +
            completeEndpointText +
            findEndpointText +
            reportEndpointText +
            cancelEndpointText +
            exitEndpointText, cancellationToken: ct);
    }

    private async Task AddTask(ITelegramBotClient botClient, Update update, IUserService userService, ReplyMarkup replyMarkup, CancellationToken ct)
    {
        var user = await userService.GetUser(update.Message!.From!.Id, ct);
        IReadOnlyList<ToDoList> lists = [];

        if (user is not null)
            lists = await toDoListService.GetUserLists(user.UserId, ct);

        scenarioContext = new(ScenarioType.AddTask);
        scenarioContext.Data["keyboard"] = replyMarkup;
        scenarioContext.Data["userToDoLists"] = lists;
        await ProcessScenario(scenarioContext, botClient, update, ct);
    }

    private static async Task ShowTasks(
        ITelegramBotClient botClient,
        Update update,
        IToDoListService toDoListService,
        IUserService userService,
        CancellationToken ct
    )
    {
        var user = await userService.GetUser(update.Message!.From!.Id, ct);
        var lists = await toDoListService.GetUserLists(user!.UserId, ct);

        var tasksButton = new List<InlineKeyboardButton>();

        for (int i = 0; i < lists.Count; i++)
        {
            tasksButton.Add(InlineKeyboardButton.WithCallbackData(
                $"{lists[i].Name}",
                new ToDoListCallbackDto { Action = "show", ToDoListId = lists[i].Id }.ToString())
            );
        }

        InlineKeyboardMarkup inlineKeyboard = new(
            new[]
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("📌Без списка", new ToDoListCallbackDto { Action = "show", ToDoListId = null }.ToString())
                },
                tasksButton.ToArray(),
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("🆕Добавить", new ToDoListCallbackDto { Action = "addlist", ToDoListId = null }.ToString()),
                    InlineKeyboardButton.WithCallbackData("❌Удалить", new ToDoListCallbackDto { Action = "deletelist", ToDoListId = null }.ToString())
                }
            }
        );

        await botClient.SendMessage(update.Message?.Chat, "Выберите список", replyMarkup: inlineKeyboard, cancellationToken: ct);
    }

    private static async Task RemoveTask(ITelegramBotClient botClient, Update update, IToDoService toDoService, string[] inputParams, CancellationToken ct)
    {
        if (inputParams.Length != 1)
        {
            await botClient.SendMessage(update.Message?.Chat, "Введите корректное значение id задачи.", cancellationToken: ct);
            return;
        }

        var taskId = inputParams[0];

        ValidateString(taskId);

        if (Guid.TryParse(taskId, out Guid result))
        {
            await toDoService.Delete(result, ct);
            await botClient.SendMessage(update.Message?.Chat, $"Задача с id \"{taskId}\" удалена.", cancellationToken: ct);
        }
        else
        {
            await botClient.SendMessage(update.Message?.Chat, $"Вы ввели некорректный id задачи: {taskId}", cancellationToken: ct);
        }
    }

    private static async Task CompleteTask(ITelegramBotClient botClient, Update update, IToDoService toDoService, string[] inputParams, CancellationToken ct)
    {
        if (inputParams.Length != 1)
        {
            await botClient.SendMessage(update.Message?.Chat, "Введите корректное значение id задачи.", cancellationToken: ct);
            return;
        }

        var taskId = inputParams[0];

        ValidateString(taskId);

        if (Guid.TryParse(taskId, out Guid result))
        {
            await toDoService.MarkCompleted(result, ct);
            await botClient.SendMessage(update.Message?.Chat, $"Задача с id \"{taskId}\" выполнена.", cancellationToken: ct);
        }
        else
        {
            await botClient.SendMessage(update.Message?.Chat, $"Задача с id \"{taskId}\" не найдена.", cancellationToken: ct);
        }
    }

    private static async Task Report(ITelegramBotClient botClient, Update update, IUserService userService, IToDoReportService toDoReportService, ReplyMarkup replyMarkup, CancellationToken ct)
    {
        var user = await userService.GetUser(update.Message!.From!.Id, ct);

        if (user is not null)
        {
            var (total, completed, active, generatedAt) = await toDoReportService.GetUserStats(user.UserId, ct);

            await botClient.SendMessage(update.Message?.Chat, $"Статистика по задачам на {generatedAt}. " +
                $"Всего: {total}; Завершенных: {completed}; Активных: {active}.", replyMarkup: replyMarkup, cancellationToken: ct);
        }
    }

    private static async Task Find(
        ITelegramBotClient botClient, Update update, IToDoService toDoService,
        IUserService userService, string[] inputParams, CancellationToken ct
        )
    {
        var expectedParamsCount = 1;

        if (inputParams.Length != expectedParamsCount)
        {
            await botClient.SendMessage(update.Message?.Chat,
                $"Вы превысили допустимое количество параметров для данной команды: {expectedParamsCount}.",
                cancellationToken: ct);
            return;
        }

        var user = await userService.GetUser(update.Message!.From!.Id, ct);

        if (user is not null)
        {
            var tasks = await toDoService.Find(user, inputParams[0], ct);

            if (tasks.Count == 0)
            {
                await botClient.SendMessage(update.Message?.Chat, "Список задач пуст.", cancellationToken: ct);
                return;
            }

            for (int i = 0; i < tasks.Count; i++)
            {
                await botClient.SendMessage(update.Message?.Chat, $"{i + 1}. {tasks[i]}", cancellationToken: ct);
            }
        }
    }

    private static async Task<KeyboardButton[]> GetKeyboardButtons(Update update, IUserService userService, CancellationToken ct)
    {
        var user = await userService.GetUser(update.Message?.From?.Id ?? update.CallbackQuery!.From.Id, ct);

        var buttons = new List<KeyboardButton>();

        if (user is null)
        {
            buttons.Add(new KeyboardButton(_availableReplyKeyboardButtons[0]));
        }
        else
        {
            for (int i = 1; i < _availableReplyKeyboardButtons.Length; i++)
            {
                buttons.Add(new KeyboardButton(_availableReplyKeyboardButtons[i]));
            }
        }
        return buttons.ToArray();
    }

    private static async Task<BotCommand[]> GetMenuCommands(Update update, IUserService userService, CancellationToken ct)
    {
        var user = await userService.GetUser(update.Message?.From?.Id ?? update.CallbackQuery!.From.Id, ct);

        var commands = new List<BotCommand>();
        
        if (user is null)
        {
            commands.Add(new BotCommand { Command = _availableCommands[0].Substring(1), Description = _commandsDescriptions[0] });
        }
        else
        {
            for (int i = 1; i < _availableCommands.Length; i++)
            {
                commands.Add(new BotCommand { Command = _availableCommands[i].Substring(1), Description = _commandsDescriptions[i] });
            }
        }
        
        return commands.ToArray();
    }

    private IScenario GetScenario(ScenarioType scenario)
    {
        foreach (var sc in scenarios)
            if (sc.CanHandle(scenario))
                return sc;

        throw new ArgumentException($"Данный тип сценария не поддерживается: {scenario}");
    }

    private async Task ProcessScenario(ScenarioContext context, ITelegramBotClient botClient, Update update, CancellationToken ct)
    {
        var scenario = GetScenario(context.CurrentScenario);
        var result = await scenario.HandleMessageAsync(botClient, context, update, ct);

        if (result.Equals(ScenarioResult.Completed))
            await contextRepository.ResetContext(update.Message?.From?.Id ?? update.CallbackQuery!.From.Id, ct);
        else
            await contextRepository.SetContext(update.Message?.From?.Id ?? update.CallbackQuery!.From.Id, context, ct);
    }
}
