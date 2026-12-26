using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Panda.Converters;
using Panda.Core.Localization;
using Panda.Core.Ticks;
using Panda.Core.ViewModels;
using Panda.Services;

namespace Panda.Views;

public partial class HomeView : UserControl
{
    public static readonly DependencyProperty IsAnimatedProperty = DependencyProperty.Register(
        nameof(IsAnimated), typeof(bool), typeof(HomeView), new PropertyMetadata(true));

    private const int LeadLeaves = 34;
    private const int BaseLeaves = 7;

    private HomeViewModel? _viewModel;
    private ChoreViewModel? _commentChore;
    private Point? _origin;

    public HomeView()
    {
        InitializeComponent();
        CommentBox.MaxLength = TickService.MaxCommentLength;
        DataContextChanged += OnDataContextChanged;
    }

    public bool IsAnimated
    {
        get => (bool)GetValue(IsAnimatedProperty);
        set => SetValue(IsAnimatedProperty, value);
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_viewModel is not null)
        {
            _viewModel.Ticked -= OnTicked;
        }

        _viewModel = e.NewValue as HomeViewModel;
        if (_viewModel is not null)
        {
            _viewModel.Ticked += OnTicked;
        }
    }

    private async void OnChoreClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: ChoreViewModel chore } button || _viewModel is null)
        {
            return;
        }

        RememberOrigin(button);
        Pop(button);
        await _viewModel.TickCommand.ExecuteAsync(chore);
    }

    private void OnChoreRightClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is not Button { DataContext: ChoreViewModel chore } button)
        {
            return;
        }

        RememberOrigin(button);
        _commentChore = chore;
        CommentChore.Text = $"{chore.Name}  ·  {chore.PointsText}";
        CommentBox.Text = string.Empty;
        CommentPanel.Visibility = Visibility.Visible;
        CommentBox.Focus();
        e.Handled = true;
    }

    private async void OnCommentConfirm(object sender, RoutedEventArgs e) => await ConfirmCommentAsync();

    private void OnCommentCancel(object sender, RoutedEventArgs e) => CloseComment();

    private void OnCommentBackgroundClick(object sender, MouseButtonEventArgs e)
    {
        if (ReferenceEquals(e.OriginalSource, CommentPanel))
        {
            CloseComment();
        }
    }

    private async void OnCommentKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            await ConfirmCommentAsync();
        }
        else if (e.Key == Key.Escape)
        {
            e.Handled = true;
            CloseComment();
        }
    }

    private async Task ConfirmCommentAsync()
    {
        var chore = _commentChore;
        var comment = CommentBox.Text.Trim();
        CloseComment();

        if (chore is not null && _viewModel is not null)
        {
            await _viewModel.TickWithCommentAsync(chore, comment.Length == 0 ? null : comment);
        }
    }

    private void CloseComment()
    {
        _commentChore = null;
        CommentPanel.Visibility = Visibility.Collapsed;
    }

    private void RememberOrigin(Button button) =>
        _origin = button.TranslatePoint(new Point(button.ActualWidth - 36, button.ActualHeight / 2), Effects);

    private void Pop(Button button)
    {
        if (!IsAnimated)
        {
            return;
        }

        var scale = new ScaleTransform(1, 1);
        button.RenderTransform = scale;

        var animation = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromSeconds(0.38) };
        animation.KeyFrames.Add(new EasingDoubleKeyFrame(0.93, KeyTime.FromPercent(0.25), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
        animation.KeyFrames.Add(new EasingDoubleKeyFrame(1.05, KeyTime.FromPercent(0.6), new QuadraticEase { EasingMode = EasingMode.EaseOut }));
        animation.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromPercent(1), new QuadraticEase { EasingMode = EasingMode.EaseInOut }));
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, animation);
    }

    private void OnTicked(object? sender, TickedEventArgs e)
    {
        if (!IsAnimated || _viewModel is null)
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

        var target = score.TranslatePoint(new Point(score.ActualWidth / 2, score.ActualHeight / 2), Effects);
        var origin = _origin ?? target;
        var color = HexColors.ToColor(player.Main);
        _origin = null;

        avatar.Jump();
        LeafEffects.FlyText(Effects, TextFormat.Gain(e.Points), HexColors.ToBrush(player.Dark), origin, target);
        LeafEffects.Burst(Effects, origin, BaseLeaves + e.Points, color);

        if (e.LeadChanged)
        {
            var center = avatar.TranslatePoint(new Point(avatar.ActualWidth / 2, avatar.ActualHeight / 2), Effects);
            LeafEffects.Burst(Effects, center, LeadLeaves, Color.FromRgb(0xFF, 0xD0, 0x45));
        }
    }
}
