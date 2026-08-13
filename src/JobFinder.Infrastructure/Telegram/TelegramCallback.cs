using JobFinder.Domain;

namespace JobFinder.Infrastructure.Telegram;

public enum TelegramCallbackAction { Save, Ignore }

public sealed record TelegramCallback(TelegramCallbackAction Action, Guid OpportunityId)
{
    public OpportunityStatus Status => Action == TelegramCallbackAction.Save
        ? OpportunityStatus.Saved
        : OpportunityStatus.Ignored;
}

public static class TelegramCallbackParser
{
    public static bool TryParse(string? value, out TelegramCallback? callback)
    {
        callback = null;
        if (string.IsNullOrWhiteSpace(value)) return false;

        var parts = value.Split(':');
        if (parts.Length != 3 || !string.Equals(parts[0], "job", StringComparison.Ordinal)) return false;
        var action = parts[1] switch
        {
            "save" => TelegramCallbackAction.Save,
            "ignore" => TelegramCallbackAction.Ignore,
            _ => (TelegramCallbackAction?)null,
        };
        if (action is null || !Guid.TryParseExact(parts[2], "N", out var id) || id == Guid.Empty) return false;

        callback = new TelegramCallback(action.Value, id);
        return true;
    }

    public static string Format(TelegramCallbackAction action, Guid opportunityId) =>
        $"job:{(action == TelegramCallbackAction.Save ? "save" : "ignore")}:{opportunityId:N}";
}
