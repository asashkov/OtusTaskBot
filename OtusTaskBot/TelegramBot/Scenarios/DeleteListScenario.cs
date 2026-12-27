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
        return scenario == ScenarioType.DeleteList;
    }

    public async Task<ScenarioResult> HandleMessageAsync(ITelegramBotClient bot, ScenarioContext context, Update update, CancellationToken ct)
    {
        switch (context.CurrentStep)
        {
            case null:
                var toDoUser = await userService.GetUser(update.CallbackQuery!.From!.Id, ct);
                context.Data["user"] = toDoUser!;
                context.UserId = toDoUser!.TelegramUserId;

                var toDoLists = await toDoListService.GetUserLists(toDoUser.UserId, ct);
                var toDoListButtons = new List<InlineKeyboardButton>();

                for (int i = 0; i < toDoLists.Count; i++)
                {
                    toDoListButtons.Add(InlineKeyboardButton.WithCallbackData(
                        $"{toDoLists[i].Name}",
                        new ToDoListCallbackDto { Action = "withList", ToDoListId = toDoLists[i].Id }.ToString())
                    );
                }

                InlineKeyboardMarkup inlineKeyboard = new(
                    new[]
                    {
                        toDoListButtons.ToArray()
                    }
                );

                await bot.SendMessage(update.CallbackQuery!.Message!.Chat, "Выберете список для удаления:", replyMarkup: inlineKeyboard, cancellationToken: ct);
                context.CurrentStep = "Approve";

                return ScenarioResult.Transition;
            case "Approve":
                var callbackDto = ToDoListCallbackDto.FromString(update.CallbackQuery!.Data!);
                var toDoList = await toDoListService.Get((Guid)callbackDto.ToDoListId!, ct);

                inlineKeyboard = new(
                    new[]
                    {
                        new[]
                        {
                            InlineKeyboardButton.WithCallbackData("✅Да", new ToDoListCallbackDto { Action = "yes", ToDoListId = toDoList!.Id }.ToString()),
                            InlineKeyboardButton.WithCallbackData("❌Нет", new ToDoListCallbackDto { Action = "no", ToDoListId = null }.ToString())
                        }
                    }
                );

                await bot.SendMessage(
                    update.CallbackQuery!.Message!.Chat,
                    $"Подтверждаете удаление списка {toDoList!.Name} и всех его задач?",
                    replyMarkup: inlineKeyboard, cancellationToken: ct);

                context.CurrentStep = "Delete";

                return ScenarioResult.Transition;
                
            case "Delete":
                callbackDto = ToDoListCallbackDto.FromString(update.CallbackQuery!.Data!);
                
                var replyMarkup = (ReplyMarkup)context.Data["keyboard"];

                switch (callbackDto.Action)
                {
                    case "yes":
                        toDoUser = (ToDoUser)context.Data["user"];
                        toDoList = await toDoListService.Get((Guid)callbackDto.ToDoListId!, ct);
                        var items = await toDoService.GetByUserIdAndList(toDoUser.UserId, toDoList!.Id, ct);

                        foreach (var item in items)
                        {
                            await toDoService.Delete(item.Id, ct);
                        }

                        await toDoListService.Delete(toDoList!.Id, ct);
                        await bot.SendMessage(
                            update.CallbackQuery.Message!.Chat,
                            $"Список {toDoList.Name} и задачи из него успешно удалены!",
                            replyMarkup: replyMarkup,
                            cancellationToken: ct
                        );
                        break;
                    case "no":
                        await bot.SendMessage(update.CallbackQuery.Message!.Chat, "Удаление отменено", replyMarkup: replyMarkup, cancellationToken: ct);
                        break;
                }

                context.CurrentStep = null;
                return ScenarioResult.Completed;
            default:
                throw new ArgumentException($"Указанный шаг не поддерживается: {context.CurrentStep}");
        }
    }
}
