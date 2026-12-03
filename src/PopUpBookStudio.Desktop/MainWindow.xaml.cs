using System.IO;
using System.ComponentModel;
using System.Text.Json;
using System.Windows.Input;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Win32;
using PopUpBookStudio.Kinematics;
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
    private readonly DispatcherTimer _recoveryTimer = new() { Interval = TimeSpan.FromSeconds(30) };
    private ProjectRecoverySession? _recoverySession;
    private Task? _recoveryWrite;
    private PopUpBookProject _project = new();
    private string? _currentFilePath;
    private long _revision;
    private long _recoveryRevision = -1;
    private bool _isEditorReady;
    private bool _isDirty;
    private bool _allowClose;
    private bool _isInitializing = true;
    private bool _isClosing;
    private bool _isSaving;

    public MainWindow()
    {
        InitializeComponent();
        Loaded += MainWindow_Loaded;
        _recoveryTimer.Tick += RecoveryTimer_Tick;
        UpdateWindowTitle();
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            await InitializeRecoveryAsync();
            await InitializeEditorAsync();
        }
        finally
        {
            _isInitializing = false;
            FileMenu.IsEnabled = true;
        }
    }

    private async Task InitializeRecoveryAsync()
    {
        try
        {
            var directory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "PopUpBookStudio", "Recovery");
            var store = new ProjectRecoveryStore(directory);
            _recoverySession = store.CreateSession();

            foreach (var file in store.GetRecoveryFiles())
            {
                using var candidate = store.TryClaim(file, out var failure);
                if (candidate is null)
                {
                    StatusText.Text = $"Skipped recovery copy {Path.GetFileName(file)}: {failure}";
                    continue;
                }

                PopUpBookProject recovered;
                try
                {
                    recovered = await candidate.LoadAsync();
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
                {
                    ShowError($"Could not read recovery copy {Path.GetFileName(file)}", exception);
                    continue;
                }

                var choice = MessageBox.Show(this,
                    $"Recover unsaved changes for \"{recovered.ProjectName}\"? " +
                    "The recovered project will open without a file path; use Save As to save it.",
                    "Recover project", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (choice != MessageBoxResult.Yes)
                {
                    continue;
                }

                await _recoverySession.SaveAsync(recovered);
                _project = recovered;
                _isDirty = true;
                _revision++;
                _recoveryRevision = _revision;
                UpdateWindowTitle();
                StatusText.Text = $"Recovered {_project.ProjectName} - save to keep changes";
                candidate.Delete();
                break;
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            ShowError("Recovery is unavailable", exception);
        }
        finally
        {
            if (_recoverySession is not null)
            {
                _recoveryTimer.Start();
            }
        }
    }

    private async void RecoveryTimer_Tick(object? sender, EventArgs e)
    {
        if (!_isDirty || _recoverySession is null || _recoveryWrite is not null || _recoveryRevision == _revision)
        {
            return;
        }

        var revision = _revision;
        var project = _project;
        try
        {
            _recoveryWrite = _recoverySession.SaveAsync(project);
            await _recoveryWrite;
            _recoveryRevision = revision;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            StatusText.Text = $"Could not save recovery copy: {exception.Message}";
        }
        finally
        {
            _recoveryWrite = null;
        }
    }

    private async Task<bool> ClearRecoveryAsync(long expectedRevision)
    {
        _recoveryTimer.Stop();
        try
        {
            if (_recoveryWrite is not null)
            {
                try
                {
                    await _recoveryWrite;
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
                {
                    StatusText.Text = $"Could not save recovery copy: {exception.Message}";
                }
            }

            if (_revision != expectedRevision)
            {
                StatusText.Text = "The project changed; please retry the operation.";
                return false;
            }

            _recoverySession?.Delete();
            _recoveryRevision = -1;
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            ShowError("Could not remove recovery copy", exception);
            return false;
        }
        finally
        {
            if (_recoverySession is not null)
            {
                _recoveryTimer.Start();
            }
        }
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
                    _revision++;
                    StatusText.Text = $"Unsaved changes - {_project.ProjectName}";
                    break;
                case "SOLVE_SINGLE_HINGE":
                    SolveSingleHinge(root);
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

    private void SolveSingleHinge(JsonElement message)
    {
        if (!message.TryGetProperty("payload", out var payload) ||
            payload.ValueKind != JsonValueKind.Object ||
            !payload.TryGetProperty("requestId", out var requestIdElement) ||
            !requestIdElement.TryGetInt64(out var requestId) ||
            requestId < 1)
        {
            StatusText.Text = "Ignored an invalid simulation request.";
            return;
        }

        try
        {
            var request = payload.Deserialize<SingleHingeRequest>(EditorJsonOptions)
                ?? throw new JsonException("The simulation request is empty.");
            var transforms = SingleHingeSimulation.Solve(request);
            var matrices = transforms.ToDictionary(
                item => item.Key,
                item => new[]
                {
                    item.Value.M11, item.Value.M12, item.Value.M13, item.Value.M14,
                    item.Value.M21, item.Value.M22, item.Value.M23, item.Value.M24,
                    item.Value.M31, item.Value.M32, item.Value.M33, item.Value.M34,
                    item.Value.M41, item.Value.M42, item.Value.M43, item.Value.M44
                },
                StringComparer.Ordinal);
            SendToEditor("SINGLE_HINGE_SOLVED", new { requestId, transforms = matrices });
        }
        catch (Exception exception) when (exception is JsonException or ArgumentException or InvalidOperationException)
        {
            SendToEditor("SINGLE_HINGE_FAILED", new { requestId, error = exception.Message });
        }
    }

    private async void NewProject_Click(object sender, RoutedEventArgs e)
    {
        var confirmedRevision = _revision;
        if (!await ConfirmUnsavedChangesAsync())
        {
            return;
        }

        if (_revision != confirmedRevision)
        {
            StatusText.Text = "The project changed; please retry the operation.";
            return;
        }

        var revision = _revision;
        if (!await ClearRecoveryAsync(revision))
        {
            return;
        }
        if (_revision != revision)
        {
            StatusText.Text = "The project changed; please retry the operation.";
            return;
        }

        _project = new PopUpBookProject();
        _currentFilePath = null;
        _isDirty = false;
        _revision++;
        UpdateWindowTitle();
        SendProjectToEditor();
        StatusText.Text = "New project";
    }

    private async void OpenProject_Click(object sender, RoutedEventArgs e)
    {
        var confirmedRevision = _revision;
        if (!await ConfirmUnsavedChangesAsync())
        {
            return;
        }

        if (_revision != confirmedRevision)
        {
            StatusText.Text = "The project changed; please retry the operation.";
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
            var revision = _revision;
            var loadedProject = await _projectFileService.LoadAsync(dialog.FileName);
            if (!await ClearRecoveryAsync(revision))
            {
                return;
            }
            if (_revision != revision)
            {
                StatusText.Text = "The project changed; please retry the operation.";
                return;
            }

            _project = loadedProject;
            _currentFilePath = dialog.FileName;
            _isDirty = false;
            _revision++;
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
        if (_isSaving)
        {
            StatusText.Text = "A project save is already in progress.";
            return false;
        }

        _isSaving = true;
        var revision = _revision;
        var project = _project;
        try
        {
            await _projectFileService.SaveAsync(filePath, project);
            if (!await ClearRecoveryAsync(revision))
            {
                return false;
            }
            if (_revision != revision)
            {
                StatusText.Text = "The project changed; please retry the operation.";
                return false;
            }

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
        finally
        {
            _isSaving = false;
        }
    }

    private async Task<bool> ConfirmUnsavedChangesAsync()
    {
        if (_isSaving)
        {
            StatusText.Text = "A project save is already in progress.";
            return false;
        }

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
        if (_allowClose)
        {
            return;
        }

        e.Cancel = true;
        if (_isInitializing)
        {
            StatusText.Text = "Please wait for startup to finish.";
            return;
        }

        if (_isClosing)
        {
            return;
        }

        _isClosing = true;
        try
        {
            var confirmedRevision = _revision;
            if (!await ConfirmUnsavedChangesAsync())
            {
                return;
            }

            if (_revision != confirmedRevision)
            {
                StatusText.Text = "The project changed; please retry the operation.";
                return;
            }

            var revision = _revision;
            if (!await ClearRecoveryAsync(revision))
            {
                return;
            }
            if (_revision != revision)
            {
                StatusText.Text = "The project changed; please retry the operation.";
                return;
            }

            _recoveryTimer.Stop();
            _recoverySession?.Dispose();
            _allowClose = true;
            Close();
        }
        finally
        {
            _isClosing = false;
        }
    }

    private async void MainWindow_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (!_isInitializing && e.Key == Key.S && Keyboard.Modifiers == ModifierKeys.Control)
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
        SendToEditor("LOAD_PROJECT", _project, _isDirty);
    }

    private void SendToEditor(string type, object payload, bool? isDirty = null)
    {
        if (!_isEditorReady || EditorView.CoreWebView2 is null)
        {
            return;
        }

        var message = JsonSerializer.Serialize(new
        {
            version = EditorProtocolVersion,
            type,
            payload,
            isDirty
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
