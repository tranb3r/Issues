using CommunityToolkit.Maui;

namespace MauiAppMctBindablePropertyXamlCodeBehind.Controls;

// The base type (ContentView) is declared by MAUI's XAML source generator, not here.
public partial class BuggyControl
{
    [BindableProperty]
    public partial string Caption { get; set; }

    public BuggyControl()
    {
        InitializeComponent();
    }
}
