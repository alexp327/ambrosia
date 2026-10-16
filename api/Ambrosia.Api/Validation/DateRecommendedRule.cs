using System.Globalization;
using FluentValidation;

namespace Ambrosia.Api.Validation;

/// <summary>
/// How a Date Recommended is written by a client, and what one may be. It
/// arrives as text rather than a date so that a bad shape is a message keyed
/// by the field, not a body that fails to bind, and so that an edit can clear
/// it with an empty string the way it clears a Recommender.
///
/// Backlog Entries and Reviews take a Date Recommended under the same rule, so
/// it is written once, here, rather than in either feature: a second copy would
/// be a second place for the two to drift apart, and a home in one feature
/// would have the other import across slices.
///
/// "Not in the future" is checked here rather than in the entity: it needs a
/// clock, and the day is the server's, in UTC, as every other day it reads is.
/// </summary>
public static class DateRecommendedRule
{
    /// <summary>A day as the contract writes one, or null when it is empty or not one.</summary>
    public static DateOnly? Parse(string? written) =>
        DateOnly.TryParseExact(written, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
            ? day
            : null;

    /// <summary>Empty is allowed, and means none.</summary>
    public static IRuleBuilderOptions<T, string?> MustBeADateRecommended<T>(
        this IRuleBuilder<T, string?> rule,
        TimeProvider time) =>
        rule
            .Must(written => string.IsNullOrEmpty(written) || Parse(written) is not null)
            .WithMessage((_, written) => $"'{written}' is not a date. Use YYYY-MM-DD.")
            .Must(written => Parse(written) is not { } day || day <= DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime))
            .WithMessage("A Date Recommended cannot be in the future.");
}
