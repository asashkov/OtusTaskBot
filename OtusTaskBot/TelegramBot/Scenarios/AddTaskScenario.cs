using OtusTaskBot.Core.Entities;
using OtusTaskBot.Core.Services;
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
                    var toDoUser = await userService.GetUser(update.Message!.From!.Id, ct);
                    var taskName = (string)context.Data["name"];
                    var replyMarkup = (ReplyMarkup)context.Data["keyboard"];

                    await toDoService.Add(toDoUser!, taskName, deadline, ct);
                    await bot.SendMessage(update.Message.Chat, $"Задача успешно добавлена!", replyMarkup: replyMarkup, cancellationToken: ct);

                    context.CurrentStep = null;
                    return ScenarioResult.Completed;
                }
                else
                {
                    await bot.SendMessage(update.Message?.Chat, "Неверный формат даты. Попробуйте еще раз:", replyMarkup: keyboardWithCancelButtonOnly, cancellationToken: ct);
                    return ScenarioResult.Transition;
                }
            default:
                throw new ArgumentException($"Указанный шаг не поддерживается: {context.CurrentStep}");
        }
    }
}
