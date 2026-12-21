using EUforia.Core;
using Microsoft.UI.Xaml.Controls;

namespace EUforia.Views;

public sealed partial class AboutView : Page
{
    public AboutView()
    {
        InitializeComponent();
        VersionText.Text = Texts.Version(typeof(App).Assembly.GetName().Version!.ToString(3));
    }
}
