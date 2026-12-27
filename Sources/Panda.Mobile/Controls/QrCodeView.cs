using Panda.Core.Sync;

namespace Panda.Mobile.Controls;

public sealed class QrCodeView : GraphicsView, IDrawable
{
    public static readonly BindableProperty MatrixProperty = BindableProperty.Create(
        nameof(Matrix), typeof(QrMatrix), typeof(QrCodeView), propertyChanged: OnMatrixChanged);

    private const int QuietZone = 3;
    private const float CornerShare = 0.08f;

    private static readonly Color Ink = Color.FromArgb("#1E2430");

    public QrCodeView()
    {
        Drawable = this;
        InputTransparent = true;
    }

    public QrMatrix? Matrix
    {
        get => (QrMatrix?)GetValue(MatrixProperty);
        set => SetValue(MatrixProperty, value);
    }

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        ArgumentNullException.ThrowIfNull(canvas);

        var side = Math.Min(dirtyRect.Width, dirtyRect.Height);
        if (Matrix is not { } matrix || side <= 0)
        {
            return;
        }

        var left = dirtyRect.X + ((dirtyRect.Width - side) / 2);
        var top = dirtyRect.Y + ((dirtyRect.Height - side) / 2);
        var module = side / (matrix.Size + (2 * QuietZone));

        using var path = new PathF();
        for (var row = 0; row < matrix.Size; row++)
        {
            var start = -1;
            for (var column = 0; column <= matrix.Size; column++)
            {
                if (matrix.IsDark(row, column))
                {
                    start = start < 0 ? column : start;
                    continue;
                }

                if (start < 0)
                {
                    continue;
                }

                path.AppendRectangle(
                    left + ((start + QuietZone) * module),
                    top + ((row + QuietZone) * module),
                    (column - start) * module,
                    module);
                start = -1;
            }
        }

        canvas.SaveState();
        canvas.FillColor = Colors.White;
        canvas.FillRoundedRectangle(left, top, side, side, side * CornerShare);
        canvas.Antialias = false;
        canvas.FillColor = Ink;
        canvas.FillPath(path);
        canvas.RestoreState();
    }

    private static void OnMatrixChanged(BindableObject bindable, object oldValue, object newValue) =>
        ((QrCodeView)bindable).Invalidate();
}
