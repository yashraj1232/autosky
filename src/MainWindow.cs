using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Windows.Threading;

namespace FreefallWin
{
    internal sealed class MainWindow : Window
    {
        private static readonly Brush Ink = Brush("#10181D");
        private static readonly Brush Rail = Brush("#142128");
        private static readonly Brush Panel = Brush("#18252D");
        private static readonly Brush PanelRaised = Brush("#20323B");
        private static readonly Brush Paper = Brush("#E9EEE6");
        private static readonly Brush Muted = Brush("#A0B1B4");
        private static readonly Brush Teal = Brush("#65D1B5");
        private static readonly Brush Amber = Brush("#EDB461");
        private static readonly Brush Red = Brush("#E18A7A");

        private readonly SettingsStore settingsStore = new SettingsStore();
        private readonly AudioRecorder audioRecorder = new AudioRecorder();
        private readonly DispatcherTimer recordingTimer = new DispatcherTimer();
        private readonly StackPanel actionList = new StackPanel();
        private readonly TextBlock statusText = new TextBlock();
        private readonly TextBlock resultText = new TextBlock();
        private TextBlock screenNote = new TextBlock();
        private readonly TextBlock actionCountText = new TextBlock();
        private TextBox taskBox;
        private CheckBox includeScreenBox;
        private Button askButton;
        private Button voiceButton;
        private Image screenImage;
        private TextBlock screenPlaceholder;

        private AppSettings settings;
        private ProviderClient provider;
        private List<DesktopAction> pendingActions = new List<DesktopAction>();
        private int currentActionIndex;
        private int recordingSeconds;
        private IntPtr targetWindowHandle;
        private uint targetProcessId;
        private string targetWindowTitle;

        public MainWindow()
        {
            settings = settingsStore.Load();
            provider = new ProviderClient(settings);

            Title = "FreefallWin — Desktop assistant";
            Width = 1240;
            Height = 820;
            MinWidth = 980;
            MinHeight = 680;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = Ink;
            Foreground = Paper;
            FontFamily = new FontFamily("Segoe UI");
            Content = BuildShell();

            recordingTimer.Interval = TimeSpan.FromSeconds(1);
            recordingTimer.Tick += RecordingTimerTick;
            Closed += WindowClosed;
            UpdateProviderStatus();
        }

        private UIElement BuildShell()
        {
            var root = new Grid { Background = Ink };
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(218) });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var sidebar = BuildSidebar();
            Grid.SetColumn(sidebar, 0);
            root.Children.Add(sidebar);

            var main = new Grid { Margin = new Thickness(26, 22, 26, 22) };
            main.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            main.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            Grid.SetColumn(main, 1);
            root.Children.Add(main);

