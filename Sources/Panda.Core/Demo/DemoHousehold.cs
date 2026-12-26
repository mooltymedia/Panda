using Dapper;
using Panda.Core.Chores;
using Panda.Core.Data;
using Panda.Core.Household;
using Panda.Core.Weeks;

namespace Panda.Core.Demo;

public sealed class DemoHousehold(
    ISqliteConnectionFactory connectionFactory,
    IMemberRepository members,
    IChoreRepository chores,
    TimeProvider timeProvider)
{
    private const int WeekCount = 9;
    private const int Seed = 2026;

    private static readonly string[] ShownCategories = ["outdoors", "children", "pets"];

    public async Task<bool> SeedAsync(CancellationToken cancellationToken = default)
    {
        if ((await members.GetAllAsync(cancellationToken)).Count > 0)
        {
            return false;
        }

        var first = await members.AddAsync("Léa", MemberColors.Bamboo, cancellationToken);
        var second = await members.AddAsync("Tom", MemberColors.Mandarin, cancellationToken);
        foreach (var categoryId in ShownCategories)
        {
            await chores.SetCategoryHiddenAsync(categoryId, isHidden: false, cancellationToken);
        }

        var available = (await chores.GetCategoriesAsync(null, cancellationToken: cancellationToken))
            .SelectMany(category => category.Chores)
            .ToList();

        var now = timeProvider.GetLocalNow();
        var today = DateOnly.FromDateTime(now.DateTime);
        var firstWeek = Week.Of(today).AddWeeks(1 - WeekCount);
        var random = new Random(Seed);

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        for (var day = firstWeek.Start; day <= today; day = day.AddDays(1))
        {
            var weekIndex = (day.DayNumber - firstWeek.Start.DayNumber) / 7;
            var energies = new[]
            {
                (Member: first, Energy: 1 + (0.4 * Math.Sin(weekIndex * 1.7))),
                (Member: second, Energy: 1 + (0.4 * Math.Cos(weekIndex * 1.3))),
            };

            foreach (var (member, energy) in energies)
            {
                var count = (int)Math.Round(random.Next(1, 4) * energy);
                for (var index = 0; index < count; index++)
                {
                    var chore = available[random.Next(available.Count)];
                    var local = day.ToDateTime(new TimeOnly(random.Next(7, 22), random.Next(0, 60)));
                    var instant = new DateTimeOffset(local, timeProvider.LocalTimeZone.GetUtcOffset(local));
                    if (instant > now)
                    {
                        instant = now.AddMinutes(-random.Next(1, 90));
                    }

                    await connection.ExecuteAsync(new CommandDefinition(
                        """
                        INSERT INTO ticks (id, member_id, chore_id, points, done_on, done_at, created_at, updated_at)
                        VALUES (@Id, @MemberId, @ChoreId, @Points, @DoneOn, @DoneAt, @DoneAt, @DoneAt);
                        """,
                        new
                        {
                            Id = Guid.NewGuid().ToString("N"),
                            MemberId = member.Id,
                            ChoreId = chore.Id,
                            chore.Points,
                            DoneOn = SqlDates.ToSql(DateOnly.FromDateTime(instant.DateTime)),
                            DoneAt = instant.ToUniversalTime(),
                        },
                        transaction,
                        cancellationToken: cancellationToken));
                }
            }
        }

        await transaction.CommitAsync(cancellationToken);
        return true;
    }
}
