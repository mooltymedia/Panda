using Panda.Core.Localization;
using Panda.Core.ViewModels;
using Panda.Mobile.Controls;
using Panda.Mobile.Converters;

namespace Panda.Mobile.Views;

public partial class HomeView : ContentView
{
    private const int LeadLeaves = 34;
    private const int BaseLeaves = 7;

    private HomeViewModel? _viewModel;
    private Point? _origin;

    public HomeView()
    {
        InitializeComponent();
    }

    public event EventHandler<ChoreViewModel>? CommentRequested;

    public bool IsCommenting { get; set; }

    public void Detach()
    {
        if (_viewModel is not null)
        {
            _viewModel.Ticked -= OnTicked;
            _viewModel = null;
        }
    }

    protected override void OnBindingContextChanged()
    {
        base.OnBindingContextChanged();

        Detach();
        _viewModel = BindingContext as HomeViewModel;
        if (_viewModel is not null)
        {
            _viewModel.Ticked += OnTicked;
        }
    }

    private static Point CenterIn(VisualElement element, VisualElement ancestor)
    {
        var x = element.Width / 2;
        var y = element.Height / 2;
        for (Element? current = element; current is VisualElement visual && !ReferenceEquals(current, ancestor); current = current.Parent)
        {
            x += visual.X;
            y += visual.Y;
            if (visual.Parent is ScrollView scroll)
            {
                x -= scroll.ScrollX;
                y -= scroll.ScrollY;
            }
        }

        return new Point(x, y);
    }

    private void OnLeftTapped(object? sender, TappedEventArgs e) => _viewModel?.SelectPlayerCommand.Execute(_viewModel.Left);

    private void OnRightTapped(object? sender, TappedEventArgs e) => _viewModel?.SelectPlayerCommand.Execute(_viewModel.Right);

    private void OnCategoryTapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: CategoryTileViewModel category })
        {
            _viewModel?.SelectCategoryCommand.Execute(category);
        }
    }

    private async void OnChoreTapped(object? sender, TappedEventArgs e)
    {
        if (IsCommenting || _viewModel is null || sender is not View { BindingContext: ChoreViewModel chore } row)
        {
            return;
        }

        _origin = e.GetPosition(Leaves);
        _ = Motion.PopAsync(row);
        await _viewModel.TickCommand.ExecuteAsync(chore);
    }

    private void OnChoreSecondaryTapped(object? sender, TappedEventArgs e) => AskComment(sender, e.GetPosition(Leaves));

    private void OnChoreLongPressed(object? sender, LongPressedEventArgs e) => AskComment(sender, e.GetPosition(Leaves));

    private void AskComment(object? sender, Point? origin)
    {
        if (IsCommenting || sender is not BindableObject { BindingContext: ChoreViewModel chore })
        {
            return;
        }

        _origin = origin;
        CommentRequested?.Invoke(this, chore);
    }

    private void OnTicked(object? sender, TickedEventArgs e)
    {
        if (!Motion.IsEnabled || _viewModel is null || !IsVisible)
        {
            return;
        }

        var isLeft = _viewModel.Left?.MemberId == e.MemberId;
        var player = isLeft ? _viewModel.Left : _viewModel.Right;
        var avatar = isLeft ? LeftAvatar : RightAvatar;
        var score = isLeft ? LeftPoints : RightPoints;
        if (player is null)
        {
            return;
        }

        var target = CenterIn(score, this);
        var origin = _origin ?? target;
        _origin = null;

        avatar.Jump();
        Leaves.FlyText(TextFormat.Gain(e.Points), HexColors.ToColor(player.Dark), origin, target);
        Leaves.Burst(origin, BaseLeaves + e.Points, HexColors.ToColor(player.Main));

        if (e.LeadChanged)
        {
            Leaves.Burst(CenterIn(avatar, this), LeadLeaves, LeafLayer.Gold);
        }
    }
}
