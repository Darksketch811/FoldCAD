using System.IO;
using System.ComponentModel;
using System.Text.Json;
using System.Windows.Input;
using System.Windows;
using Microsoft.Web.WebView2.Core;
using Microsoft.Win32;
using PopUpBookStudio.Project;

namespace PopUpBookStudio.Desktop;

public partial class MainWindow : Window
{
    private const int EditorProtocolVersion = 1;
    private const string ProjectFileFilter = "PopUpBook Studio project (*.pbstudio)|*.pbstudio|JSON file (*.json)|*.json";
    private static readonly JsonSerializerOptions EditorJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };
    private readonly ProjectFileService _projectFileService = new();
    private PopUpBookProject _project = new();
    private string? _currentFilePath;
    private bool _isEditorReady;
    private bool _isDirty;
    private bool _allowClose;

    public MainWindow()
    {
        InitializeComponent();
        Loaded += MainWindow_Loaded;
        UpdateWindowTitle();
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        await InitializeEditorAsync();
    }

    private async Task InitializeEditorAsync()
    {
        await EditorView.EnsureCoreWebView2Async();
        EditorView.CoreWebView2.WebMessageReceived += CoreWebView2_WebMessageReceived;
        var editorPath = Path.Combine(AppContext.BaseDirectory, "wwwroot");
        var indexPath = Path.Combine(editorPath, "index.html");
        if (!File.Exists(indexPath))
        {
            StatusText.Text = "Editor files are missing. Build the React editor before launching the desktop app.";
            EditorView.NavigateToString(
                "<!doctype html><html><body style='font:16px Segoe UI;padding:2rem'>" +
                "<h1>Editor not built</h1><p>From <code>src/PopUpBookStudio.Editor</code>, run " +
                "<code>npm ci &amp;&amp; npm run build</code>, then rebuild the desktop app.</p></body></html>");
            return;
        }

        EditorView.CoreWebView2.SetVirtualHostNameToFolderMapping(
            "app.popupbookstudio.local",
            editorPath,
            CoreWebView2HostResourceAccessKind.DenyCors);
        EditorView.Source = new Uri("https://app.popupbookstudio.local/index.html");
    }

    private void CoreWebView2_WebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (!Uri.TryCreate(e.Source, UriKind.Absolute, out var sourceUri) ||
            sourceUri.Scheme != Uri.UriSchemeHttps ||
            sourceUri.Host != "app.popupbookstudio.local")
        {
            StatusText.Text = "Ignored an editor message from an unexpected origin.";
            return;
        }

        try
        {
            using var message = JsonDocument.Parse(e.WebMessageAsJson);
            var root = message.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("version", out var version) ||
                version.ValueKind != JsonValueKind.Number ||
                !version.TryGetInt32(out var versionNumber) ||
                versionNumber != EditorProtocolVersion ||
                !root.TryGetProperty("type", out var typeElement) ||
                typeElement.ValueKind != JsonValueKind.String)
            {
                StatusText.Text = "Ignored an invalid editor message.";
                return;
            }

            switch (typeElement.GetString())
            {
                case "EDITOR_READY":
                    if (!HasEmptyPayload(root))
                    {
                        StatusText.Text = "Ignored an invalid editor-ready message.";
                        return;
                    }

                    _isEditorReady = true;
                    SendProjectToEditor();
                    break;
                case "SAVE_REQUESTED":
                    if (!HasEmptyPayload(root))
                    {
                        StatusText.Text = "Ignored an invalid save request.";
                        return;
                    }

                    _ = SaveProjectAsync();
                    break;
                case "PROJECT_UPDATED":
                    if (!root.TryGetProperty("payload", out var payload) ||
                        payload.ValueKind != JsonValueKind.Object)
                    {
                        StatusText.Text = "Ignored an editor update with an invalid project payload.";
                        return;
                    }

                    var updatedProject = payload.Deserialize<PopUpBookProject>(EditorJsonOptions);
                    if (updatedProject is null)
                    {
                        StatusText.Text = "Ignored an empty editor project update.";
                        return;
                    }

                    _projectFileService.Validate(updatedProject);
                    _project = updatedProject;
                    _isDirty = true;
                    StatusText.Text = $"Unsaved changes - {_project.ProjectName}";
                    break;
                default:
                    StatusText.Text = $"Ignored unknown editor message '{typeElement.GetString()}'.";
                    break;
            }
        }
        catch (JsonException)
        {
            StatusText.Text = "Ignored malformed JSON from the editor.";
        }
        catch (InvalidOperationException)
        {
            StatusText.Text = "Ignored an editor message with an invalid shape.";
        }
        catch (InvalidDataException exception)
        {
            StatusText.Text = $"Ignored an invalid project update: {exception.Message}";
        }
    }

    private async void NewProject_Click(object sender, RoutedEventArgs e)
    {
        if (!await ConfirmUnsavedChangesAsync())
        {
            return;
        }

        _project = new PopUpBookProject();
        _currentFilePath = null;
        _isDirty = false;
        UpdateWindowTitle();
        SendProjectToEditor();
        StatusText.Text = "New project";
    }

    private async void OpenProject_Click(object sender, RoutedEventArgs e)
    {
        if (!await ConfirmUnsavedChangesAsync())
        {
            return;
        }

        var dialog = new OpenFileDialog
        {
            Filter = ProjectFileFilter,
            CheckFileExists = true
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            _project = await _projectFileService.LoadAsync(dialog.FileName);
            _currentFilePath = dialog.FileName;
            _isDirty = false;
            UpdateWindowTitle();
            SendProjectToEditor();
            StatusText.Text = $"Opened {_project.ProjectName}";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            ShowError("Could not open project", exception);
        }
    }

    private async void SaveProject_Click(object sender, RoutedEventArgs e)
    {
        await SaveProjectAsync();
    }

    private async void SaveProjectAs_Click(object sender, RoutedEventArgs e)
    {
        await SaveProjectAsAsync();
    }

    private async Task<bool> SaveProjectAsync()
    {
        if (_currentFilePath is null)
        {
            return await SaveProjectAsAsync();
        }

        return await SaveProjectToPathAsync(_currentFilePath);
    }

    private async Task<bool> SaveProjectAsAsync()
    {
        var dialog = new SaveFileDialog
        {
            Filter = ProjectFileFilter,
            DefaultExt = ".pbstudio",
            AddExtension = true,
            FileName = $"{_project.ProjectName}.pbstudio"
        };

        if (dialog.ShowDialog(this) == true)
        {
            return await SaveProjectToPathAsync(dialog.FileName);
        }

        return false;
    }

    private async Task<bool> SaveProjectToPathAsync(string filePath)
    {
        try
        {
            await _projectFileService.SaveAsync(filePath, _project);
            _currentFilePath = filePath;
            _isDirty = false;
            UpdateWindowTitle();
            StatusText.Text = $"Saved {_project.ProjectName}";
            SendToEditor("PROJECT_SAVED", new { projectName = _project.ProjectName });
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            ShowError("Could not save project", exception);
            return false;
        }
    }

    private async Task<bool> ConfirmUnsavedChangesAsync()
    {
        if (!_isDirty)
        {
            return true;
        }

        var choice = MessageBox.Show(
            this,
            "Save changes to the current project?",
            "Unsaved changes",
            MessageBoxButton.YesNoCancel,
            MessageBoxImage.Warning);
        return choice switch
        {
            MessageBoxResult.Yes => await SaveProjectAsync(),
            MessageBoxResult.No => true,
            _ => false
        };
    }

    private async void MainWindow_Closing(object? sender, CancelEventArgs e)
    {
        if (_allowClose || !_isDirty)
        {
            return;
        }

        e.Cancel = true;
        if (await ConfirmUnsavedChangesAsync())
        {
            _allowClose = true;
            Close();
        }
    }

    private async void MainWindow_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.S && Keyboard.Modifiers == ModifierKeys.Control)
        {
            e.Handled = true;
            await SaveProjectAsync();
        }
    }

    private static bool HasEmptyPayload(JsonElement root)
    {
        return root.TryGetProperty("payload", out var payload) &&
            payload.ValueKind == JsonValueKind.Object &&
            !payload.EnumerateObject().Any();
    }

    private void SendProjectToEditor()
    {
        SendToEditor("LOAD_PROJECT", _project);
    }

    private void SendToEditor(string type, object payload)
    {
        if (!_isEditorReady || EditorView.CoreWebView2 is null)
        {
            return;
        }

        var message = JsonSerializer.Serialize(new
        {
            version = EditorProtocolVersion,
            type,
            payload
        }, EditorJsonOptions);
        EditorView.CoreWebView2.PostWebMessageAsJson(message);
    }

    private void UpdateWindowTitle()
    {
        Title = _currentFilePath is null
            ? $"PopUpBook Studio - {_project.ProjectName}"
            : $"PopUpBook Studio - {_project.ProjectName} ({Path.GetFileName(_currentFilePath)})";
    }

    private void ShowError(string action, Exception exception)
    {
        StatusText.Text = $"{action}: {exception.Message}";
        MessageBox.Show(this, exception.Message, action, MessageBoxButton.OK, MessageBoxImage.Error);
    }
}