            var header = new Grid { Margin = new Thickness(0, 0, 0, 18) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.Children.Add(Heading("Control room", 26));
            var configure = MakeButton("Provider settings", PanelRaised, Paper);
            configure.Click += ConfigureProvider;
            Grid.SetColumn(configure, 1);
            header.Children.Add(configure);
            Grid.SetRow(header, 0);
            main.Children.Add(header);

            var body = new Grid();
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(340) });
            Grid.SetRow(body, 1);
            main.Children.Add(body);

            var workScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Margin = new Thickness(0, 0, 18, 0)
            };
            Grid.SetColumn(workScroll, 0);
            body.Children.Add(workScroll);
            workScroll.Content = BuildWorkArea();

            var actionPanel = BuildActionPanel();
            Grid.SetColumn(actionPanel, 1);
            body.Children.Add(actionPanel);

            return root;
        }

        private UIElement BuildSidebar()
        {
            var rail = new Border
            {
                Background = Rail,
                BorderBrush = Brush("#26363D"),
                BorderThickness = new Thickness(0, 0, 1, 0),
                Padding = new Thickness(20, 24, 20, 18)
            };
            var layout = new DockPanel();
            rail.Child = layout;

            var footer = new StackPanel();
            DockPanel.SetDock(footer, Dock.Bottom);
            footer.Children.Add(new Border
            {
                Height = 1,
                Background = Brush("#33444B"),
                Margin = new Thickness(0, 0, 0, 15)
            });
            footer.Children.Add(BodyText("No background listening", 12, Muted));
            footer.Children.Add(BodyText("Mic is off until you start it.", 12, Muted, 0, 5));
            layout.Children.Add(footer);

            var top = new StackPanel();
            layout.Children.Add(top);

            var brand = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 30) };
            brand.Children.Add(new Border
            {
                Width = 34,
                Height = 34,
                CornerRadius = new CornerRadius(10),
                Background = Teal,
                Child = new TextBlock
                {
                    Text = "f",
                    FontFamily = new FontFamily("Bahnschrift"),
                    FontSize = 22,
                    FontWeight = FontWeights.Bold,
                    Foreground = Ink,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            });
            var brandText = new StackPanel { Margin = new Thickness(10, 1, 0, 0) };
            brandText.Children.Add(new TextBlock
            {
                Text = "FreefallWin",
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                Foreground = Paper
            });
            brandText.Children.Add(BodyText("voice · screen · control", 10, Muted));
            brand.Children.Add(brandText);
            top.Children.Add(brand);

            top.Children.Add(BodyText("WORKSPACE", 10, Muted, 2, 8));
            var selected = new Border
            {
                Background = PanelRaised,
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(11, 9, 11, 9),
                Child = new TextBlock
                {
                    Text = "⌖   Control room",
                    Foreground = Paper,
                    FontWeight = FontWeights.SemiBold
                }
            };
            top.Children.Add(selected);

            var settingsButton = MakeButton("⚙   Configure provider", Brushes.Transparent, Muted);
            settingsButton.HorizontalContentAlignment = HorizontalAlignment.Left;
            settingsButton.Margin = new Thickness(0, 6, 0, 24);
            settingsButton.BorderThickness = new Thickness(0);
            settingsButton.Click += ConfigureProvider;
            top.Children.Add(settingsButton);

            top.Children.Add(BodyText("LIVE STATUS", 10, Muted, 2, 8));
            var status = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 6) };
            status.Children.Add(new Border
            {
                Width = 7,
                Height = 7,
                CornerRadius = new CornerRadius(4),
                Background = Teal,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(1, 0, 8, 0)
            });
            status.Children.Add(new TextBlock
            {
                Text = "Ready when you are",
                Foreground = Paper,
                FontSize = 12
            });
            top.Children.Add(status);
            top.Children.Add(BodyText("No input is sent until you submit.", 12, Muted, 0, 20));

            top.Children.Add(new Border
            {
                Height = 1,
                Background = Brush("#33444B"),
                Margin = new Thickness(0, 3, 0, 18)
            });
            top.Children.Add(BodyText("SAFETY", 10, Muted, 2, 8));
            top.Children.Add(BodyText("Every computer action waits for your approval.", 12, Paper, 0, 8));
            top.Children.Add(BodyText("Only clicks, typing, scrolling, and approved keys are supported. No shell commands.", 12, Muted));

            return rail;
        }

        private UIElement BuildWorkArea()
        {
            var layout = new StackPanel();

            layout.Children.Add(BodyText("A task, one screen.", 18, Paper, 0, 4));
            layout.Children.Add(BodyText(
                "First configure a model under Provider settings. Type a task, add a screen image to get desktop steps, then approve each step.",
                13,
                Muted,
                0,
                18));

            taskBox = new TextBox
            {
                MinHeight = 118,
                MaxHeight = 180,
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(14, 12, 14, 12),
                Background = Panel,
                Foreground = Paper,
                CaretBrush = Teal,
                BorderBrush = Brush("#3A4B52"),
                BorderThickness = new Thickness(1),
                FontSize = 14,
                ToolTip = "Example: Find the search bar and type weather."
            };
            layout.Children.Add(taskBox);

            var controls = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 12, 0, 14)
            };
            voiceButton = MakeButton("Start voice input", PanelRaised, Paper);
            voiceButton.Margin = new Thickness(0, 0, 8, 0);
            voiceButton.Click += VoiceButtonClicked;
            controls.Children.Add(voiceButton);

            askButton = MakeButton("Review request", Teal, Ink);
            askButton.FontWeight = FontWeights.SemiBold;
            askButton.Click += AskButtonClicked;
            controls.Children.Add(askButton);
            layout.Children.Add(controls);

            var privacy = new Border
            {
                Background = Brush("#1D2E34"),
                BorderBrush = Brush("#35504F"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(13, 10, 13, 10),
                Margin = new Thickness(0, 0, 0, 18)
            };
            var privacyContent = new StackPanel();
            includeScreenBox = new CheckBox
            {
                Content = "Include one fresh image of my primary screen",
                Foreground = Paper,
                FontWeight = FontWeights.SemiBold,
                IsChecked = false
            };
            privacyContent.Children.Add(includeScreenBox);
            screenNote = BodyText(
                "Off by default. Leave your target app in front, then switch back here. FreefallWin briefly hides itself to capture the window behind it. No screen image means no desktop-action proposals.",
                12,
                Muted,
                0,
                0);
            screenNote.TextWrapping = TextWrapping.Wrap;
            screenNote.Margin = new Thickness(22, 5, 0, 0);
            privacyContent.Children.Add(screenNote);
            privacy.Child = privacyContent;
            layout.Children.Add(privacy);

            var framePanel = MakeSurface();
            var frameLayout = new DockPanel();
            framePanel.Child = frameLayout;
            var frameHeader = new Grid { Margin = new Thickness(16, 13, 16, 9) };
            frameHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            frameHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            frameHeader.Children.Add(BodyText("Screen context", 14, Paper));
            var localTag = BodyText("PRIMARY DISPLAY · ON REQUEST", 10, Muted);
            Grid.SetColumn(localTag, 1);
            frameHeader.Children.Add(localTag);
            DockPanel.SetDock(frameHeader, Dock.Top);
            frameLayout.Children.Add(frameHeader);

            var preview = new Grid
            {
                Background = Brush("#0D1418"),
                Height = 255,
                Margin = new Thickness(12, 0, 12, 12)
            };
            screenImage = new Image { Stretch = Stretch.Uniform, SnapsToDevicePixels = true };
            preview.Children.Add(screenImage);
            screenPlaceholder = new TextBlock
            {
                Text = "No image captured in this session",
                Foreground = Muted,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            preview.Children.Add(screenPlaceholder);
            frameLayout.Children.Add(preview);
            layout.Children.Add(framePanel);

            var activity = MakeSurface();
            activity.Margin = new Thickness(0, 16, 0, 8);
            var activityStack = new StackPanel { Margin = new Thickness(16, 13, 16, 14) };
            activityStack.Children.Add(BodyText("Latest result", 14, Paper));
            resultText.Text = "Nothing has been sent yet.";
            resultText.TextWrapping = TextWrapping.Wrap;
            resultText.Foreground = Muted;
            resultText.Margin = new Thickness(0, 8, 0, 0);
            activityStack.Children.Add(resultText);
            statusText.Foreground = Muted;
            statusText.TextWrapping = TextWrapping.Wrap;
            statusText.Margin = new Thickness(0, 8, 0, 0);
            activityStack.Children.Add(statusText);
            activity.Child = activityStack;
            layout.Children.Add(activity);

            return layout;
        }

        private UIElement BuildActionPanel()
        {
            var panel = new Border
            {
                Background = Panel,
                BorderBrush = Brush("#304149"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(16)
            };
            var layout = new DockPanel();
            panel.Child = layout;

            var footer = new StackPanel { Margin = new Thickness(0, 14, 0, 0) };
            DockPanel.SetDock(footer, Dock.Bottom);
            var stop = MakeButton("Discard remaining steps", PanelRaised, Paper);
            stop.HorizontalContentAlignment = HorizontalAlignment.Center;
            stop.Click += DiscardActions;
            footer.Children.Add(stop);
            footer.Children.Add(BodyText(
                "Nothing runs by itself. Each step needs a separate approval click.",
                12,
                Muted,
                0,
                0));
            layout.Children.Add(footer);

            var heading = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
            heading.Children.Add(Heading("Approval queue", 19));
            actionCountText.Text = "No pending steps";
            actionCountText.Foreground = Muted;
            actionCountText.FontSize = 12;
            actionCountText.Margin = new Thickness(0, 3, 0, 0);
            heading.Children.Add(actionCountText);
            DockPanel.SetDock(heading, Dock.Top);
            layout.Children.Add(heading);

            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            scroll.Content = actionList;
            layout.Children.Add(scroll);

            actionList.Children.Add(BodyText(
                "When a screenshot is attached, allowed steps appear here for review.",
                13,
                Muted));
            return panel;
        }

        private async void AskButtonClicked(object sender, RoutedEventArgs e)
        {
            var task = taskBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(task))
            {
                statusText.Text = "Write a task first.";
                return;
            }

            if (string.IsNullOrWhiteSpace(settings.Model))
            {
                statusText.Text = "Set a provider and model before sending a task.";
                return;
            }

            var attachScreen = includeScreenBox.IsChecked == true;
            var disclosure = "Your task text will be sent to " + provider.EndpointHost + ".";
            if (attachScreen)
            {
                disclosure += "\n\nA fresh, resized image of your primary screen will be attached. Close any private windows first.";
            }

            disclosure += "\n\nContinue?";
            if (MessageBox.Show(
                    this,
                    disclosure,
                    "Confirm data sharing",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning,
                    MessageBoxResult.No) != MessageBoxResult.Yes)
            {
                statusText.Text = "Request cancelled. Nothing was sent.";
                return;
            }

            ClearActionQueue();
            RenderActionQueue();
            targetWindowHandle = IntPtr.Zero;
            targetProcessId = 0;
            ScreenFrame frame = null;
            if (attachScreen)
            {
                try
                {
                    frame = await CaptureScreenWithoutAssistantAsync();
                    targetWindowHandle = frame.TargetWindowHandle;
                    targetProcessId = frame.TargetProcessId;
                    SetPreview(frame.ImageBytes);
                }
                catch (Exception ex) when (
                    ex is InvalidOperationException ||
                    ex is System.ComponentModel.Win32Exception ||
                    ex is System.Runtime.InteropServices.ExternalException ||
                    ex is ArgumentException)
                {
                    statusText.Text = "Screen capture failed: " + ex.Message;
                    return;
                }
            }
            else
            {
                ClearPreview();
            }

            askButton.IsEnabled = false;
            voiceButton.IsEnabled = false;
            statusText.Text = "Sending one request to " + provider.EndpointHost + "…";
            resultText.Text = "Waiting for the provider.";

            try
            {
                var plan = await provider.PlanTaskAsync(task, frame);
                resultText.Text = string.IsNullOrWhiteSpace(plan.Summary)
                    ? "The provider returned a plan."
                    : plan.Summary;

                if (plan.RejectedActionCount > 0)
                {
                    statusText.Text = plan.RejectedActionCount +
                        " unsupported or out-of-bounds action(s) were omitted. Only the steps below can be approved.";
                }
                else
                {
                    statusText.Text = "Review the proposed steps. None have run.";
                }

                ShowActionQueue(plan.Actions);
            }
            catch (HttpRequestException ex)
            {
                statusText.Text = "Provider request failed: " + ex.Message;
            }
            catch (TaskCanceledException)
            {
                statusText.Text = "The provider request timed out. Check the endpoint, then try again.";
            }
            catch (InvalidOperationException ex)
            {
                statusText.Text = "The provider could not return a usable plan: " + ex.Message;
            }
            catch (UriFormatException ex)
            {
                statusText.Text = "Provider URL is invalid: " + ex.Message;
            }
            catch (FormatException ex)
            {
                statusText.Text = "Provider reply could not be read: " + ex.Message;
            }
            finally
            {
                if (frame != null)
                {
                    Array.Clear(frame.ImageBytes, 0, frame.ImageBytes.Length);
                    frame.DataUrl = null;
                    frame.ImageBytes = null;
                }

                askButton.IsEnabled = true;
                voiceButton.IsEnabled = true;
            }
        }

        private void ConfigureProvider(object sender, RoutedEventArgs e)
        {
            var dialog = new SettingsWindow(settings) { Owner = this };
            if (dialog.ShowDialog() != true)
            {
                return;
            }

            try
            {
                if (!dialog.ClearApiKey && string.IsNullOrEmpty(dialog.Result.ApiKey))
                {
                    dialog.Result.ProtectedApiKey = settings.ProtectedApiKey;
                }

                settingsStore.Save(dialog.Result, dialog.ClearApiKey);
                settings = dialog.Result;
                provider = new ProviderClient(settings);
                UpdateProviderStatus();
                statusText.Text = "Provider settings saved. The key is protected for this Windows account.";
            }
            catch (Exception ex) when (
                ex is IOException ||
                ex is UnauthorizedAccessException ||
                ex is CryptographicException ||
                ex is ArgumentException)
            {
                MessageBox.Show(
                    this,
                    "Settings could not be saved: " + ex.Message,
                    "Save settings",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        private async void VoiceButtonClicked(object sender, RoutedEventArgs e)
        {
            if (!audioRecorder.IsRecording)
            {
                try
                {
                    audioRecorder.Start();
                    recordingSeconds = 0;
                    recordingTimer.Start();
                    voiceButton.Content = "Stop & transcribe (0:00)";
                    statusText.Text = "Microphone is recording locally. Stop it to review the transcription request.";
                }
                catch (InvalidOperationException ex)
                {
                    statusText.Text = ex.Message;
                }
                catch (System.ComponentModel.Win32Exception ex)
                {
                    statusText.Text = "Microphone could not start: " + ex.Message;
                }

                return;
            }

            await FinishRecordingAsync();
        }

        private async Task FinishRecordingAsync()
        {
            recordingTimer.Stop();
            voiceButton.IsEnabled = false;
            byte[] waveFile;
            try
            {
                waveFile = audioRecorder.Stop();
            }
            catch (InvalidOperationException ex)
            {
                statusText.Text = ex.Message;
                voiceButton.Content = "Start voice input";
                voiceButton.IsEnabled = true;
                return;
            }

            var consent = MessageBox.Show(
                this,
                "Send this microphone recording to " + provider.EndpointHost + " for transcription?\n\nThe audio is held in memory and is not saved to a file.",
                "Confirm voice transcription",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning,
                MessageBoxResult.No);
            if (consent != MessageBoxResult.Yes)
            {
                Array.Clear(waveFile, 0, waveFile.Length);
                statusText.Text = "Recording discarded. Nothing was sent.";
                voiceButton.Content = "Start voice input";
                voiceButton.IsEnabled = true;
                return;
            }

            statusText.Text = "Sending audio for transcription to " + provider.EndpointHost + "…";
            try
            {
                taskBox.Text = await provider.TranscribeAsync(waveFile);
                taskBox.Focus();
                taskBox.CaretIndex = taskBox.Text.Length;
                statusText.Text = "Transcription added to the task box. Review it before sending.";
            }
            catch (HttpRequestException ex)
            {
                statusText.Text = "Transcription request failed: " + ex.Message;
            }
            catch (TaskCanceledException)
            {
                statusText.Text = "Transcription timed out. Check the endpoint and try again.";
            }
            catch (InvalidOperationException ex)
            {
                statusText.Text = ex.Message;
            }
            finally
            {
                Array.Clear(waveFile, 0, waveFile.Length);
                voiceButton.Content = "Start voice input";
                voiceButton.IsEnabled = true;
            }
        }

        private async void RecordingTimerTick(object sender, EventArgs e)
        {
            recordingSeconds++;
            voiceButton.Content = "Stop & transcribe (" +
                (recordingSeconds / 60).ToString("0") + ":" +
                (recordingSeconds % 60).ToString("00") + ")";
            if (recordingSeconds >= 120)
            {
                await FinishRecordingAsync();
            }
        }

        private void ShowActionQueue(IList<DesktopAction> actions)
        {
            pendingActions = new List<DesktopAction>(actions ?? new List<DesktopAction>());
            currentActionIndex = 0;
            RenderActionQueue();
        }

        private void RenderActionQueue()
        {
            actionList.Children.Clear();
            if (currentActionIndex >= pendingActions.Count)
            {
                actionCountText.Text = pendingActions.Count == 0
                    ? "No approved steps waiting"
                    : "All steps reviewed";
                actionList.Children.Add(BodyText(
                    pendingActions.Count == 0
                        ? "No desktop actions were proposed. You can revise the task or use the result above."
                        : "The queue is clear. Approved steps ran; skipped steps were not sent.",
                    13,
                    Muted));
                return;
            }

            actionCountText.Text = (pendingActions.Count - currentActionIndex) +
                " step(s) still need your decision";

            for (var index = currentActionIndex; index < pendingActions.Count; index++)
            {
                var action = pendingActions[index];
                var isCurrent = index == currentActionIndex;
                var card = new Border
                {
                    Background = isCurrent ? Brush("#24363B") : Brush("#1A282E"),
                    BorderBrush = isCurrent ? Brush("#41675E") : Brush("#2B3C43"),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(7),
                    Padding = new Thickness(11),
                    Margin = new Thickness(0, 0, 0, 9)
                };
                var content = new StackPanel();
                content.Children.Add(new TextBlock
                {
                    Text = (index + 1).ToString("00") + "   " + action.Type.Replace('_', ' '),
                    Foreground = isCurrent ? Teal : Muted,
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold
                });
                var description = new TextBlock
                {
                    Text = action.Describe(),
                    Foreground = Paper,
                    FontSize = 13,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 6, 0, 6)
                };
                content.Children.Add(description);

                if (isCurrent)
                {
                    var buttons = new StackPanel { Orientation = Orientation.Horizontal };
                    var approve = MakeButton("Approve & run", Teal, Ink);
                    approve.FontWeight = FontWeights.SemiBold;
                    approve.Margin = new Thickness(0, 3, 7, 0);
                    approve.Click += delegate { ApproveCurrentAction(); };
                    var skip = MakeButton("Skip", PanelRaised, Paper);
                    skip.Margin = new Thickness(0, 3, 0, 0);
                    skip.Click += delegate { SkipCurrentAction(); };
                    buttons.Children.Add(approve);
                    buttons.Children.Add(skip);
                    content.Children.Add(buttons);
                }
                else
                {
                    content.Children.Add(BodyText("Waiting for the previous step to be reviewed.", 11, Muted));
                }

                card.Child = content;
                actionList.Children.Add(card);
            }
        }

        private void ApproveCurrentAction()
        {
            if (currentActionIndex >= pendingActions.Count)
            {
                return;
            }

            var action = pendingActions[currentActionIndex];
            try
            {
                DesktopActionExecutor.Execute(action, targetWindowHandle, targetProcessId);
                Activate();
                currentActionIndex++;
                statusText.Text = "Approved and ran: " + action.Describe();
                RenderActionQueue();
            }
            catch (Exception ex) when (
                ex is InvalidOperationException ||
                ex is System.ComponentModel.Win32Exception)
            {
                statusText.Text = "Action failed: " + ex.Message + " Remaining steps were discarded.";
                ClearActionQueue();
                RenderActionQueue();
            }
        }

        private void SkipCurrentAction()
        {
            if (currentActionIndex >= pendingActions.Count)
            {
                return;
            }

            statusText.Text = "Skipped: " + pendingActions[currentActionIndex].Describe();
            currentActionIndex++;
            RenderActionQueue();
        }

        private void DiscardActions(object sender, RoutedEventArgs e)
        {
            ClearActionQueue();
            RenderActionQueue();
            statusText.Text = "All unapproved actions were discarded.";
        }

        private void ClearActionQueue()
        {
            pendingActions.Clear();
            currentActionIndex = 0;
        }

        private void SetPreview(byte[] imageBytes)
        {
            var bitmap = new BitmapImage();
            using (var stream = new MemoryStream(imageBytes))
            {
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.StreamSource = stream;
                bitmap.EndInit();
                bitmap.Freeze();
            }

            screenImage.Source = bitmap;
            screenPlaceholder.Visibility = Visibility.Collapsed;
            screenNote.Text = "Captured behind FreefallWin from: " +
                (string.IsNullOrWhiteSpace(targetWindowTitle) ? "active window" : targetWindowTitle) +
                ". The image is sent only with this confirmed request.";
        }

        private async Task<ScreenFrame> CaptureScreenWithoutAssistantAsync()
        {
            var assistantWindow = new WindowInteropHelper(this).Handle;
            Hide();
            try
            {
                await Task.Delay(250);
                var frame = ScreenCapture.CapturePrimaryDisplay(assistantWindow);
                targetWindowTitle = frame.TargetWindowTitle;
                return frame;
            }
            finally
            {
                Show();
                Activate();
            }
        }

        private void ClearPreview()
        {
            screenImage.Source = null;
            screenPlaceholder.Visibility = Visibility.Visible;
            screenNote.Text = "Off by default. When enabled, one resized image is sent only after you confirm the request. Close sensitive windows first.";
        }

        private void UpdateProviderStatus()
        {
            statusText.Text = "Provider: " + provider.EndpointHost +
                (string.IsNullOrEmpty(settings.ProtectedApiKey) ? " · no key saved" : " · key protected on this PC");
        }

        private void WindowClosed(object sender, EventArgs e)
        {
            recordingTimer.Stop();
            audioRecorder.Dispose();
        }

        private static Border MakeSurface()
        {
            return new Border
            {
                Background = Panel,
                BorderBrush = Brush("#304149"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9)
            };
        }

        private static TextBlock Heading(string text, double size)
        {
            return new TextBlock
            {
                Text = text,
                FontFamily = new FontFamily("Bahnschrift"),
                FontSize = size,
                FontWeight = FontWeights.SemiBold,
                Foreground = Paper,
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        private static TextBlock BodyText(string text, double size, Brush color, double top = 0, double bottom = 0)
        {
            return new TextBlock
            {
                Text = text,
                FontSize = size,
                Foreground = color,
                Margin = new Thickness(0, top, 0, bottom),
                TextWrapping = TextWrapping.Wrap
            };
        }

        private static Button MakeButton(string label, Brush background, Brush foreground)
        {
            return new Button
            {
                Content = label,
                Padding = new Thickness(13, 8, 13, 8),
                Background = background,
                Foreground = foreground,
                BorderBrush = Brush("#3A4B52"),
                BorderThickness = new Thickness(1),
                Cursor = System.Windows.Input.Cursors.Hand,
                Focusable = true,
                MinHeight = 34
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
