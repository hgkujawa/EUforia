using EUforia.Core;
using Microsoft.UI.Xaml.Controls;

namespace EUforia.Views;

/// <summary>Auswahl der Dienste, deren Medien direkt im Beitrag laufen dürfen.</summary>
public sealed partial class ExternalMediaView : Page
{
    public ExternalMediaView()
    {
        InitializeComponent();
        foreach (var service in Players.Services)
        {
            var box = new CheckBox { Content = service.Name, IsChecked = App.Store.Settings.CanPlay(service) };
            box.Click += (_, _) => App.Store.SaveSettings(App.Store.Settings.AllowPlayer(service, box.IsChecked == true));
            Services.Children.Add(box);
        }
    }
}
