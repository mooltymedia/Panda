using AVFoundation;

namespace Panda.Mobile.Services;

public sealed class QrScanner : IQrScanner
{
    public async Task<QrScan> ScanAsync()
    {
        using var camera = AVCaptureDevice.GetDefaultDevice(AVMediaTypes.Video);
        if (camera is null
            || !await AVCaptureDevice.RequestAccessForMediaTypeAsync(AVAuthorizationMediaType.Video)
            || Platform.GetCurrentUIViewController() is not { } parent)
        {
            return new QrScan(QrScanOutcome.Unavailable);
        }

        var session = QrCameraController.CreateSession(camera, out var output);
        if (session is null || output is null)
        {
            return new QrScan(QrScanOutcome.Unavailable);
        }

        var controller = new QrCameraController(session, output);
        await parent.PresentViewControllerAsync(controller, true);
        var scan = await controller.Result;
        await controller.DismissViewControllerAsync(true);
        return scan;
    }
}
