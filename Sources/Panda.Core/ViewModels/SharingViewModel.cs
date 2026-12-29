using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Panda.Core.Household;
using Panda.Core.Localization;
using Panda.Core.Sync;

namespace Panda.Core.ViewModels;

public partial class SharingViewModel : ObservableObject, IDisposable
{
    private readonly SyncService _sync;
    private readonly HouseholdSession _session;
    private readonly TimeProvider _timeProvider;
    private CancellationTokenSource? _inviteCancellation;
    private bool _isInvitingAfterChoice;

    public SharingViewModel(SyncService sync, HouseholdSession session, TimeProvider timeProvider)
    {
        _sync = sync;
        _session = session;
        _timeProvider = timeProvider;
        Refresh();
    }

    public event EventHandler? HouseholdChanged;

    public event EventHandler? Left;

    public event EventHandler? MemberChosen;

    public ObservableCollection<PlayerViewModel> Profiles { get; } = [];

    public bool IsAvailable => _sync.IsAvailable;

    public bool IsPanelOpen => IsInviteVisible || IsJoinVisible || IsWhoVisible;

    [ObservableProperty]
    public partial bool IsLinked { get; set; }

    [ObservableProperty]
    public partial bool IsOffline { get; set; }

    [ObservableProperty]
    public partial string Status { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsLeaveAsked { get; set; }

    [ObservableProperty]
    public partial string LeaveError { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsInviteVisible { get; set; }

    [ObservableProperty]
    public partial string InviteCode { get; set; } = string.Empty;

    [ObservableProperty]
    public partial QrMatrix? InviteQr { get; set; }

    [ObservableProperty]
    public partial string InviteHint { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string InviteMessage { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsInviteDone { get; set; }

    [ObservableProperty]
    public partial bool IsJoinVisible { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(JoinCommand))]
    public partial string JoinCode { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string JoinError { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(JoinCommand))]
    public partial bool IsJoining { get; set; }

    [ObservableProperty]
    public partial bool WillReplace { get; set; }

    [ObservableProperty]
    public partial bool IsWhoVisible { get; set; }

    private bool CanJoin => !IsJoining && Sync.InviteCode.Normalize(JoinCode) is not null;

    public void Refresh()
    {
        IsLinked = _sync.IsLinked;
        IsOffline = IsLinked && _sync.IsOffline;
        Status = !IsLinked ? string.Empty : IsOffline ? Strings.Sharing_Status_Offline : Strings.Sharing_Status_Synced;

        if (!IsLinked)
        {
            IsLeaveAsked = false;
        }
    }

    public void Dispose()
    {
        CancelInvitation();
        GC.SuppressFinalize(this);
    }

    public async Task AcceptScanAsync(string? scanned)
    {
        if (!IsJoinVisible || IsJoining)
        {
            return;
        }

        if (Sync.InviteCode.FromQrText(scanned) is not { } code)
        {
            JoinError = Strings.Join_Error_Scan;
            return;
        }

        JoinCode = Sync.InviteCode.Format(code);
        await JoinCommand.ExecuteAsync(null);
    }

    public void ReportScanUnavailable()
    {
        if (IsJoinVisible && !IsJoining)
        {
            JoinError = Strings.Join_Error_NoScanner;
        }
    }

    private static string Describe(SyncServerException exception) =>
        exception.Failure is SyncFailure.Offline or SyncFailure.Busy ? Strings.Sharing_Error_Offline : Strings.Sharing_Error_Failed;

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task InviteAsync()
    {
        if (!IsAvailable)
        {
            return;
        }

        if (!_sync.IsLinked && !_session.IsMemberLocked && _session.Members.Count > 1)
        {
            _isInvitingAfterChoice = true;
            AskWho();
            return;
        }

        await StartInvitingAsync();
    }

    private void AskWho()
    {
        Profiles.Clear();
        foreach (var member in _session.Members)
        {
            Profiles.Add(new PlayerViewModel(member));
        }

        IsInviteVisible = false;
        IsJoinVisible = false;
        IsWhoVisible = Profiles.Count > 1;
    }

    private async Task StartInvitingAsync()
    {
        CancelInvitation();
        var cancellation = new CancellationTokenSource();
        _inviteCancellation = cancellation;

        IsLeaveAsked = false;
        IsJoinVisible = false;
        IsWhoVisible = false;
        IsInviteDone = false;
        InviteCode = string.Empty;
        InviteHint = string.Empty;
        InviteMessage = Strings.Invite_Preparing;
        IsInviteVisible = true;

        try
        {
            using var invitation = await _sync.InviteAsync(cancellation.Token);
            Refresh();

            var expiresAt = TimeZoneInfo.ConvertTime(invitation.ExpiresAt, _timeProvider.LocalTimeZone);
            InviteCode = invitation.DisplayCode;
            InviteHint = TextFormat.Fill(Strings.Invite_Expires_Format, TextFormat.Time(expiresAt));
            InviteMessage = Strings.Invite_Waiting;

            var hasJoined = await _sync.WaitForGuestAsync(invitation, cancellation.Token);

            IsInviteDone = hasJoined;
            InviteHint = string.Empty;
            InviteMessage = hasJoined ? Strings.Invite_Done : Strings.Invite_Expired;
            if (!hasJoined)
            {
                InviteCode = string.Empty;
            }
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (SyncServerException exception)
        {
            InviteCode = string.Empty;
            InviteHint = string.Empty;
            InviteMessage = Describe(exception);
        }
        finally
        {
            if (ReferenceEquals(_inviteCancellation, cancellation))
            {
                _inviteCancellation = null;
            }

            cancellation.Dispose();
        }
    }

    [RelayCommand]
    private async Task OpenJoinAsync()
    {
        if (!IsAvailable)
        {
            return;
        }

        CancelInvitation();
        IsInviteVisible = false;
        IsWhoVisible = false;
        IsLeaveAsked = false;
        JoinCode = string.Empty;
        JoinError = string.Empty;
        WillReplace = await _sync.HasLocalHouseholdAsync();
        IsJoinVisible = true;
    }

    [RelayCommand(CanExecute = nameof(CanJoin))]
    private async Task JoinAsync()
    {
        IsJoining = true;
        JoinError = string.Empty;

        try
        {
            var outcome = await _sync.JoinAsync(JoinCode);
            if (outcome != JoinOutcome.Joined)
            {
                JoinError = outcome switch
                {
                    JoinOutcome.UnknownCode => Strings.Join_Error_Unknown,
                    JoinOutcome.NoAnswer => Strings.Join_Error_NoAnswer,
                    JoinOutcome.Offline => Strings.Sharing_Error_Offline,
                    _ => Strings.Sharing_Error_Failed,
                };
                return;
            }

            await _session.ReloadAsync();
            _session.ExpectChoice();
            Refresh();

            _isInvitingAfterChoice = false;
            AskWho();
            HouseholdChanged?.Invoke(this, EventArgs.Empty);
        }
        finally
        {
            IsJoining = false;
        }
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task ChooseAsync(PlayerViewModel? profile)
    {
        if (profile is null)
        {
            return;
        }

        _session.SetActive(profile.MemberId);
        IsWhoVisible = false;
        MemberChosen?.Invoke(this, EventArgs.Empty);

        if (_isInvitingAfterChoice)
        {
            _isInvitingAfterChoice = false;
            await StartInvitingAsync();
            return;
        }

        HouseholdChanged?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void AskLeave()
    {
        LeaveError = string.Empty;
        IsLeaveAsked = true;
    }

    [RelayCommand]
    private void CancelLeave() => IsLeaveAsked = false;

    [RelayCommand]
    private async Task LeaveAsync()
    {
        CancelInvitation();
        await _sync.LeaveAsync();
        Refresh();
        Left?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private async Task EraseAsync()
    {
        CancelInvitation();
        LeaveError = string.Empty;

        try
        {
            await _sync.EraseAsync();
        }
        catch (SyncServerException exception)
        {
            LeaveError = Describe(exception);
            Refresh();
            return;
        }

        Refresh();
        Left?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void Close()
    {
        if (IsJoining)
        {
            return;
        }

        CancelInvitation();
        _isInvitingAfterChoice = false;
        IsInviteVisible = false;
        IsJoinVisible = false;
        IsWhoVisible = false;
    }

    partial void OnInviteCodeChanged(string value) =>
        InviteQr = Sync.InviteCode.Normalize(value) is { } code ? QrMatrix.Create(Sync.InviteCode.ToQrText(code)) : null;

    private void CancelInvitation()
    {
        var cancellation = _inviteCancellation;
        _inviteCancellation = null;

        try
        {
            cancellation?.Cancel();
        }
        catch (ObjectDisposedException)
        {
            return;
        }
    }
}
