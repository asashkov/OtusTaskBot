using OtusTaskBot.Core.Entities;

namespace OtusTaskBot.TelegramBot.Scenarios;

public class ScenarioContext(ScenarioType scenario)
{
    public long UserId { get; set; }

    public ScenarioType CurrentScenario { get; set; } = scenario;

    public string? CurrentStep { get; set; }

    public Dictionary<string, object> Data { get; set; } = [];
}
