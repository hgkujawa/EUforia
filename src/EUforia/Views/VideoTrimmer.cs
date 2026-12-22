using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Media.Editing;
using Windows.Media.MediaProperties;
using Windows.Storage;

namespace EUforia.Views;

/// <summary>Schneidet ein Video auf höchstens 3 Minuten zu und rechnet es neu, damit es unter 100 MB bleibt. Das Original bleibt unverändert.</summary>
public static class VideoTrimmer
{
    private static readonly string Folder = Path.Combine(Path.GetTempPath(), "EUforia");

    /// <summary>Zeigt den Dialog; gibt die neue Datei zurück oder null, wenn abgebrochen.</summary>
    public static async Task<StorageFile?> ShowAsync(FrameworkElement owner, StorageFile original, TimeSpan duration, int width, int height)
    {
        if (owner.XamlRoot is null || duration <= TimeSpan.Zero) return null;
        CleanUp();
        var total = duration.TotalSeconds;
        var max = PostActions.MaxVideoLength.TotalSeconds;

        var player = new MediaPlayerElement
        {
            Source = Windows.Media.Core.MediaSource.CreateFromStorageFile(original), AreTransportControlsEnabled = true,
            Width = 480, Height = 270, Stretch = Microsoft.UI.Xaml.Media.Stretch.Uniform,
        };
        player.TransportControls.IsCompact = true;
        var start = new Slider { Header = Texts.TrimStart, Minimum = 0, Maximum = total, StepFrequency = 0.1, Value = 0 };
        var end = new Slider { Header = Texts.TrimEnd, Minimum = 0, Maximum = total, StepFrequency = 0.1, Value = Math.Min(total, max) };
        start.ThumbToolTipValueConverter = end.ThumbToolTipValueConverter = new ClockConverter();
        var length = new TextBlock();
        var shortSide = Math.Min(width, height);
        var quality = new RadioButtons { Header = Texts.TrimQuality, MaxColumns = 2 };
        if (shortSide > 720) quality.Items.Add("720p");
        quality.Items.Add(shortSide >= 1080 ? "1080p" : $"{shortSide}p");
        quality.SelectedIndex = quality.Items.Count - 1;
        var progress = new ProgressBar { Maximum = 100, Visibility = Visibility.Collapsed };
        var error = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed,
            Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["SystemFillColorCriticalBrush"],
        };

