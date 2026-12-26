namespace Panda.Core.ViewModels;

public sealed class TickedEventArgs(string memberId, string choreId, int points, bool leadChanged) : EventArgs
{
    public string MemberId { get; } = memberId;

    public string ChoreId { get; } = choreId;

    public int Points { get; } = points;

    public bool LeadChanged { get; } = leadChanged;
}
