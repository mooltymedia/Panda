using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Panda.Core.Cloud;
using Panda.Core.Localization;

namespace Panda.Core.ViewModels;

public partial class BackupViewModel(TimeProvider timeProvider, CloudBackup? backup = null) : ObservableObject
{
    private CloudBackupEntry? _offer;

    public event EventHandler? HouseholdRestored;

    [ObservableProperty]
    public partial bool IsAvailable { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RestoreCommand))]
    [NotifyPropertyChangedFor(nameof(CanAskReplace))]
    public partial bool HasOffer { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanAskReplace))]
    public partial bool IsReplaceAsked { get; set; }

    [ObservableProperty]
    public partial bool IsLocked { get; set; }

    [ObservableProperty]
    public partial string OfferText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string OfferHint { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Error { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Description { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Status { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanAskErase))]
    public partial bool IsOn { get; set; } = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanAskErase))]
    public partial bool IsEraseAsked { get; set; }

    [ObservableProperty]
    public partial string EraseError { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string EraseText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string EraseWarning { get; set; } = string.Empty;

    public bool CanAskErase => IsOn && !IsEraseAsked;

    public bool CanAskReplace => HasOffer && !IsReplaceAsked;

    private bool CanRestore => HasOffer;

    [RelayCommand]
    public async Task RefreshOfferAsync()
    {
        if (backup is not null && !RestoreCommand.IsRunning)
        {
            await ReadOfferAsync(backup);
        }
    }

    private async Task ReadOfferAsync(CloudBackup copies)
    {
        _offer = await ReadAsync(copies.FindOther);
        OfferText = _offer is { } entry
            ? TextFormat.Fill(Strings.Backup_Offer_Format, string.Join(" · ", entry.Info.Members), ToLocal(entry.Info.SavedAt))
            : string.Empty;
        OfferHint = _offer is { Info: { WasShared: true, KeepsLink: false } } ? Strings.Backup_Offer_Shared : string.Empty;
        HasOffer = _offer is not null;
        IsLocked = !HasOffer && await ReadAsync(() => (object?)(copies.HasLockedCopy() ? copies : null)) is not null;
    }

    public async Task RefreshStatusAsync()
    {
        if (backup is null)
        {
            return;
        }

        IsOn = backup.IsOn;
        IsReplaceAsked = false;
        Error = string.Empty;
        IsEraseAsked = false;
        EraseError = string.Empty;
        var isICloud = backup.Place == CloudBackupPlace.ICloud;
        Description = isICloud ? Strings.Backup_Place_ICloud : Strings.Backup_Place_Documents;
        EraseText = isICloud ? Strings.Backup_Erase_ICloud : Strings.Backup_Erase;
        EraseWarning = isICloud ? Strings.Backup_Erase_Confirm_ICloud : Strings.Backup_Erase_Confirm;
        try
        {
            await Task.Run(() => backup.SaveAsync());
        }
        catch (Exception exception)
        {
            Trace.TraceError(exception.ToString());
        }

        await ShowStatusAsync();
    }

    public async Task ShowStatusAsync()
    {
        if (backup is null)
        {
            return;
        }

        IsAvailable = await ReadAsync(() => (object?)(backup.IsSupported ? backup : null)) is not null;
        IsEraseAsked = IsEraseAsked && IsAvailable;
        var own = await ReadAsync(backup.FindOwn);
        Status = !backup.IsOn
            ? Strings.Backup_Off
            : backup.IsFull
            ? Strings.Backup_Full
            : own is null ? Strings.Backup_Never : TextFormat.Fill(
                backup.Place == CloudBackupPlace.ICloud ? Strings.Backup_Last_ICloud_Format : Strings.Backup_Last_Format,
                ToLocal(own.SavedAt));
        await ShowOtherHouseholdAsync(backup);
    }

    private async Task ShowOtherHouseholdAsync(CloudBackup copies)
    {
        if (RestoreCommand.IsRunning)
        {
            return;
        }

        if (IsAvailable && copies.IsOn && await IsAloneAsync(copies))
        {
            await ReadOfferAsync(copies);
        }
        else
        {
            _offer = null;
            HasOffer = false;
            IsLocked = false;
        }

        IsReplaceAsked = IsReplaceAsked && HasOffer;
    }

    private static async Task<bool> IsAloneAsync(CloudBackup copies)
    {
        try
        {
            return !await Task.Run(() => copies.IsSharedAsync());
        }
        catch (Exception exception)
        {
            Trace.TraceError(exception.ToString());
            return false;
        }
    }

    private static async Task<T?> ReadAsync<T>(Func<T?> read)
        where T : class
    {
        try
        {
            return await Task.Run(read);
        }
        catch (Exception exception)
        {
            Trace.TraceError(exception.ToString());
            return null;
        }
    }

    [RelayCommand(CanExecute = nameof(CanRestore))]
    private async Task RestoreAsync()
    {
        if (backup is null || _offer is not { } entry)
        {
            return;
        }

        Error = string.Empty;
        try
        {
            await Task.Run(() => backup.RestoreAsync(entry));
        }
        catch (Exception exception)
        {
            Trace.TraceError(exception.ToString());
            Error = IsReplaceAsked ? Strings.Backup_Change_Error : Strings.Backup_Error;
            await ReadOfferAsync(backup);
            IsReplaceAsked = false;
            return;
        }

        IsReplaceAsked = false;
        _offer = null;
        HasOffer = false;
        IsLocked = false;
        HouseholdRestored?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void AskReplace()
    {
        Error = string.Empty;
        IsReplaceAsked = true;
    }

    [RelayCommand]
    private void CancelReplace() => IsReplaceAsked = false;

    [RelayCommand]
    private void AskErase()
    {
        EraseError = string.Empty;
        IsEraseAsked = true;
    }

    [RelayCommand]
    private void CancelErase() => IsEraseAsked = false;

    [RelayCommand]
    private Task EraseAsync() => ChangeAsync(copy => copy.EraseAsync());

    [RelayCommand]
    private Task TurnOnAsync() => ChangeAsync(copy => copy.TurnOnAsync());

    private async Task ChangeAsync(Func<CloudBackup, Task> change)
    {
        if (backup is null)
        {
            return;
        }

        try
        {
            await Task.Run(() => change(backup));
        }
        catch (Exception exception)
        {
            Trace.TraceError(exception.ToString());
            EraseError = Strings.Backup_Change_Error;
            return;
        }

        await RefreshStatusAsync();
    }

    private DateTimeOffset ToLocal(DateTimeOffset instant) => TimeZoneInfo.ConvertTime(instant, timeProvider.LocalTimeZone);
}
