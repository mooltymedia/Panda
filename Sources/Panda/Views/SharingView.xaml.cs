using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Panda.Views;

public partial class SharingView : UserControl
{
    public SharingView()
    {
        InitializeComponent();
        JoinPanel.IsVisibleChanged += OnJoinPanelVisibleChanged;
    }

    private void OnJoinPanelVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is true)
        {
            Dispatcher.BeginInvoke(() => CodeBox.Focus(), DispatcherPriority.Input);
        }
    }
}
