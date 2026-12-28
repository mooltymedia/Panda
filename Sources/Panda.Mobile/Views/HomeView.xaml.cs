using System.ComponentModel;
using Panda.Core.Localization;
using Panda.Core.ViewModels;
using Panda.Mobile.Controls;
using Panda.Mobile.Converters;

namespace Panda.Mobile.Views;

public partial class HomeView : ContentView
{
    private const int LeadLeaves = 34;
    private const int BaseLeaves = 7;
    private const int TileColumns = 2;
    private const double TileSpaceAroundText = 76;
    private const double TallestTile = 156;
    private const double TilesBottomMargin = 12;
    private const double SlideDistance = 36;

    private HomeViewModel? _viewModel;
    private Point? _origin;
    private double _tileHeight = 132;
    private bool _isShowingChores;

    public HomeView()
    {
        InitializeComponent();
        Scroll.SizeChanged += OnLayoutChanged;
        Summary.SizeChanged += OnLayoutChanged;
        CategoryGrid.PropertyChanged += OnCategoryGridChanged;
    }

    public bool ShowCategories()
    {
        if (!_isShowingChores)
        {
            return false;
        }

        _ = SwitchAsync(false);
        return true;
    }

    public void Detach()
    {
        if (_viewModel is not null)
        {
            _viewModel.Ticked -= OnTicked;
            _viewModel.PropertyChanged -= OnViewModelChanged;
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
            _viewModel.PropertyChanged += OnViewModelChanged;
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

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(HomeViewModel.SelectedCategory) && _viewModel?.SelectedCategory is null)
        {
            ShowCategories();
        }
    }

    private void OnLayoutChanged(object? sender, EventArgs e) => Dispatcher.Dispatch(FitTiles);

    private void OnCategoryGridChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(Y))
        {
            Dispatcher.Dispatch(FitTiles);
        }
    }

    private void OnTileAdded(object? sender, ElementEventArgs e)
    {
        if (e.Element is View tile)
        {
            tile.HeightRequest = _tileHeight;
        }

        Dispatcher.Dispatch(FitTiles);
    }

    private void FitTiles()
    {
        var count = CategoryGrid.Children.Count;
        if (_isShowingChores || count == 0 || Scroll.Height <= 0)
        {
            return;
        }

        var rows = (count + TileColumns - 1) / TileColumns;
        var available = Scroll.Height - CategoryGrid.Y - TilesBottomMargin;
        var smallest = Math.Ceiling(TileSpaceAroundText + MeasureTileText());
        var height = Math.Max(smallest, Math.Min(Math.Floor(available / rows), TallestTile));
        if (Math.Abs(height - _tileHeight) < 1)
        {
            return;
        }

        _tileHeight = height;
        foreach (var tile in CategoryGrid.Children.OfType<View>())
        {
            tile.HeightRequest = height;
        }
    }

    private double MeasureTileText() =>
        CategoryGrid.Children[0] is IVisualTreeElement tile && tile.GetVisualTreeDescendants().OfType<VerticalStackLayout>().FirstOrDefault() is { } text
            ? text.Measure(double.PositiveInfinity, double.PositiveInfinity).Height
            : 0;

    private async Task SwitchAsync(bool showChores)
    {
        if (_isShowingChores == showChores)
        {
            return;
        }

        _isShowingChores = showChores;
        VisualElement leaving = showChores ? CategoryGrid : ChoresPanel;
        VisualElement entering = showChores ? ChoresPanel : CategoryGrid;

        if (Motion.IsEnabled)
        {
            await leaving.FadeToAsync(0, 90, Easing.CubicIn);
            entering.Opacity = 0;
            entering.TranslationX = showChores ? SlideDistance : -SlideDistance;
        }

        CategoryGrid.IsVisible = !_isShowingChores;
        ChoresPanel.IsVisible = _isShowingChores;
        await Scroll.ScrollToAsync(0, 0, false);

        if (Motion.IsEnabled)
        {
            await Task.WhenAll(
                entering.FadeToAsync(1, 160, Easing.CubicOut),
                entering.TranslateToAsync(0, 0, 180, Easing.CubicOut));
        }

        CategoryGrid.Opacity = 1;
        ChoresPanel.Opacity = 1;
        CategoryGrid.TranslationX = 0;
        ChoresPanel.TranslationX = 0;
        FitTiles();
    }

    private void OnLeftTapped(object? sender, TappedEventArgs e) => _viewModel?.SelectPlayerCommand.Execute(_viewModel.Left);

    private void OnRightTapped(object? sender, TappedEventArgs e) => _viewModel?.SelectPlayerCommand.Execute(_viewModel.Right);

    private async void OnCategoryTapped(object? sender, TappedEventArgs e)
    {
        if (_viewModel is null || sender is not View { BindingContext: CategoryTileViewModel category } tile)
        {
            return;
        }

        _viewModel.SelectCategoryCommand.Execute(category);
        await Motion.PopAsync(tile);
        await SwitchAsync(true);
    }

    private void OnBackTapped(object? sender, TappedEventArgs e) => ShowCategories();

    private async void OnChoreTapped(object? sender, TappedEventArgs e)
    {
        if (_viewModel is null || sender is not View { BindingContext: ChoreViewModel chore } row)
        {
            return;
        }

        _origin = e.GetPosition(Leaves);
        _ = Motion.PopAsync(row);
        await _viewModel.TickCommand.ExecuteAsync(chore);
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
