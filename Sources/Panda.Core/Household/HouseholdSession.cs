using Panda.Core.Configuration;
using Panda.Core.Sync;

namespace Panda.Core.Household;

public sealed class HouseholdSession(IMemberRepository members, IPandaSettingsStore store, SyncService sync)
{
    public IReadOnlyList<Member> Members { get; private set; } = [];

    public string? ActiveMemberId { get; private set; }

    public string Language => store.Settings.Language;

    public Member? ActiveMember => Members.FirstOrDefault(member => member.Id == ActiveMemberId);

    public bool IsShared => sync.IsLinked;

    public bool IsMemberLocked => !store.Settings.IsMemberUnconfirmed;

    public IReadOnlyList<Member> Players => [.. Members.OrderByDescending(member => member.Id == ActiveMemberId)];

    public async Task ReloadAsync(CancellationToken cancellationToken = default)
    {
        Members = await members.GetAllAsync(cancellationToken);

        var saved = store.Settings.ActiveMemberId;
        ActiveMemberId = Members.Any(member => member.Id == saved) ? saved : Members.Count > 0 ? Members[0].Id : null;
        Settle();
    }

    public void ExpectChoice()
    {
        store.Settings.IsMemberUnconfirmed = true;
        store.Save();
    }

    public void SetActive(string memberId)
    {
        if (Members.All(member => member.Id != memberId) || (ActiveMemberId == memberId && !store.Settings.IsMemberUnconfirmed))
        {
            return;
        }

        ActiveMemberId = memberId;
        store.Settings.ActiveMemberId = memberId;
        store.Settings.IsMemberSettled = true;
        store.Settings.IsMemberUnconfirmed = false;
        store.Save();
    }

    private void Settle()
    {
        if (Members.Count == 0 || store.Settings.IsMemberSettled || store.Settings.IsMemberUnconfirmed)
        {
            return;
        }

        if (!IsShared)
        {
            ActiveMemberId = Members[0].Id;
        }

        store.Settings.ActiveMemberId = ActiveMemberId ?? string.Empty;
        store.Settings.IsMemberSettled = true;
        store.Save();
    }
}
