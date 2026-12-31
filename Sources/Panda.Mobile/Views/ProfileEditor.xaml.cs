using Panda.Core.ViewModels;
using Panda.Mobile.Services;

namespace Panda.Mobile.Views;

public partial class ProfileEditor : ContentView
{
    public static readonly BindableProperty LabelProperty = BindableProperty.Create(
        nameof(Label), typeof(string), typeof(ProfileEditor), string.Empty, propertyChanged: OnLabelChanged);

    public static readonly BindableProperty ShowMeProperty = BindableProperty.Create(
        nameof(ShowMe), typeof(bool), typeof(ProfileEditor), false, propertyChanged: OnShowMeChanged);

    public ProfileEditor()
    {
        InitializeComponent();
        FieldReveal.Follow(NameBox, this);
    }

    public string Label
    {
        get => (string)GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    public bool ShowMe
    {
        get => (bool)GetValue(ShowMeProperty);
        set => SetValue(ShowMeProperty, value);
    }

    private static void OnLabelChanged(BindableObject bindable, object oldValue, object newValue)
    {
        var editor = (ProfileEditor)bindable;
        editor.Caption.Text = newValue as string;
        editor.Caption.IsVisible = !string.IsNullOrEmpty(newValue as string);
    }

    private static void OnShowMeChanged(BindableObject bindable, object oldValue, object newValue) =>
        ((ProfileEditor)bindable).MeChip.IsVisible = (bool)newValue;

    private void OnNameCommitted(object? sender, EventArgs e) => CommitName();

    private void OnNameUnfocused(object? sender, FocusEventArgs e) => CommitName();

    private void CommitName()
    {
        if (BindingContext is ProfileDraftViewModel profile)
        {
            profile.CommitNameCommand.Execute(null);
        }
    }

    private void OnColorTapped(object? sender, TappedEventArgs e)
    {
        if (BindingContext is ProfileDraftViewModel profile && sender is BindableObject { BindingContext: ColorChoiceViewModel choice })
        {
            profile.ChooseColorCommand.Execute(choice);
        }
    }
}
