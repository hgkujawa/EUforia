using Microsoft.UI.Xaml.Controls;

namespace EUforia.Views;

/// <summary>Wer neue Beiträge kommentieren und zitieren darf, als Voreinstellung für den Editor.</summary>
public sealed partial class InteractionSettingsView : Page
{
    public InteractionSettingsView()
    {
        InitializeComponent();
        Picker.Value = App.Store.Settings.Interactions;
        Picker.Changed += value => App.Store.SaveSettings(App.Store.Settings with { Interactions = value });
    }
}
