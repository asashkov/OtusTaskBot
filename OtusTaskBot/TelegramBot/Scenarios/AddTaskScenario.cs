using OtusTaskBot.Core.Entities;
using OtusTaskBot.Core.Services;
using OtusTaskBot.TelegramBot.Dto;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.ReplyMarkups;

namespace OtusTaskBot.TelegramBot.Scenarios;

internal class AddTaskScenario(IUserService userService, IToDoService toDoService) : IScenario
{
    public bool CanHandle(ScenarioType scenario)
    {
        return Enum.IsDefined<ScenarioType>(scenario);
    }

    public async Task<ScenarioResult> HandleMessageAsync(ITelegramBotClient bot, ScenarioContext context, Update update, CancellationToken ct)
    {
        var keyboardWithCancelButtonOnly = new ReplyKeyboardMarkup(new KeyboardButton() { Text = "/cancel" });

        switch (context.CurrentStep)
        {
            case null:
                context.UserId = update.Message!.From!.Id;
                await bot.SendMessage(update.Message?.Chat, "Введите название задачи:", replyMarkup: keyboardWithCancelButtonOnly, cancellationToken: ct);
                context.CurrentStep = "Name";

                return ScenarioResult.Transition;
            case "Name":
                var name = update.Message!.Text!;

                if (!string.IsNullOrWhiteSpace(name))
                {
                    context.Data["name"] = name;
                    await bot.SendMessage(update.Message?.Chat, "Введите дату дедлайна в формате 'dd.MM.yyyy':", replyMarkup: keyboardWithCancelButtonOnly, cancellationToken: ct);
                    context.CurrentStep = "Deadline";
                }
                
                return ScenarioResult.Transition;
            case "Deadline":
                if (DateTime.TryParseExact(update.Message!.Text!, "dd.MM.yyyy", null, System.Globalization.DateTimeStyles.None, out var deadline))
                {
                    context.Data["deadline"] = deadline;

                    IReadOnlyList<ToDoList> toDoLists = (IReadOnlyList<ToDoList>)context.Data["userToDoLists"];
                    InlineKeyboardButton[] toDoListButtons = new InlineKeyboardButton[toDoLists.Count];

                    foreach (var list in toDoLists)
                        toDoListButtons.Append(InlineKeyboardButton.WithCallbackData(list.Name, list.Id.ToString()));

                    InlineKeyboardMarkup inlineKeyboard = new(
                        new[]
                        {
                            new[]
                            {
                                InlineKeyboardButton.WithCallbackData("❌Без списка", "withoutList"),
                            },
                            toDoListButtons
                        }
                    );

                    await bot.SendMessage(update.Message?.Chat, "Выберите список:", replyMarkup: inlineKeyboard, cancellationToken: ct);

                    context.CurrentStep = "AddList";
                }
                else
                {
                    await bot.SendMessage(update.Message?.Chat, "Неверный формат даты. Попробуйте еще раз:", replyMarkup: keyboardWithCancelButtonOnly, cancellationToken: ct);
                }
                
                return ScenarioResult.Transition;
            case "AddList":
                var toDoUser = await userService.GetUser(update.Message!.From!.Id, ct);
                var taskName = (string)context.Data["name"];
                var taskDeadline = (DateTime)context.Data["deadline"];
                var replyMarkup = (ReplyMarkup)context.Data["keyboard"];

                ToDoListCallbackDto callbackDto = ToDoListCallbackDto.FromString(update.CallbackQuery!.Data!);

                switch (callbackDto.Action)
                {
                    case "withoutList":
                        await toDoService.Add(toDoUser!, taskName, taskDeadline, null, ct);
                        await bot.SendMessage(update.CallbackQuery!.ChatInstance, "Задача успешно добавлена!", replyMarkup: replyMarkup, cancellationToken: ct);

                        break;
                    default:
                        var toDoList = ((IReadOnlyList<ToDoList>)context.Data["userToDoLists"])
                            .Where(list => list.Id.ToString().Equals(callbackDto.ToDoListId)).Single();

                        await toDoService.Add(toDoUser!, taskName, taskDeadline, toDoList, ct);
                        
                        await bot.SendMessage(
                            update.CallbackQuery!.ChatInstance,
                            $"Задача успешно добавлена в список {toDoList.Name}!",
                            replyMarkup: replyMarkup,
                            cancellationToken: ct
                        );

                        break;
                }

                context.CurrentStep = null;
                return ScenarioResult.Completed;
            default:
                throw new ArgumentException($"Указанный шаг не поддерживается: {context.CurrentStep}");
        }
    }
}
