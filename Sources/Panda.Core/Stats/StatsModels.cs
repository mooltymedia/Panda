using Panda.Core.Weeks;

namespace Panda.Core.Stats;

public sealed record MemberScore(string MemberId, int Points, int TodayPoints);

public sealed record WeekPoints(Week Week, IReadOnlyDictionary<string, int> Points)
{
    public int For(string memberId) => Points.GetValueOrDefault(memberId);
}

public sealed record CategoryPoints(string CategoryId, IReadOnlyDictionary<string, int> Points)
{
    public int Total => Points.Values.Sum();

    public int For(string memberId) => Points.GetValueOrDefault(memberId);
}

public sealed record WinStreak(string MemberId, int Weeks);

public sealed record WeekStanding(string? LeaderId, int Gap)
{
    public bool IsTie => LeaderId is null;

    public static WeekStanding From(IEnumerable<KeyValuePair<string, int>> points)
    {
        ArgumentNullException.ThrowIfNull(points);

        var ranked = points.OrderByDescending(item => item.Value).ToList();
        if (ranked.Count == 0 || ranked[0].Value <= 0)
        {
            return new WeekStanding(null, 0);
        }

        var runnerUp = ranked.Count > 1 ? ranked[1].Value : 0;
        return ranked[0].Value == runnerUp
            ? new WeekStanding(null, 0)
            : new WeekStanding(ranked[0].Key, ranked[0].Value - runnerUp);
    }

    public static WeekStanding From(IEnumerable<MemberScore> scores)
    {
        ArgumentNullException.ThrowIfNull(scores);

        return From(scores.Select(score => KeyValuePair.Create(score.MemberId, score.Points)));
    }
}
