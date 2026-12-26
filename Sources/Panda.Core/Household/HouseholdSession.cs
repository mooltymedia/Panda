using Panda.Core.Configuration;

namespace Panda.Core.Household;

public sealed class HouseholdSession(IMemberRepository members, IPandaSettingsStore store)
{
    public IReadOnlyList<Member> Members { get; private set; } = [];

    public string? ActiveMemberId { get; private set; }

    public string Language => store.Settings.Language;

    public Member? ActiveMember => Members.FirstOrDefault(member => member.Id == ActiveMemberId);

    public async Task ReloadAsync(CancellationToken cancellationToken = default)
    {
        Members = await members.GetAllAsync(cancellationToken);

        var saved = store.Settings.ActiveMemberId;
        ActiveMemberId = Members.Any(member => member.Id == saved) ? saved : Members.Count > 0 ? Members[0].Id : null;
    }

    public void SetActive(string memberId)
    {
        if (Members.All(member => member.Id != memberId) || ActiveMemberId == memberId)
        {
            return;
        }

        ActiveMemberId = memberId;
        store.Settings.ActiveMemberId = memberId;
        store.Save();
    }
}
