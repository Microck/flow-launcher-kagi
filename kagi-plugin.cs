using Flow.Launcher.Plugin;
using Flow.Launcher.ViewModel;
using System.ComponentModel;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using MdXaml;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

public sealed class KagiPlugin : IPlugin
{
    private PluginInitContext context;
    private volatile Task<string> request;
    private string submitted;

    public void Init(PluginInitContext context) => this.context = context;

    public List<Result> Query(Query query)
    {
        var name = context.CurrentPluginMetadata.Name;
        bool translate = name == "Kagi Translate";
        string input = query.Search.Trim();
        var row = new Result { Title = name, IcoPath = "icon.png",
            SubTitle = translate ? "Enter text or use a target language, e.g. es: hello" : "Enter a question" };
        var rows = new List<Result> { row };
        var target = Regex.Match(input, @"^([a-zA-Z]{2,3}(?:-[a-zA-Z]{2,4})?):\s+(.+)$");
        string language = target.Success ? target.Groups[1].Value : "en";
        string text = translate && target.Success ? target.Groups[2].Value : input;
        if (text.Length == 0) return rows;

        var active = request;
        row.ContextData = active;
        if (active != null && !active.IsCompleted)
        {
            row.SubTitle = "Waiting for Kagi…";
            return rows;
        }
        row.SubTitle = translate ? $"Translate to {language} · Press Enter" : "Press Enter to ask Kagi";
        if (input == submitted && active != null)
        {
            if (active.IsCompletedSuccessfully)
            {
                string answer = active.Result;
                if (translate)
                {
                    row.Title = Regex.Replace(answer, @"\s+", " ");
                    row.TitleToolTip = answer;
                    row.SubTitle = "Enter to copy · Hover for full text";
                }
                else
                {
                    row.Title = input;
                    row.SubTitle = "F1 to toggle preview · Enter to copy Markdown";
                    row.PreviewPanel = new Lazy<UserControl>(() => CreateReader(answer));
                }
                row.CopyText = answer;
                row.Action = _ => { context.API.CopyToClipboard(answer, true); return true; };
                return rows;
            }
            row.SubTitle = active.Exception.GetBaseException().Message + " · Enter to retry";
        }
        row.AsyncAction = async _ =>
        {
            if (request is { IsCompleted: false }) return false;
            submitted = input;
            request = Run(translate, language, text);
            if (!translate) WatchForAnswer(request);
            context.API.ReQuery();
            await ((Task)request).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            context.API.ReQuery();
            return false;
        };
        return rows;
    }

    private static void WatchForAnswer(Task<string> pending)
    {
        var window = Application.Current.MainWindow;
        var model = (MainViewModel)window.DataContext;
        var query = model.QueryText;
        model.PropertyChanged += OnChange;

        // ReQuery returns before Flow selects the new row. Only open that specific answer.
        void OnChange(object sender, PropertyChangedEventArgs change)
        {
            if (change.PropertyName is not (nameof(model.PreviewSelectedItem) or
                nameof(model.QueryText) or nameof(model.MainWindowVisibility))) return;

            var selected = model.PreviewSelectedItem?.Result;
            bool current = window.IsVisible && model.QueryText == query;
            if (current && (selected?.ContextData != pending ||
                (selected.PreviewPanel == null && !pending.IsFaulted))) return;

            model.PropertyChanged -= OnChange;
            if (current && selected.PreviewPanel != null && !model.InternalPreviewVisible &&
                !model.ExternalPreviewVisible)
                model.TogglePreviewCommand.Execute(null);
        }
    }

    private UserControl CreateReader(string answer)
    {
        var anchor = new UserControl();
        var dark = context.API.IsApplicationDarkTheme();
        var reader = new MarkdownScrollViewer {
            IsToolBarVisible = false,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            ClickAction = ClickAction.SafetyOpenBrowser,
            FontSize = 16,
            Padding = new Thickness(22, 14, 22, 14),
            Foreground = dark ? Brushes.WhiteSmoke : Brushes.Black,
            Markdown = Regex.Replace(answer, @"\[\^\d+\]", "")
        };
        // Flow binds its width to saved settings. Keep the reader in its own surface.
        var panel = new Border {
            Background = dark ? new SolidColorBrush(Color.FromRgb(32, 32, 32)) : Brushes.White,
            BorderBrush = dark ? Brushes.DimGray : Brushes.LightGray,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Child = reader
        };
        var popup = new Popup {
            AllowsTransparency = true,
            Placement = PlacementMode.Relative,
            Child = panel
        };
        anchor.IsVisibleChanged += (_, _) => {
            if (anchor.IsVisible)
            {
                var window = Window.GetWindow(anchor);
                var screen = SystemParameters.WorkArea;
                panel.Width = Math.Min(860, screen.Width - 32);
                panel.Height = Math.Min(520, screen.Height * 0.65);
                popup.PlacementTarget = window;
                popup.HorizontalOffset = (window.ActualWidth - panel.Width) / 2;
                popup.VerticalOffset = anchor.TranslatePoint(new Point(), window).Y;
            }
            popup.IsOpen = anchor.IsVisible;
        };
        return anchor;
    }

    private static async Task<string> Run(bool translate, string language, string text)
    {
        var start = new ProcessStartInfo("kagi.exe") {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true,
            RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8
        };
        if (translate)
            foreach (var arg in new[] { "translate", "--to", language, "--no-alternatives",
                "--no-word-insights", "--no-suggestions", "--no-alignments" })
                start.ArgumentList.Add(arg);
        else start.ArgumentList.Add("quick");
        start.ArgumentList.Add("--");
        start.ArgumentList.Add(text);
        using var process = Process.Start(start);
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        using var timeout = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(90));
        try { await process.WaitForExitAsync(timeout.Token); }
        catch (OperationCanceledException) { process.Kill(true); throw new TimeoutException("Kagi timed out"); }
        if (process.ExitCode != 0) throw new Exception((await error).Trim().Split('\n')[0]);
        using var json = JsonDocument.Parse(await output);
        var answer = json.RootElement.GetProperty(translate ? "translation" : "message")
            .GetProperty(translate ? "translation" : "markdown").GetString();
        return string.IsNullOrWhiteSpace(answer) ? throw new Exception("Kagi returned no text") : answer.Trim();
    }
}
