using OtusTaskBot.Core.Entities;
using OtusTaskBot.Core.Services;
using OtusTaskBot.TelegramBot.Dto;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.ReplyMarkups;

namespace OtusTaskBot.TelegramBot.Scenarios;

internal class DeleteListScenario(IUserService userService, IToDoListService toDoListService, IToDoService toDoService) : IScenario
{
    public bool CanHandle(ScenarioType scenario)
    {
        return Enum.IsDefined<ScenarioType>(scenario);
    }

    public async Task<ScenarioResult> HandleMessageAsync(ITelegramBotClient bot, ScenarioContext context, Update update, CancellationToken ct)
    {
        InlineKeyboardMarkup inlineKeyboard;

        switch (context.CurrentStep)
        {
            case null:
                var toDoUser = await userService.GetUser(update.Message!.From!.Id, ct);
                context.Data["user"] = toDoUser!;
                context.UserId = update.Message!.From!.Id;

                inlineKeyboard = new(
                    new[]
                    {
                        new[]
                        {
                            InlineKeyboardButton.WithCallbackData("❌Удалить", "deletelist")
                        }
                    }
                );

                await bot.SendMessage(update.CallbackQuery!.ChatInstance, "Выберете список для удаления:", replyMarkup: inlineKeyboard, cancellationToken: ct);
                context.CurrentStep = "Approve";

                return ScenarioResult.Transition;
            case "Approve":
                var listGuid = ((ToDoListCallbackDto)context.Data["callbackDto"]).ToDoListId;
                var toDoList = await toDoListService.Get((Guid)listGuid!, ct);
                context.Data["toDoList"] = toDoList!;

                inlineKeyboard = new(
                    new[]
                    {
                        new[]
                        {
                            InlineKeyboardButton.WithCallbackData("✅Да", "yes"),
                            InlineKeyboardButton.WithCallbackData("❌Нет", "no")
                        }
                    }
                );

                await bot.SendMessage(
                    update.CallbackQuery!.ChatInstance,
                    "Подтверждаете удаление списка {toDoList.Name} и всех его задач?",
                    replyMarkup: inlineKeyboard, cancellationToken: ct);

                context.CurrentStep = "Delete";

                return ScenarioResult.Transition;
            case "Delete":
                var replyMarkup = (ReplyMarkup)context.Data["keyboard"];

                switch (update.CallbackQuery!.Data)
                {
                    case "yes":
                        var user = (ToDoUser)context.Data["user"];
                        var list = (ToDoList)context.Data["toDoList"];
                        var items = await toDoService.GetByUserIdAndList(user.UserId, list.Id, ct);

                        foreach (var item in items)
                        {
                            await toDoService.Delete(item.Id, ct);
                        }

                        await toDoListService.Delete(list.Id, ct);
                        await bot.SendMessage(update.CallbackQuery!.ChatInstance, $"Список и задачи из него успешно удалены!", replyMarkup: replyMarkup, cancellationToken: ct);
                        break;
                    case "no":
                        await bot.SendMessage(update.CallbackQuery!.ChatInstance, "Удаление отменено", replyMarkup: replyMarkup, cancellationToken: ct);
                        break;
                }

                context.CurrentStep = null;
                return ScenarioResult.Completed;
            default:
                throw new ArgumentException($"Указанный шаг не поддерживается: {context.CurrentStep}");
        }
    }
}