        var panel = new StackPanel { Spacing = 10, Width = 480 };
        panel.Children.Add(new TextBlock { Text = Texts.TrimHint, TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(player);
        panel.Children.Add(start);
        panel.Children.Add(end);
        panel.Children.Add(length);
        panel.Children.Add(quality);
        panel.Children.Add(progress);
        panel.Children.Add(error);
        var dialog = new ContentDialog
        {
            XamlRoot = owner.XamlRoot, RequestedTheme = owner.ActualTheme, Title = Texts.TrimVideo,
            Content = new ScrollViewer { Content = panel }, PrimaryButtonText = Texts.TrimAction, CloseButtonText = Texts.Cancel,
            DefaultButton = ContentDialogButton.Primary,
        };

        // Beide Regler hängen zusammen: Ende nach Anfang, höchstens 3 Minuten dazwischen.
        var adjusting = false;
        void Changed(bool startMoved)
        {
            if (adjusting) return;
            adjusting = true;
            if (startMoved)
            {
                if (end.Value - start.Value > max) end.Value = start.Value + max;
                if (end.Value < start.Value + 1) end.Value = Math.Min(total, start.Value + 1);
            }
            else
            {
                if (end.Value - start.Value > max) start.Value = end.Value - max;
                if (end.Value < start.Value + 1) start.Value = Math.Max(0, end.Value - 1);
            }
            adjusting = false;
            length.Text = Texts.TrimLength(Clock(end.Value - start.Value));
            if (player.MediaPlayer is { } media) media.Position = TimeSpan.FromSeconds(startMoved ? start.Value : end.Value);
        }
        start.ValueChanged += (_, _) => Changed(true);
        end.ValueChanged += (_, _) => Changed(false);
        length.Text = Texts.TrimLength(Clock(end.Value - start.Value));

        StorageFile? result = null;
        Windows.Foundation.IAsyncOperationWithProgress<Windows.Media.Transcoding.TranscodeFailureReason, double>? rendering = null;
        dialog.PrimaryButtonClick += async (_, args) =>
        {
            args.Cancel = true;
            if (rendering is not null) return;
            player.MediaPlayer?.Pause();
            start.IsEnabled = end.IsEnabled = quality.IsEnabled = dialog.IsPrimaryButtonEnabled = false;
            error.Visibility = Visibility.Collapsed;
            progress.Value = 0;
            progress.Visibility = Visibility.Visible;
            StorageFile? output = null;
            try
            {
                var clip = await MediaClip.CreateFromFileAsync(original);
                clip.TrimTimeFromStart = TimeSpan.FromSeconds(start.Value);
                clip.TrimTimeFromEnd = clip.OriginalDuration - TimeSpan.FromSeconds(end.Value) is var rest && rest > TimeSpan.Zero ? rest : TimeSpan.Zero;
                var composition = new MediaComposition();
                composition.Clips.Add(clip);

                var target = quality.SelectedIndex == 0 && quality.Items.Count > 1 ? 720 : Math.Min(shortSide, 1080);
                var profile = MediaEncodingProfile.CreateMp4(VideoEncodingQuality.HD720p);
                var scale = Math.Min(1.0, target / (double)shortSide);
                profile.Video.Width = (uint)(Math.Round(width * scale / 2) * 2);
                profile.Video.Height = (uint)(Math.Round(height * scale / 2) * 2);
                // So bleiben 3 Minuten unter 100 MB: 4 MBit/s für 1080p, 2,5 MBit/s darunter.
                profile.Video.Bitrate = target >= 1080 ? 4_000_000u : 2_500_000u;

                Directory.CreateDirectory(Folder);
                output = await (await StorageFolder.GetFolderFromPathAsync(Folder))
                    .CreateFileAsync($"EUforia-{Guid.NewGuid():N}.mp4", CreationCollisionOption.GenerateUniqueName);
                rendering = composition.RenderToFileAsync(output, MediaTrimmingPreference.Precise, profile);
                rendering.Progress = (_, percent) => owner.DispatcherQueue.TryEnqueue(() => progress.Value = percent);
                var failure = await rendering;
                if (failure != Windows.Media.Transcoding.TranscodeFailureReason.None) throw new InvalidOperationException(failure.ToString());
                if ((long)(await output.GetBasicPropertiesAsync()).Size > PostActions.MaxVideoBytes)
                {
                    await output.DeleteAsync();
                    output = null;
                    throw new InvalidOperationException(Texts.TrimStillTooLarge);
                }
                result = output;
                dialog.Hide();
            }
            catch (Exception ex)
            {
                if (output is not null) try { await output.DeleteAsync(); } catch (Exception) { }
                if (dialog.IsLoaded)
                {
                    error.Text = ex is InvalidOperationException { Message: var m } && m == Texts.TrimStillTooLarge ? m : Texts.TrimFailed;
                    error.Visibility = Visibility.Visible;
                }
            }
            finally
            {
                rendering = null;
                progress.Visibility = Visibility.Collapsed;
                start.IsEnabled = end.IsEnabled = quality.IsEnabled = dialog.IsPrimaryButtonEnabled = true;
            }
        };
        dialog.Closing += (_, _) => rendering?.Cancel();

        try { await dialog.ShowAsync(); }
        finally
        {
            player.MediaPlayer?.Pause();
            player.Source = null;
        }
        return result;
    }

    public static string Clock(double seconds)
    {
        var time = TimeSpan.FromSeconds(Math.Max(0, Math.Round(seconds)));
        return time.TotalHours >= 1 ? time.ToString(@"h\:mm\:ss") : time.ToString(@"m\:ss");
    }

    /// <summary>Gekürzte Videos von früher, die nicht mehr gebraucht werden.</summary>
    private static void CleanUp()
    {
        try
        {
            if (!Directory.Exists(Folder)) return;
            foreach (var file in Directory.EnumerateFiles(Folder, "EUforia-*.mp4"))
                if (File.GetLastWriteTimeUtc(file) < DateTime.UtcNow.AddDays(-1)) File.Delete(file);
        }
        catch (Exception) { }
    }

    private sealed partial class ClockConverter : Microsoft.UI.Xaml.Data.IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, string language) => Clock(value is double d ? d : 0);
        public object ConvertBack(object value, Type targetType, object parameter, string language) => throw new NotSupportedException();
    }
}
