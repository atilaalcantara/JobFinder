namespace JobFinder.Application.LinkedIn;

/// <summary>
/// Signals that LinkedIn rejected or no longer recognizes the persisted browser session.
/// This is operationally actionable and must not be treated as an empty search result.
/// </summary>
public sealed class LinkedInAuthenticationRequiredException(string message) : Exception(message);
