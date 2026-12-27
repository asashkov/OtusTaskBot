using OtusTaskBot.Core.Entities;
using OtusTaskBot.Core.Services;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.ReplyMarkups;

namespace OtusTaskBot.TelegramBot.Scenarios;

internal class AddListScenario(IUserService userService, IToDoListService toDoListService) : IScenario
{
    public bool CanHandle(ScenarioType scenario)
    {
        return scenario == ScenarioType.AddList;
    }

    public async Task<ScenarioResult> HandleMessageAsync(ITelegramBotClient bot, ScenarioContext context, Update update, CancellationToken ct)
    {
        switch (context.CurrentStep)
        {
            case null:
                var toDoUser = await userService.GetUser(update.CallbackQuery!.From!.Id, ct);
                context.Data["user"] = toDoUser!;
                context.UserId = update.CallbackQuery!.From!.Id;
                
                await bot.SendMessage(
                    update.CallbackQuery.Message!.Chat,
                    "Введите название списка:",
                    replyMarkup: new ReplyKeyboardMarkup(new KeyboardButton() { Text = "/cancel" }),
                    cancellationToken: ct
                );
                
                context.CurrentStep = "Name";

                return ScenarioResult.Transition;
            case "Name":
                var name = update.Message!.Text!;

                if (!string.IsNullOrWhiteSpace(name))
                {
                    await toDoListService.Add((ToDoUser)context.Data["user"], name, ct);

                    var replyMarkup = (ReplyMarkup)context.Data["keyboard"];
                    await bot.SendMessage(update.Message!.Chat, $"Список {name} успешно добавлен!", replyMarkup: replyMarkup, cancellationToken: ct);
                    
                    context.CurrentStep = null;
                    return ScenarioResult.Completed;
                }

                return ScenarioResult.Transition;
            default:
                throw new ArgumentException($"Указанный шаг не поддерживается: {context.CurrentStep}");
        }
    }
}
