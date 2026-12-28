using System.Collections.Concurrent;

namespace OtusTaskBot.TelegramBot.Scenarios;

public class InMemoryScenarioContextRepository : IScenarioContextRepository
{
    private readonly ConcurrentDictionary<long, ScenarioContext> _userContext = [];

    public async Task<ScenarioContext?> GetContext(long userId, CancellationToken ct)
    {
        return (_userContext!.GetValueOrDefault(userId, null));
    }

    public async Task SetContext(long userId, ScenarioContext context, CancellationToken ct)
    {
        _userContext[userId] = context;
    }

    public async Task ResetContext(long userId, CancellationToken ct)
    {
        _userContext.TryRemove(userId, out _);
    }
}
