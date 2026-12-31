namespace Panda.Mobile.Services;

public static class FieldReveal
{
    public static void Follow(VisualElement field, VisualElement area)
    {
#if IOS
        ScrollView? scroll = null;

        field.Focused += (_, _) =>
        {
            Release();
            scroll = FindScroll(area);
            if (scroll is not null)
            {
                scroll.SizeChanged += OnScrollResized;
                ShowSoon(350);
            }
        };
        field.Unfocused += (_, _) => Release();

        void Release()
        {
            if (scroll is not null)
            {
                scroll.SizeChanged -= OnScrollResized;
                scroll = null;
            }
        }

        void OnScrollResized(object? sender, EventArgs e) => ShowSoon(60);

        void ShowSoon(int milliseconds) => field.Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(milliseconds), Show);

        async void Show()
        {
            if (scroll is not null && field.IsFocused)
            {
                await scroll.ScrollToAsync(area, ScrollToPosition.MakeVisible, true);
            }
        }
#endif
    }

#if IOS
    private static ScrollView? FindScroll(Element element)
    {
        for (var parent = element.Parent; parent is not null; parent = parent.Parent)
        {
            if (parent is ScrollView { Orientation: ScrollOrientation.Vertical } scroll)
            {
                return scroll;
            }
        }

        return null;
    }
#endif
}
