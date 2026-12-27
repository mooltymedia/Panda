using AVFoundation;
using CoreFoundation;
using Foundation;
using Panda.Core.Localization;
using UIKit;

namespace Panda.Mobile.Services;

internal sealed class QrCameraController : UIViewController, IAVCaptureMetadataOutputObjectsDelegate
{
    private const float ButtonMargin = 24;
    private const float ButtonHeight = 52;

    private readonly AVCaptureSession _session;
    private readonly AVCaptureMetadataOutput _output;
    private readonly DispatchQueue _queue = new("panda.qr");
    private readonly TaskCompletionSource<QrScan> _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private AVCaptureVideoPreviewLayer? _preview;

    public QrCameraController(AVCaptureSession session, AVCaptureMetadataOutput output)
    {
        _session = session;
        _output = output;
        ModalPresentationStyle = UIModalPresentationStyle.FullScreen;
    }

    public Task<QrScan> Result => _completion.Task;

    public static AVCaptureSession? CreateSession(AVCaptureDevice camera, out AVCaptureMetadataOutput? output)
    {
        output = null;
        var input = AVCaptureDeviceInput.FromDevice(camera, out _);
        var session = new AVCaptureSession();
        if (input is null || !session.CanAddInput(input))
        {
            return null;
        }

        session.AddInput(input);
        var reader = new AVCaptureMetadataOutput();
        if (!session.CanAddOutput(reader))
        {
            return null;
        }

        session.AddOutput(reader);
        if (!reader.AvailableMetadataObjectTypes.HasFlag(AVMetadataObjectType.QRCode))
        {
            return null;
        }

        reader.MetadataObjectTypes = AVMetadataObjectType.QRCode;
        output = reader;
        return session;
    }

    public override void ViewDidLoad()
    {
        base.ViewDidLoad();

        var view = View!;
        view.BackgroundColor = UIColor.Black;
        _output.SetDelegate(this, DispatchQueue.MainQueue);
        _preview = new AVCaptureVideoPreviewLayer(_session) { VideoGravity = AVLayerVideoGravity.ResizeAspectFill };
        view.Layer.AddSublayer(_preview);

        var cancel = new UIButton(UIButtonType.System)
        {
            TranslatesAutoresizingMaskIntoConstraints = false,
            BackgroundColor = UIColor.White,
        };
        cancel.SetTitle(Strings.Common_Cancel, UIControlState.Normal);
        cancel.SetTitleColor(UIColor.Black, UIControlState.Normal);
        cancel.Layer.CornerRadius = 18;
        cancel.TouchUpInside += (_, _) => _completion.TrySetResult(new QrScan(QrScanOutcome.Cancelled));
        view.AddSubview(cancel);

        var area = view.SafeAreaLayoutGuide;
        NSLayoutConstraint.ActivateConstraints(
        [
            cancel.LeadingAnchor.ConstraintEqualTo(area.LeadingAnchor, ButtonMargin),
            cancel.TrailingAnchor.ConstraintEqualTo(area.TrailingAnchor, -ButtonMargin),
            cancel.BottomAnchor.ConstraintEqualTo(area.BottomAnchor, -ButtonMargin),
            cancel.HeightAnchor.ConstraintEqualTo(ButtonHeight),
        ]);

        _queue.DispatchAsync(_session.StartRunning);
    }

    public override void ViewDidLayoutSubviews()
    {
        base.ViewDidLayoutSubviews();
        if (_preview is not null)
        {
            _preview.Frame = View!.Bounds;
        }
    }

    public override void ViewDidDisappear(bool animated)
    {
        base.ViewDidDisappear(animated);
        _queue.DispatchAsync(_session.StopRunning);
        _completion.TrySetResult(new QrScan(QrScanOutcome.Cancelled));
    }

    [Export("captureOutput:didOutputMetadataObjects:fromConnection:")]
    public void DidOutputMetadataObjects(AVCaptureMetadataOutput captureOutput, AVMetadataObject[] metadataObjects, AVCaptureConnection connection)
    {
        var text = metadataObjects.OfType<AVMetadataMachineReadableCodeObject>().FirstOrDefault()?.StringValue;
        if (!string.IsNullOrEmpty(text))
        {
            _completion.TrySetResult(new QrScan(QrScanOutcome.Read, text));
        }
    }
}
