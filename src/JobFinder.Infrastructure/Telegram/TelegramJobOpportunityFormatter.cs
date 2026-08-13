using System.Net;
using System.Text.RegularExpressions;
using JobFinder.Application.Persistence;
using JobFinder.Domain;

namespace JobFinder.Infrastructure.Telegram;

public static class TelegramJobOpportunityFormatter
{
    public const int MaximumTextLength = 3_500;
    private const int MaximumSummaryLength = 480;
    private static readonly Regex JobOpeningLine = new(
        "^(?:[🚀✨💼📢]*\\s*)?(?:we.?re hiring|we are hiring|hiring:|vacante nueva|buscamos|estamos contratando|contratando|vaga(?:\\s+remota|\\s+home office|\\s+para)?|oportunidade)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static TelegramNotification Format(PersistedJobOpportunity persisted)
    {
        ArgumentNullException.ThrowIfNull(persisted);
        var opportunity = persisted.Opportunity;
        List<string> lines = ["<b>✨ New opportunity</b>"];
        Add(lines, "💼 Role", opportunity.Title);
        Add(lines, "🏢 Company", opportunity.Company);
        Add(lines, "📍 Location", opportunity.Location);
        Add(lines, "🕒 Posted", opportunity.PublishedAgoRaw);
        lines.Add($"<b>🔎 Found via:</b> {SourceLabel(opportunity.Source)}");

        if (!string.IsNullOrWhiteSpace(opportunity.AuthorName)
            && !string.Equals(opportunity.AuthorName, opportunity.Company, StringComparison.OrdinalIgnoreCase))
        {
            lines.Add($"<b>👤 Posted by:</b> {WebUtility.HtmlEncode(opportunity.AuthorName)}");
        }

        var summary = SelectSummary(opportunity);
        if (!string.IsNullOrWhiteSpace(summary))
        {
            lines.Add($"<b>📝 Summary</b>\n{WebUtility.HtmlEncode(Truncate(summary.Trim(), MaximumSummaryLength))}");
        }

        var application = ApplicationLabel(opportunity);
        if (application is not null) lines.Add($"<b>🎯 Apply:</b> {application}");
        if (opportunity.ContactEmails.Count > 0)
        {
            var emails = string.Join(" • ", opportunity.ContactEmails.Take(3).Select(email => $"<a href=\"mailto:{EscapeAttribute(email)}\">{WebUtility.HtmlEncode(email)}</a>"));
            lines.Add($"<b>✉️ Contact:</b> {emails}");
        }

        var html = Truncate(string.Join("\n", lines), MaximumTextLength);
        var buttons = new List<IReadOnlyList<TelegramButton>>();
        var links = new List<TelegramButton>();
        var primaryUrl = opportunity.ApplyUrl ?? opportunity.JobUrl ?? opportunity.PostUrl ?? opportunity.ExternalUrls.FirstOrDefault();
        if (primaryUrl is not null) links.Add(new TelegramButton(PrimaryLinkLabel(opportunity), Url: primaryUrl));
        if (opportunity.AuthorProfileUrl is not null) links.Add(new TelegramButton("👤 View poster", Url: opportunity.AuthorProfileUrl));
        if (links.Count > 0) buttons.Add(links);
        buttons.Add(
        [
            new TelegramButton("⭐ Save", TelegramCallbackParser.Format(TelegramCallbackAction.Save, persisted.Id)),
            new TelegramButton("🗑 Dismiss", TelegramCallbackParser.Format(TelegramCallbackAction.Ignore, persisted.Id)),
        ]);
        return new TelegramNotification(html, buttons);
    }

    private static void Add(List<string> lines, string label, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value)) lines.Add($"<b>{label}:</b> {WebUtility.HtmlEncode(value)}");
    }

    private static string EscapeAttribute(string value) => WebUtility.HtmlEncode(value).Replace("\"", "&quot;", StringComparison.Ordinal);

    private static string SourceLabel(JobSource source) => source switch
    {
        JobSource.LinkedInJob => "LinkedIn Jobs",
        JobSource.LinkedInPost => "LinkedIn post",
        _ => source.ToString(),
    };

    private static string? ApplicationLabel(JobOpportunity opportunity)
    {
        if (opportunity.ApplyUrl is not null) return "External application link";
        if (opportunity.JobUrl is not null) return "LinkedIn Jobs";
        if (opportunity.ContactEmails.Count > 0) return "Email contact";
        if (opportunity.ExternalUrls.Count > 0) return "External website";
        return null;
    }

    private static string PrimaryLinkLabel(JobOpportunity opportunity) => opportunity.ApplyUrl is not null
        ? "🎯 Apply externally"
        : opportunity.JobUrl is not null ? "🔗 View on LinkedIn"
        : opportunity.PostUrl is not null ? "🔗 View post" : "🔗 Open website";

    private static string? SelectSummary(JobOpportunity opportunity)
    {
        if (opportunity.Source == JobSource.LinkedInPost && !string.IsNullOrWhiteSpace(opportunity.PostText))
        {
            var postBody = ExtractJobBody(opportunity.PostText);
            if (!string.IsNullOrWhiteSpace(postBody)) return postBody;
        }

        return opportunity.Description ?? opportunity.PostText;
    }

    private static string ExtractJobBody(string postText)
    {
        var lines = postText.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var startIndex = lines.Select((line, index) => new { line, index })
            .Where(item => item.index >= 3 && JobOpeningLine.IsMatch(item.line))
            .Select(item => item.index)
            .DefaultIfEmpty(-1)
            .First();
        return startIndex < 0 ? postText.Trim() : string.Join('\n', lines[startIndex..]);
    }

    private static string Truncate(string value, int maximum)
    {
        if (value.Length <= maximum) return value;
        var length = maximum - 1;
        if (char.IsHighSurrogate(value[length])) length--;
        return value[..length] + "…";
    }
}
