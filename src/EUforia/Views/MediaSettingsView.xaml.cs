using EUforia.Core;
using Microsoft.UI.Xaml.Controls;

namespace EUforia.Views;

public sealed partial class MediaSettingsView : Page
{
    public MediaSettingsView()
    {
        InitializeComponent();
        Entries.Children.Add(SettingsEntry.Create(this, Texts.ExternalMedia, "\uE768", typeof(ExternalMediaView)));
    }
}
