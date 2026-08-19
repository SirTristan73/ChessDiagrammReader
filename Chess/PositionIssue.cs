using System.Collections.Generic;

namespace ChessReader.Chess;

/// <summary>How badly a position deviates from a legal chess position.</summary>
public enum PositionIssueSeverity
{
    Warning,
    Error
}

/// <summary>
/// A single problem found by <see cref="ChessPosition.Validate"/>.
/// The message itself lives in the translation files: <see cref="MessageKey"/>
/// is looked up in <c>validation.json</c> and formatted with <see cref="Arguments"/>.
/// </summary>
public sealed record PositionIssue(
    string MessageKey,
    PositionIssueSeverity Severity,
    IReadOnlyList<object> Arguments)
{
    public static PositionIssue Error(string messageKey, params object[] arguments) =>
        new(messageKey, PositionIssueSeverity.Error, arguments);

    public static PositionIssue Warning(string messageKey, params object[] arguments) =>
        new(messageKey, PositionIssueSeverity.Warning, arguments);
}
