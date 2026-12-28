using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace FreefallWin
{
    internal sealed class SettingsWindow : Window
    {
        private static readonly Brush Ink = Brush("#10181D");
        private static readonly Brush Panel = Brush("#18252D");
        private static readonly Brush Paper = Brush("#E9EEE6");
        private static readonly Brush Muted = Brush("#A0B1B4");
        private static readonly Brush Teal = Brush("#65D1B5");

        private readonly TextBox endpointBox;
        private readonly TextBox modelBox;
        private readonly TextBox transcriptionModelBox;
        private readonly PasswordBox apiKeyBox;
        private readonly CheckBox removeKeyBox;
        private readonly TextBlock keyStatus;
        private readonly TextBlock endpointSecurityNote;

        public AppSettings Result { get; private set; }
        public bool ClearApiKey { get; private set; }

        public SettingsWindow(AppSettings current)
        {
            Title = "Provider settings";
            Width = 560;
            Height = 620;
            MinWidth = 500;
            MinHeight = 560;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = Ink;
            Foreground = Paper;
            FontFamily = new FontFamily("Segoe UI");

            var content = new StackPanel { Margin = new Thickness(30) };
            content.Children.Add(new TextBlock
            {
                Text = "Connect a model",
                FontFamily = new FontFamily("Bahnschrift"),
                FontSize = 26,
                FontWeight = FontWeights.SemiBold,
                Foreground = Paper,
                Margin = new Thickness(0, 0, 0, 8)
            });
            content.Children.Add(new TextBlock
            {
                Text = "Use an OpenAI-compatible endpoint. Requests go only to this address.",
                Foreground = Muted,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 24)
            });

            endpointBox = AddField(content, "Base URL", current.Endpoint, "https://api.openai.com/v1");
            endpointSecurityNote = new TextBlock
            {
                Foreground = Muted,
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, -9, 0, 14)
            };
            content.Children.Add(endpointSecurityNote);
            endpointBox.TextChanged += EndpointChanged;
            UpdateEndpointSecurityNote();
            modelBox = AddField(content, "Vision + chat model", current.Model, "gpt-4o-mini");
            transcriptionModelBox = AddField(content, "Audio transcription model", current.TranscriptionModel, "whisper-1");

            content.Children.Add(FieldLabel("API key"));
            apiKeyBox = new PasswordBox
            {
                Height = 38,
                Padding = new Thickness(10, 7, 10, 7),
                Background = Panel,
                Foreground = Paper,
                BorderBrush = Brush("#3A4B52"),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 5, 0, 5)
            };
            content.Children.Add(apiKeyBox);

            keyStatus = new TextBlock
            {
                Text = string.IsNullOrEmpty(current.ProtectedApiKey)
                    ? "No key saved. A local endpoint can be used without one."
                    : "A key is saved in Windows-protected storage. Leave blank to keep it.",
                Foreground = Muted,
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 2, 0, 10)
            };
            content.Children.Add(keyStatus);

            removeKeyBox = new CheckBox
            {
                Content = "Remove the saved key",
                Foreground = Paper,
                Margin = new Thickness(0, 2, 0, 14),
                IsEnabled = !string.IsNullOrEmpty(current.ProtectedApiKey)
            };
            content.Children.Add(removeKeyBox);

            content.Children.Add(new TextBlock
            {
                Text = "The key is encrypted for this Windows account. Typed tasks and optional screen images are sent to the base URL above. Voice clips are sent there only when you choose to transcribe them.",
                Foreground = Muted,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 18)
            });

            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            var cancel = MakeButton("Cancel", Panel, Paper);
            cancel.Margin = new Thickness(0, 0, 10, 0);
            cancel.Click += delegate { DialogResult = false; };
            var save = MakeButton("Save settings", Teal, Ink);
            save.FontWeight = FontWeights.SemiBold;
            save.Click += SaveClicked;
            buttons.Children.Add(cancel);
            buttons.Children.Add(save);
            content.Children.Add(buttons);

            Content = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = content
            };
        }

        private void SaveClicked(object sender, RoutedEventArgs e)
        {
            var endpoint = endpointBox.Text.Trim().TrimEnd('/');
            try
            {
                EndpointPolicy.ValidateBaseUrl(endpoint);
            }
            catch (InvalidOperationException ex)
            {
                MessageBox.Show(this, ex.Message, "Provider URL", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (string.IsNullOrWhiteSpace(modelBox.Text) || string.IsNullOrWhiteSpace(transcriptionModelBox.Text))
            {
                MessageBox.Show(
                    this,
                    "Enter both a chat model and a transcription model.",
                    "Model settings",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            Result = new AppSettings
            {
                Endpoint = endpoint,
                Model = modelBox.Text.Trim(),
                TranscriptionModel = transcriptionModelBox.Text.Trim(),
                ProtectedApiKey = null,
                ApiKey = apiKeyBox.Password
            };
            ClearApiKey = removeKeyBox.IsChecked == true;
            DialogResult = true;
        }

        private void EndpointChanged(object sender, TextChangedEventArgs e)
        {
            UpdateEndpointSecurityNote();
        }

        private void UpdateEndpointSecurityNote()
        {
            var endpoint = endpointBox.Text.Trim();
            if (EndpointPolicy.IsLoopback(endpoint))
            {
                endpointSecurityNote.Text =
                    "Loopback endpoint: requests go to a service on this PC. That service may still forward data elsewhere.";
                endpointSecurityNote.Foreground = Teal;
            }
            else
            {
                endpointSecurityNote.Text =
                    "Remote endpoint: HTTPS is required. Requests and optional screen/audio data go to this provider.";
                endpointSecurityNote.Foreground = Muted;
            }
        }

        private static TextBox AddField(Panel parent, string label, string value, string placeholder)
        {
            parent.Children.Add(FieldLabel(label));
            var box = new TextBox
            {
                Text = value,
                Height = 38,
                Padding = new Thickness(10, 7, 10, 7),
                Background = Panel,
                Foreground = Paper,
                BorderBrush = Brush("#3A4B52"),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 5, 0, 14),
                ToolTip = placeholder
            };
            parent.Children.Add(box);
            return box;
        }

        private static TextBlock FieldLabel(string text)
        {
            return new TextBlock
            {
                Text = text,
                Foreground = Paper,
                FontWeight = FontWeights.SemiBold
            };
        }

        private static Button MakeButton(string label, Brush background, Brush foreground)
        {
            return new Button
            {
                Content = label,
                Padding = new Thickness(14, 8, 14, 8),
                Background = background,
                Foreground = foreground,
                BorderBrush = Brush("#3A4B52"),
                BorderThickness = new Thickness(1),
                Cursor = System.Windows.Input.Cursors.Hand,
                MinWidth = 94
            };
        }

        private static SolidColorBrush Brush(string color)
        {
            var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(color);
            brush.Freeze();
            return brush;
        }
    }
}
