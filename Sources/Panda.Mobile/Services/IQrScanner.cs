namespace Panda.Mobile.Services;

public enum QrScanOutcome
{
    Read,
    Cancelled,
    Unavailable,
}

public interface IQrScanner
{
    Task<QrScan> ScanAsync();
}

public sealed record QrScan(QrScanOutcome Outcome, string? Text = null);
