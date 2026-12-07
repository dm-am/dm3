using System;
using System.Collections.Generic;
using System.Globalization;

namespace DM.Web.API.HostedServices;

/// <summary>
/// The calls the home page of a guest makes, which the warmup asks once before the instance is ready.
/// </summary>
internal static class HomePageCalls
{
    /// <summary>Paths with their queries, in the order they are asked.</summary>
    /// <remarks>
    /// The page also asks for the profile and preferences, which refuse a guest before any query. The list
    /// copies the queries the client of this tree (src/DM.Web.Client, the home page and its columns) sends,
    /// parameter for parameter: a query the page does not send warms a statement nobody runs.
    /// </remarks>
    /// <param name="now">Current moment, for the calls that name a date.</param>
    internal static IReadOnlyList<string> At(DateTimeOffset now)
    {
        var utc = now.UtcDateTime;
        var weekAgo = utc.AddDays(-7).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
        // The month a period digest among the news names: the digest of a month is written after it ends.
        var lastMonth = utc.AddMonths(-1);

        return
        [
            "/v1/stats",
            "/v1/polls?status=Active&take=3&sortBy=ends&sortOrder=asc",
            "/v1/games?sortBy=popularity&sortOrder=desc&take=10&projection=ref",
            "/v1/games?statuses=Active&recruitmentFilter=open&take=15&projection=ref",
            "/v1/games?statuses=Active&recruitmentFilter=closed&take=5&projection=ref",
            "/v1/games?statuses=Closed&closedReasonFilter=Finished&take=5&projection=ref",
            "/v1/testimonials?take=10",
            "/v1/boards/news/topics?take=2&sortBy=created&sortOrder=desc",
            $"/v1/posts?sortBy=rating&hasReviews=true&createdFromUtc={weekAgo}&take=1",
            "/v1/posts?sortBy=lastreview&hasReviews=true&take=2",
            string.Create(CultureInfo.InvariantCulture, $"/v1/leaderboards/{lastMonth.Year}/{lastMonth.Month}"),
            "/v1/games/tags",
            "/v1/blogs?sortBy=popularity&take=10&projection=ref",
            "/v1/blogs?statuses=Active&take=5&projection=ref",
            "/v1/fundraising",
            "/v1/boards",
        ];
    }
}
