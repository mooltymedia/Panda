using Android.Content;
using Android.Gms.Common;
using Android.Gms.Common.ModuleInstall;
using Android.Gms.Tasks;
using Xamarin.Google.MLKit.Vision.Barcode.Common;
using Xamarin.Google.MLKit.Vision.CodeScanner;

namespace Panda.Mobile.Services;

public sealed class QrScanner : IQrScanner
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(45);

    public async Task<QrScan> ScanAsync()
    {
        try
        {
            var context = Platform.CurrentActivity ?? Android.App.Application.Context;
            if (!HasGoogleServices(context))
            {
                return new QrScan(QrScanOutcome.Unavailable);
            }

            var options = new GmsBarcodeScannerOptions.Builder()
                .SetBarcodeFormats(Barcode.FormatQrCode)
                .EnableAutoZoom()
                .Build();
            var scanner = GmsBarcodeScanning.GetClient(context, options);

            return await PrepareAsync(context, scanner) ? await ReadAsync(scanner) : new QrScan(QrScanOutcome.Unavailable);
        }
        catch (Java.Lang.Exception)
        {
            return new QrScan(QrScanOutcome.Unavailable);
        }
        catch (TimeoutException)
        {
            return new QrScan(QrScanOutcome.Unavailable);
        }
    }

    private static bool HasGoogleServices(Context context) =>
        GoogleApiAvailability.Instance.IsGooglePlayServicesAvailable(context)
            is not (ConnectionResult.ServiceMissing or ConnectionResult.ServiceDisabled or ConnectionResult.ServiceInvalid);

    private static async Task<bool> PrepareAsync(Context context, IGmsBarcodeScanner scanner)
    {
        var completion = new TaskCompletionSource<bool>();
        var watcher = new InstallWatcher(completion);
        var client = ModuleInstall.GetClient(context);
        var request = ModuleInstallRequest.NewBuilder().AddApi(scanner).SetListener(watcher).Build();

        try
        {
            client.InstallModules(request).AddOnSuccessListener(watcher).AddOnFailureListener(watcher);
            return await completion.Task.WaitAsync(Patience);
        }
        finally
        {
            client.UnregisterListener(watcher);
        }
    }

    private static Task<QrScan> ReadAsync(IGmsBarcodeScanner scanner)
    {
        var completion = new TaskCompletionSource<QrScan>();
        var listener = new ScanListener(completion);
        scanner.StartScan().AddOnSuccessListener(listener).AddOnCanceledListener(listener).AddOnFailureListener(listener);
        return completion.Task;
    }

    private sealed class InstallWatcher(TaskCompletionSource<bool> completion)
        : Java.Lang.Object, IOnSuccessListener, IOnFailureListener, IInstallStatusListener
    {
        public void OnSuccess(Java.Lang.Object? result)
        {
            if (result is ModuleInstallResponse response && response.AreModulesAlreadyInstalled())
            {
                completion.TrySetResult(true);
            }
        }

        public void OnFailure(Java.Lang.Exception e) => completion.TrySetResult(false);

        public void OnInstallStatusUpdated(ModuleInstallStatusUpdate update)
        {
            ArgumentNullException.ThrowIfNull(update);

            var state = update.InstallStateCode();
            if (state == ModuleInstallStatusUpdate.InstallState.StateCompleted)
            {
                completion.TrySetResult(true);
            }
            else if (state is ModuleInstallStatusUpdate.InstallState.StateCanceled or ModuleInstallStatusUpdate.InstallState.StateFailed)
            {
                completion.TrySetResult(false);
            }
        }
    }

    private sealed class ScanListener(TaskCompletionSource<QrScan> completion)
        : Java.Lang.Object, IOnSuccessListener, IOnCanceledListener, IOnFailureListener
    {
        public void OnSuccess(Java.Lang.Object? result) =>
            completion.TrySetResult(new QrScan(QrScanOutcome.Read, (result as Barcode)?.RawValue));

        public void OnCanceled() => completion.TrySetResult(new QrScan(QrScanOutcome.Cancelled));

        public void OnFailure(Java.Lang.Exception e) => completion.TrySetResult(new QrScan(QrScanOutcome.Unavailable));
    }
}
