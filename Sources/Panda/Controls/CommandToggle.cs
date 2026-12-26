using System.Windows.Controls.Primitives;

namespace Panda.Controls;

public class CommandToggle : ToggleButton
{
    private bool _isClicking;

    protected override void OnClick()
    {
        _isClicking = true;
        try
        {
            base.OnClick();
        }
        finally
        {
            _isClicking = false;
        }
    }

    protected override void OnToggle()
    {
        if (_isClicking)
        {
            return;
        }

        if (Command is { } command && command.CanExecute(CommandParameter))
        {
            command.Execute(CommandParameter);
        }
    }
}
