using Microsoft.Win32;
using Microsoft.Web.WebView2.Core;
using ICSharpCode.AvalonEdit;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using System.Windows.Input;

namespace SwiftUIPreviewStudio;

internal sealed record PreviewPickerOption(string Label, object? Value)
{
    public override string ToString() => Label;
}

public partial class MainWindow : Window
{
    private bool _liquidGlassPreviewInitialized;
    private bool _isUpdating;
    private UiNode? _currentRoot;
    private string? _currentFile;
    private string? _projectRoot;
    private int _glassDepth;
    private readonly DispatcherTimer _swiftAnalysisTimer = new();
    private SwiftSourceAnalysisResult? _lastSwiftAnalysis;
    private string? _lastAnalyzedSource;
    private int _previewSourceFileCount = 1;
    private readonly List<UiNode> _safeAreaBackgroundNodes = new();
    private bool _phoneBackgroundIsDark;
    private bool _previewUsesDarkCanvas;
    private readonly PreviewOSRuntime _previewRuntime = new(PreviewOSDeviceProfile.IPhone17Pro);

    private const string SampleCode = """
import SwiftUI

struct ContentView: View {
    var body: some View {
        ZStack {
            LinearGradient(colors: [.indigo, .black], startPoint: .top, endPoint: .bottom)
                .ignoresSafeArea()

            VStack(spacing: 18) {
                Image(systemName: "sparkles")
                    .font(.system(size: 42))
                Text("Hello, iPhone 17 Pro")
                    .font(.title.bold())
                Text("SwiftUI Preview Studio")
                    .foregroundStyle(.secondary)

                HStack {
                    Image(systemName: "waveform")
                    Text("Liquid Glass")
                }
                .padding()
                .background(.ultraThinMaterial, in: RoundedRectangle(cornerRadius: 22))

                Button("Get Started") { }
                    .buttonStyle(.borderedProminent)
            }
            .padding()
        }
    }
}
""";

    public MainWindow()
    {
        InitializeComponent();

        _previewRuntime.StatusChanged += status =>
        {
            void UpdateStatus()
            {
                RuntimeStatusText.Text = status.State switch
                {
                    PreviewOSRuntimeState.Running => "RUNNING",
                    PreviewOSRuntimeState.Booting => "BOOTING",
                    PreviewOSRuntimeState.Paused => "PAUSED",
                    PreviewOSRuntimeState.Faulted => "FAULTED",
                    _ => "STOPPED"
                };
            }

            if (Dispatcher.CheckAccess()) UpdateStatus();
            else Dispatcher.BeginInvoke(new Action(UpdateStatus));
        };
        _previewRuntime.Input.Routed += input =>
        {
            if (input.Phase != PreviewOSPointerPhase.Ended || input.Gesture == PreviewOSGesture.None)
                return;

            var message = input.Gesture switch
            {
                PreviewOSGesture.Tap => "PreviewOS touch: tap",
                PreviewOSGesture.Swipe => "PreviewOS touch: swipe",
                PreviewOSGesture.LongPress => "PreviewOS touch: long press",
                _ => "PreviewOS touch"
            };
            Dispatcher.BeginInvoke(new Action(() => StatusText.Text = message));
        };
        _previewRuntime.SceneInvalidated += () =>
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (_currentRoot is not null)
                    RenderNode(_currentRoot);
            }));
        };
        AttachPreviewRuntimeInput();

        try
        {
            SwiftLanguageHighlighting.Apply(CodeEditor);
        }
        catch (Exception ex)
        {
            // A missing optional highlighting resource must not prevent the IDE from opening.
            StatusText.Text = "Swift highlighting could not be loaded: " + ex.Message;
        }

        _swiftAnalysisTimer.Interval = TimeSpan.FromMilliseconds(250);
        _swiftAnalysisTimer.Tick += (_, _) =>
        {
            _swiftAnalysisTimer.Stop();
            // Debounced live preview: once the user pauses typing, analyze the
            // complete Swift file and refresh the canvas from the latest source.
            RefreshPreview();
        };

        CodeEditor.Text = SampleCode;
        RefreshPreview();
    }

    private string DeviceLabel()
        => $"{_previewRuntime.Device.WidthPoints:0} × {_previewRuntime.Device.HeightPoints:0} pt";

    private void AttachPreviewRuntimeInput()
    {
        PhoneScreenClip.PreviewMouseLeftButtonDown += (_, e) =>
        {
            var point = e.GetPosition(PhoneScreenClip);
            _previewRuntime.Input.PointerDown(
                1, point.X, point.Y,
                PhoneScreenClip.ActualWidth, PhoneScreenClip.ActualHeight,
                DateTimeOffset.UtcNow);
        };

        PhoneScreenClip.PreviewMouseMove += (_, e) =>
        {
            if (e.LeftButton != MouseButtonState.Pressed) return;
            var point = e.GetPosition(PhoneScreenClip);
            _previewRuntime.Input.PointerMove(1, point.X, point.Y, DateTimeOffset.UtcNow);
        };

        PhoneScreenClip.PreviewMouseLeftButtonUp += (_, e) =>
        {
            var point = e.GetPosition(PhoneScreenClip);
            _previewRuntime.Input.PointerUp(1, point.X, point.Y, DateTimeOffset.UtcNow);
        };

        PhoneScreenClip.LostMouseCapture += (_, _) =>
            _previewRuntime.Input.PointerCancel(1, DateTimeOffset.UtcNow);
    }

    private void CodeEditor_TextChanged(object? sender, EventArgs e)
    {
        if (_isUpdating || !IsLoaded) return;

        StatusText.Text = "Swift構文を解析しています…";
        _swiftAnalysisTimer.Stop();
        _swiftAnalysisTimer.Start();
    }

    private static bool IsPathWithinProject(string root, string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        var relative = Path.GetRelativePath(Path.GetFullPath(root), Path.GetFullPath(path));
        return !Path.IsPathRooted(relative) && relative != ".." &&
            !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal);
    }

    private static List<string> EnumerateProjectSwiftFiles(string root, int maximumFiles = 500)
    {
        var excludedFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".git", ".build", ".swiftpm", "Pods", "Carthage", "DerivedData",
            "node_modules", ".vs", "bin", "obj", "build"
        };
        var pending = new Stack<string>();
        var files = new List<string>();
        pending.Push(root);

        while (pending.Count > 0 && files.Count < maximumFiles)
        {
            var directory = pending.Pop();
            try
            {
                foreach (var file in Directory.EnumerateFiles(directory, "*.swift", SearchOption.TopDirectoryOnly))
                {
                    files.Add(file);
                    if (files.Count >= maximumFiles) break;
                }

                foreach (var child in Directory.EnumerateDirectories(directory, "*", SearchOption.TopDirectoryOnly))
                {
                    if (!excludedFolders.Contains(Path.GetFileName(child)))
                        pending.Push(child);
                }
            }
            catch (UnauthorizedAccessException) { }
            catch (IOException) { }
        }

        return files.Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(file => file, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private string BuildPreviewSource()
    {
        if (string.IsNullOrWhiteSpace(_projectRoot) || !Directory.Exists(_projectRoot) ||
            !IsPathWithinProject(_projectRoot, _currentFile))
        {
            _previewSourceFileCount = 1;
            return CodeEditor.Text ?? string.Empty;
        }

        var files = EnumerateProjectSwiftFiles(_projectRoot);
        if (files.Count == 0)
        {
            _previewSourceFileCount = 1;
            return CodeEditor.Text ?? string.Empty;
        }

        var combined = new System.Text.StringBuilder();
        foreach (var file in files)
        {
            string source;
            try
            {
                source = !string.IsNullOrWhiteSpace(_currentFile) &&
                    string.Equals(file, _currentFile, StringComparison.OrdinalIgnoreCase)
                    ? CodeEditor.Text ?? string.Empty
                    : File.ReadAllText(file);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            if (source.Length > 2_000_000) continue;
            combined.AppendLine();
            combined.Append("// Preview source: ").AppendLine(Path.GetFileName(file));
            combined.AppendLine(source);
        }

        _previewSourceFileCount = files.Count;
        return combined.Length > 0 ? combined.ToString() : CodeEditor.Text ?? string.Empty;
    }

    private SwiftSourceAnalysisResult AnalyzeCurrentSwiftSource()
    {
        var source = BuildPreviewSource();
        var result = SwiftSourceAnalyzer.Analyze(source);
        _lastSwiftAnalysis = result;
        _lastAnalyzedSource = source;

        if (!result.IsAvailable)
        {
            StatusText.Text = "Swift parser unavailable: " + result.EngineError;
        }
        else if (result.IsValid)
        {
            StatusText.Text = $"Swift syntax OK · {_previewSourceFileCount} Swift files · {result.SyntaxNodeCount:N0} syntax nodes";
        }
        else
        {
            var first = result.Diagnostics.FirstOrDefault();
            StatusText.Text = first is null
                ? "Swift syntax error"
                : $"Swift syntax error · {first.Line}:{first.Column} · {first.Message}";
        }

        return result;
    }

    private void SwiftPreviewMode_Click(object sender, RoutedEventArgs e)
    {
        LiquidGlassWebView.Visibility = Visibility.Collapsed;
        StatusText.Text = "SwiftUI PreviewOS canvas";
    }

    private async void LiquidGlassMode_Click(object sender, RoutedEventArgs e)
    {
        var htmlPath = Path.Combine(
            AppContext.BaseDirectory, "Assets", "LiquidGlassOptical.html");

        if (!File.Exists(htmlPath))
        {
            MessageBox.Show(
                $"Liquid Glass asset was not found:\n{htmlPath}\n\nRebuild or reinstall SwiftUI Preview Studio.",
                "Liquid Glass Preview",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        LiquidGlassWebView.Visibility = Visibility.Visible;
        StatusText.Text = "Starting Liquid Glass renderer…";

        try
        {
            // Fail early with a clear message when the Evergreen WebView2 Runtime
            // is not installed on this Windows machine.
            _ = CoreWebView2Environment.GetAvailableBrowserVersionString();

            if (!_liquidGlassPreviewInitialized)
            {
                var userDataFolder = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "SwiftUI Preview Studio",
                    "WebView2");
                Directory.CreateDirectory(userDataFolder);

                var environment = await CoreWebView2Environment.CreateAsync(
                    userDataFolder: userDataFolder);
                await LiquidGlassWebView.EnsureCoreWebView2Async(environment);

                LiquidGlassWebView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
                LiquidGlassWebView.CoreWebView2.Settings.IsStatusBarEnabled = false;
                LiquidGlassWebView.CoreWebView2.Settings.IsZoomControlEnabled = false;

                LiquidGlassWebView.NavigationCompleted += (_, args) =>
                {
                    if (LiquidGlassWebView.Visibility != Visibility.Visible) return;
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        StatusText.Text = args.IsSuccess
                            ? "Liquid Glass Optical Engine · Ready"
                            : $"Liquid Glass load failed · {args.WebErrorStatus}";
                    }));
                };

                LiquidGlassWebView.Source = new Uri(Path.GetFullPath(htmlPath));
                _liquidGlassPreviewInitialized = true;
            }
            else
            {
                LiquidGlassWebView.CoreWebView2.Reload();
            }

            StatusText.Text = "Liquid Glass Optical Engine · WebView2";
        }
        catch (WebView2RuntimeNotFoundException)
        {
            LiquidGlassWebView.Visibility = Visibility.Collapsed;
            MessageBox.Show(
                "Liquid Glass Preview requires the Microsoft Edge WebView2 Runtime.\n\n" +
                "Install the Evergreen WebView2 Runtime, then restart SwiftUI Preview Studio.\n\n" +
                "https://developer.microsoft.com/microsoft-edge/webview2/",
                "WebView2 Runtime Required",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            StatusText.Text = "WebView2 Runtime not installed";
        }
        catch (Exception ex)
        {
            LiquidGlassWebView.Visibility = Visibility.Collapsed;
            StatusText.Text = "Liquid Glass preview could not start";
            MessageBox.Show(
                ex.Message,
                "Liquid Glass Preview Error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void RefreshButton_Click(object sender, RoutedEventArgs e) => RefreshPreview();

    private void PhoneScreenClip_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (sender is not FrameworkElement screen) return;

        // Clip the complete simulated iPhone screen to its rounded display glass.
        // ClipToBounds alone only clips to a rectangle in WPF.
        var width = screen.ActualWidth;
        var height = screen.ActualHeight;
        if (width <= 0 || height <= 0) return;

        var radius = Math.Min(50, Math.Min(width, height) / 2);
        screen.Clip = new RectangleGeometry(
            new Rect(0, 0, width, height),
            radius,
            radius);
    }

    private void RefreshPreview()
    {
        var analysis = AnalyzeCurrentSwiftSource();
        PreviewContent.Children.Clear();
        PreviewTabBar.Children.Clear();
        PreviewTabBarRow.Height = new GridLength(0);
        PreviewTabBarContainer.Visibility = Visibility.Collapsed;
        ConfigureDefaultPhoneAppearance();

        if (!analysis.IsAvailable)
        {
            _previewRuntime.Stop();
            AddText("Swift parserを起動できません", 17, FontWeights.Bold, "#B42318");
            AddText(analysis.EngineError ?? "Tree-sitter Swift grammar is unavailable.", 11, FontWeights.Normal, "#626873");
            return;
        }

        if (!analysis.IsValid)
        {
            _previewRuntime.Stop();
            AddText("Swift syntax error", 17, FontWeights.Bold, "#B42318");
            foreach (var diagnostic in analysis.Diagnostics.Take(8))
                AddText($"Line {diagnostic.Line}, Column {diagnostic.Column}: {diagnostic.Message}",
                    11, FontWeights.Normal, "#B42318");
            return;
        }

        try
        {
            _currentRoot = new SwiftParser(_lastAnalyzedSource ?? CodeEditor.Text).Parse();
            _previewUsesDarkCanvas = ContainsDarkGradient(_currentRoot);
            _previewRuntime.LoadScene(_currentRoot);
            _previewRuntime.Start();
            var layout = _previewRuntime.RefreshLayout();
            RenderNode(_currentRoot);
            StatusText.Text = $"PreviewOS running · {layout?.NodeCount ?? 0} layout nodes · {DeviceLabel()} · {_previewSourceFileCount} Swift files";
        }
        catch (FormatException)
        {
            // Full Swift syntax is valid. Only the current visual translator has
            // a narrower SwiftUI View subset; do not reject or mislabel the source.
            _currentRoot = null;
            _previewRuntime.Stop();
            AddText("Swiftコードを正常に読み取りました", 17, FontWeights.Bold, "#16865A");
            AddText("このコードの構文解析は成功しました。現在のプレビュー変換エンジンでは、このViewまたはSwiftコードの画面描画にまだ対応していません。",
                11, FontWeights.Normal, "#626873");
            StatusText.Text = $"Swift syntax OK · Preview translation not yet available · {analysis.SyntaxNodeCount:N0} syntax nodes";
        }
        catch (InvalidOperationException ex)
        {
            _currentRoot = null;
            _previewRuntime.Stop();
            AddText("Swift構文の解析は成功しました", 17, FontWeights.Bold, "#16865A");
            AddText("プレビュー変換エラー: " + ex.Message, 11, FontWeights.Normal, "#626873");
            StatusText.Text = "Swift syntax OK · Preview conversion error";
        }
    }

    private void ResetButton_Click(object sender, RoutedEventArgs e)
    {
        _isUpdating = true;
        CodeEditor.Text = SampleCode;
        _isUpdating = false;
        _currentFile = null;
        EditorFileName.Text = "ContentView.swift";
        RefreshPreview();
    }

    private void ExportButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var path = ProjectZipExporter.Export(CodeEditor.Text ?? string.Empty, _projectRoot, _currentFile);
            if (path is not null) StatusText.Text = $"Original Swift project exported: {path}";
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "ZIP export error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void OpenProject_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Xcodeプロジェクトのフォルダーを選択" };
        if (dialog.ShowDialog() != true) return;

        _projectRoot = dialog.FolderName;
        ProjectTree.Items.Clear();
        var root = new TreeViewItem
        {
            Header = "▾  " + Path.GetFileName(dialog.FolderName),
            IsExpanded = true,
            Tag = dialog.FolderName
        };
        ProjectTree.Items.Add(root);
        AddDirectory(root, dialog.FolderName, 0);
        _currentFile = null;
        var primarySwiftFile = EnumerateProjectSwiftFiles(dialog.FolderName)
            .OrderBy(file => Path.GetFileName(file).Equals("ContentView.swift", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ThenBy(file => file, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();
        if (primarySwiftFile is not null)
        {
            OpenCreatedFile(primarySwiftFile);
            StatusText.Text = $"Project opened · {Path.GetFileName(primarySwiftFile)} · all Swift files are available to preview";
        }
        else
        {
            CodeEditor.Text = string.Empty;
            StatusText.Text = "Project opened · No .swift source files found";
        }
    }

    private void AddDirectory(TreeViewItem parent, string path, int depth)
    {
        if (depth > 5) return;
        try
        {
            foreach (var dir in Directory.EnumerateDirectories(path).OrderBy(x => x))
            {
                var item = new TreeViewItem { Header = "▸  " + Path.GetFileName(dir), Tag = dir };
                AttachFileContextMenu(item);
                parent.Items.Add(item);
                item.Items.Add("Loading");
                item.Expanded += (_, _) =>
                {
                    if (item.Items.Count == 1 && item.Items[0] is string)
                    {
                        item.Items.Clear();
                        AddDirectory(item, dir, depth + 1);
                    }
                };
            }

            foreach (var file in Directory.EnumerateFiles(path)
                         .Where(x => Path.GetExtension(x).Equals(".swift", StringComparison.OrdinalIgnoreCase))
                         .OrderBy(x => x))
            {
                var fileItem = new TreeViewItem
                {
                    Header = "swift  " + Path.GetFileName(file),
                    Tag = file
                };
                AttachFileContextMenu(fileItem);
                parent.Items.Add(fileItem);
            }
        }
        catch (UnauthorizedAccessException) { }
        catch (IOException) { }
    }

    private void ProjectTree_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        // XAML can raise SelectedItemChanged while InitializeComponent is still
        // constructing the visual tree. Other named controls may not exist yet.
        if (!IsLoaded || ProjectTree is null || CodeEditor is null || EditorFileName is null || StatusText is null)
            return;

        if (ProjectTree.SelectedItem is not TreeViewItem item || item.Tag is not string path) return;

        if (path == "sample")
        {
            CodeEditor.Text = SampleCode;
            _currentFile = null;
            EditorFileName.Text = item.Header?.ToString() ?? "ContentView.swift";
            RefreshPreview();
            return;
        }

        if (!File.Exists(path) || !Path.GetExtension(path).Equals(".swift", StringComparison.OrdinalIgnoreCase))
            return;

        try
        {
            CodeEditor.Text = File.ReadAllText(path);
            _currentFile = path;
            EditorFileName.Text = Path.GetFileName(path);
            RefreshPreview();
        }
        catch (Exception ex) { StatusText.Text = "ファイルを開けません: " + ex.Message; }
    }

    private void CreateFile_Click(object sender, RoutedEventArgs e)
    {
        var folder = GetSelectedFolder();
        if (folder is null)
        {
            MessageBox.Show("先にプロジェクトを開いてください。", "ファイル作成");
            return;
        }
        var dialog = new SaveFileDialog
        {
            InitialDirectory = folder,
            Filter = "Swift files (*.swift)|*.swift",
            FileName = "NewView.swift",
            Title = "新しいSwiftファイルを作成"
        };
        if (dialog.ShowDialog() != true) return;
        try
        {
            if (File.Exists(dialog.FileName))
            {
                MessageBox.Show("同じ名前のファイルが既に存在します。");
                return;
            }
            File.WriteAllText(dialog.FileName, "import SwiftUI\n\nstruct NewView: View {\n    var body: some View {\n        VStack {\n            Text(\"Hello, SwiftUI!\")\n        }\n    }\n}\n");
            ReloadProjectTree();
            OpenCreatedFile(dialog.FileName);
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "ファイル作成エラー"); }
    }

    private void CreateFolder_Click(object sender, RoutedEventArgs e)
    {
        var folder = GetSelectedFolder();
        if (folder is null)
        {
            MessageBox.Show("先にプロジェクトを開いてください。", "フォルダー作成");
            return;
        }
        var name = PromptForText("新しいフォルダー名を入力してください", "NewFolder");
        if (string.IsNullOrWhiteSpace(name)) return;
        if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            MessageBox.Show("フォルダー名に使用できない文字が含まれています。");
            return;
        }
        try
        {
            var target = Path.Combine(folder, name);
            if (Directory.Exists(target) || File.Exists(target))
            {
                MessageBox.Show("同じ名前が既に存在します。");
                return;
            }
            Directory.CreateDirectory(target);
            ReloadProjectTree();
            StatusText.Text = "フォルダーを作成しました: " + target;
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "フォルダー作成エラー"); }
    }

    private void AttachFileContextMenu(TreeViewItem item)
    {
        var menu = new ContextMenu();
        var rename = new MenuItem { Header = "名前を変更" };
        rename.Click += (_, _) => RenameSelectedItem(item);
        var delete = new MenuItem { Header = "削除" };
        delete.Click += (_, _) => DeleteSelectedItem(item);
        menu.Items.Add(rename);
        menu.Items.Add(delete);
        item.ContextMenu = menu;
    }

    private void RenameSelectedItem(TreeViewItem item)
    {
        if (item.Tag is not string path || (!File.Exists(path) && !Directory.Exists(path))) return;
        var oldName = Path.GetFileName(path);
        var newName = PromptForText("新しい名前を入力してください", oldName);
        if (string.IsNullOrWhiteSpace(newName) || newName == oldName) return;
        if (newName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) { MessageBox.Show("使用できない文字が含まれています。"); return; }
        var destination = Path.Combine(Path.GetDirectoryName(path)!, newName);
        try
        {
            if (File.Exists(destination) || Directory.Exists(destination)) { MessageBox.Show("同じ名前が既に存在します。"); return; }
            if (File.Exists(path)) File.Move(path, destination); else Directory.Move(path, destination);
            if (_currentFile == path) _currentFile = destination;
            ReloadProjectTree();
            if (File.Exists(destination)) OpenCreatedFile(destination);
            StatusText.Text = "名前を変更しました: " + newName;
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "名前変更エラー"); }
    }

    private void DeleteSelectedItem(TreeViewItem item)
    {
        if (item.Tag is not string path || (!File.Exists(path) && !Directory.Exists(path))) return;
        var result = MessageBox.Show($"「{Path.GetFileName(path)}」を削除しますか？この操作は元に戻せません。",
            "削除の確認", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (result != MessageBoxResult.Yes) return;
        try
        {
            if (File.Exists(path)) File.Delete(path); else Directory.Delete(path, true);
            if (_currentFile == path) { _currentFile = null; CodeEditor.Text = string.Empty; EditorFileName.Text = "ファイル未選択"; }
            ReloadProjectTree();
            StatusText.Text = "削除しました: " + path;
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "削除エラー"); }
    }

    private string? GetSelectedFolder()
    {
        if (ProjectTree.SelectedItem is TreeViewItem selected && selected.Tag is string path)
        {
            if (Directory.Exists(path)) return path;
            if (File.Exists(path)) return Path.GetDirectoryName(path);
        }
        return _projectRoot;
    }

    private void ReloadProjectTree()
    {
        if (string.IsNullOrWhiteSpace(_projectRoot) || !Directory.Exists(_projectRoot)) return;
        ProjectTree.Items.Clear();
        var root = new TreeViewItem { Header = "▾  " + Path.GetFileName(_projectRoot), IsExpanded = true, Tag = _projectRoot };
        ProjectTree.Items.Add(root);
        AddDirectory(root, _projectRoot, 0);
    }

    private void OpenCreatedFile(string path)
    {
        CodeEditor.Text = File.ReadAllText(path);
        _currentFile = path;
        EditorFileName.Text = Path.GetFileName(path);
        RefreshPreview();
    }

    private static string? PromptForText(string message, string initialValue)
    {
        var dialog = new Window
        {
            Title = "名前の入力", Width = 390, Height = 155,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize, Owner = Application.Current.MainWindow,
            Background = Brush("#202631"), Foreground = Brushes.White
        };
        var panel = new StackPanel { Margin = new Thickness(16) };
        panel.Children.Add(new TextBlock { Text = message, Margin = new Thickness(0, 0, 0, 8) });
        var input = new TextBox { Text = initialValue, Padding = new Thickness(7) };
        panel.Children.Add(input);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        var ok = new Button { Content = "OK", IsDefault = true, MinWidth = 70, Margin = new Thickness(0, 0, 7, 0) };
        var cancel = new Button { Content = "キャンセル", IsCancel = true, MinWidth = 85 };
        ok.Click += (_, _) => dialog.DialogResult = true;
        buttons.Children.Add(ok); buttons.Children.Add(cancel); panel.Children.Add(buttons);
        dialog.Content = panel;
        return dialog.ShowDialog() == true ? input.Text.Trim() : null;
    }

    private void OpenFile_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Filter = "Swift files (*.swift)|*.swift|All files (*.*)|*.*",
            Title = "Swiftファイルを開く"
        };
        if (dialog.ShowDialog() != true) return;

        try
        {
            CodeEditor.Text = File.ReadAllText(dialog.FileName);
            _currentFile = dialog.FileName;
            EditorFileName.Text = Path.GetFileName(_currentFile);
            StatusText.Text = "Opened: " + _currentFile;
            RefreshPreview();
        }
        catch (Exception ex) { StatusText.Text = "Open failed: " + ex.Message; }
    }

    private void SaveFile_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_currentFile))
        {
            var dialog = new SaveFileDialog
            {
                Filter = "Swift files (*.swift)|*.swift",
                FileName = "ContentView.swift"
            };
            if (dialog.ShowDialog() != true) return;
            _currentFile = dialog.FileName;
        }

        try
        {
            File.WriteAllText(_currentFile, CodeEditor.Text);
            if (!string.IsNullOrWhiteSpace(_projectRoot) && _currentFile.StartsWith(_projectRoot, StringComparison.OrdinalIgnoreCase))
                ReloadProjectTree();
            StatusText.Text = "Saved: " + _currentFile;
        }
        catch (Exception ex) { StatusText.Text = "Save failed: " + ex.Message; }
    }

    private void RebuildPreviewFromCurrentRoot()
    {
        if (_currentRoot is null) return;
        _previewRuntime.RefreshLayout();
        PreviewContent.Children.Clear();
        PreviewTabBar.Children.Clear();
        RenderNode(_currentRoot);
    }

    private void RenderNode(UiNode root)
    {
        // System UI is drawn by PreviewOS over the full logical device surface.
        // The legacy WPF status bar, tab bar and home indicator stay hidden.
        PreviewTabBar.Children.Clear();
        PreviewTabBarRow.Height = new GridLength(0);
        PreviewTabBarContainer.Visibility = Visibility.Collapsed;

        if (_previewRuntime.DisplayMode != PreviewOSDisplayMode.App)
        {
            ConfigureDefaultPhoneAppearance();
        }
        else
        {
            var selectedContent = root.IsTabView && root.Children.Count > 0
                ? root.Children[Math.Clamp(_previewRuntime.SelectedTabIndex, 0, root.Children.Count - 1)]
                : root;
            ConfigureSafeAreaBackground(selectedContent);
        }

        RenderChildren(root);
    }

    private static Button CreateTabButton(string icon, string title, bool selected, Action onClick)
    {
        var content = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        content.Children.Add(new TextBlock
        {
            Text = icon, FontSize = 17, HorizontalAlignment = HorizontalAlignment.Center,
            Foreground = selected ? Brush("#087AFF") : Brush("#858B96")
        });
        content.Children.Add(new TextBlock
        {
            Text = title, FontSize = 9, HorizontalAlignment = HorizontalAlignment.Center,
            Foreground = selected ? Brush("#087AFF") : Brush("#858B96")
        });

        var button = new Button
        {
            Content = content,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(4, 2, 4, 2)
        };
        button.Click += (_, _) => onClick();
        return button;
    }

    private void RenderChildren(UiNode node)
    {
        // The Canvas is now painted by the independent PreviewOS drawing
        // surface. WPF controls are retained only for IDE chrome and tab bar.
        PreviewOSCanvas.PrefersLightContent = _phoneBackgroundIsDark;
        PreviewOSCanvas.Background = PhoneScreenClip.Background;
        PreviewOSCanvas.SetRuntime(_previewRuntime);
        PreviewOSCanvas.SetScene(_previewRuntime.LastLayout, HandlePreviewOSAction);
    }

    private void HandlePreviewOSAction(UiNode node)
    {
        var changed = _previewRuntime.InvokeAction(node);
        StatusText.Text = string.IsNullOrWhiteSpace(node.Text)
            ? "PreviewOS: Button action invoked"
            : $"PreviewOS: 「{node.Text}」";
        if (changed) RebuildPreviewFromCurrentRoot();
    }

    private UiNode? FindSafeAreaBackground(UiNode node)
    {
        if (node.Type == "Conditional")
        {
            var branch = node.StateStore?.EvaluateCondition(node.ConditionExpression) == true ? 0 : 1;
            return branch < node.Children.Count ? FindSafeAreaBackground(node.Children[branch]) : null;
        }

        if (node.IgnoresSafeArea &&
            (node.Type is "LinearGradient" or "RadialGradient" or "AngularGradient" or "Color" ||
             node.BackgroundColor is not null))
            return node;

        foreach (var child in node.Children)
        {
            var found = FindSafeAreaBackground(child);
            if (found is not null) return found;
        }
        return null;
    }

    private static bool IsDarkColor(string value)
    {
        try
        {
            var color = (Color)ColorConverter.ConvertFromString(value);
            var luminance = 0.2126 * color.R + 0.7152 * color.G + 0.0722 * color.B;
            return luminance < 150;
        }
        catch { return true; }
    }

    private void ConfigureDefaultPhoneAppearance()
    {
        _safeAreaBackgroundNodes.Clear();
        _phoneBackgroundIsDark = false;
        PhoneScreenClip.Background = Brush("#F5F5F7");
        StatusBarBackground.Background = Brush("#F5F5F7");
        PreviewScrollViewer.Background = Brush("#F5F5F7");
        PreviewOSCanvas.Background = Brush("#F5F5F7");
        HomeIndicatorContainer.Background = Brush("#17191D");
        HomeIndicatorContainer.BorderBrush = Brushes.Transparent;
        StatusClock.Foreground = Brush("#17191D");
        StatusIndicators.Foreground = Brush("#17191D");
    }

    private void ConfigureSafeAreaBackground(UiNode contentRoot)
    {
        _safeAreaBackgroundNodes.Clear();
        var background = FindSafeAreaBackground(contentRoot);
        if (background is null)
        {
            ConfigureDefaultPhoneAppearance();
            return;
        }

        _safeAreaBackgroundNodes.Add(background);
        Brush fullScreenBrush = background.Type switch
        {
            "LinearGradient" or "RadialGradient" or "AngularGradient" => CreateGradientBrush(background),
            "Color" => Brush(background.ForegroundColor ?? background.BackgroundColor ?? "#2874C8"),
            _ when background.BackgroundColor is not null => Brush(background.BackgroundColor),
            _ => Brush("#2874C8")
        };
        PhoneScreenClip.Background = fullScreenBrush;
        StatusBarBackground.Background = Brushes.Transparent;
        PreviewScrollViewer.Background = Brushes.Transparent;
        PreviewOSCanvas.Background = Brushes.Transparent;
        HomeIndicatorContainer.Background = _phoneBackgroundIsDark ? Brushes.White : Brush("#17191D");

        _phoneBackgroundIsDark = background.Type is "LinearGradient" or "RadialGradient" or "AngularGradient"
            ? background.GradientColors.Count == 0 || background.GradientColors.Any(IsDarkColor)
            : background.Type == "Color"
                ? IsDarkColor(background.ForegroundColor ?? background.BackgroundColor ?? "#2874C8")
                : IsDarkColor(background.BackgroundColor ?? "#2874C8");
        HomeIndicatorContainer.Background = _phoneBackgroundIsDark ? Brushes.White : Brush("#17191D");
        var statusForeground = _phoneBackgroundIsDark ? Brushes.White : Brush("#17191D");
        StatusClock.Foreground = statusForeground;
        StatusIndicators.Foreground = statusForeground;
        HomeIndicatorContainer.BorderBrush = Brushes.Transparent;
    }

    private static bool ContainsDarkGradient(UiNode node)
        => node.Type == "LinearGradient" || node.Children.Any(ContainsDarkGradient);

    private void ApplyPreviewAnimation(UiNode node, IEnumerable<UIElement> elements)
    {
        if (node.AnimationDurationMs is not double duration || duration <= 0) return;
        foreach (var element in elements.OfType<UIElement>())
        {
            var targetOpacity = element.Opacity;
            element.Opacity = 0;
            var animation = new DoubleAnimation(0, targetOpacity, TimeSpan.FromMilliseconds(duration))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            element.BeginAnimation(UIElement.OpacityProperty, animation);
        }
    }

    private static double GetBoundNumericValue(UiNode node, double fallback)
    {
        if (node.BindingKey is null || node.StateStore is null ||
            !node.StateStore.TryGet(node.BindingKey, out var value) || value is null)
            return fallback;

        return double.TryParse(Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture),
            System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture,
            out var parsed) ? parsed : fallback;
    }

    private static Brush CreateGradientBrush(UiNode node)
    {
        var colors = node.GradientColors.Count > 0
            ? node.GradientColors
            : new List<string> { "#5A4EBE", "#233169", "#080C1C" };
        var stops = new GradientStopCollection();
        for (var i = 0; i < colors.Count; i++)
        {
            var offset = colors.Count <= 1 ? 0 : (double)i / (colors.Count - 1);
            stops.Add(new GradientStop(Brush(colors[i]).Color, offset));
        }

        if (node.Type == "RadialGradient") return new RadialGradientBrush(stops);
        // AngularGradient is approximated with a linear gradient on WPF.
        return new LinearGradientBrush(stops, 90);
    }

    private void RenderElement(UiNode node, Panel parent)
    {
        if (_safeAreaBackgroundNodes.Contains(node)) return;

        if (node.IsGlass)
        {
            var glass = new Border
            {
                CornerRadius = new CornerRadius(node.CornerRadius ?? 22),
                Padding = new Thickness(14, 12, 14, 12),
                Margin = new Thickness(0, 5, 0, 12),
                Background = new LinearGradientBrush(new GradientStopCollection
                {
                    new(Color.FromArgb(218, 255, 255, 255), 0),
                    new(Color.FromArgb(148, 226, 238, 255), 0.48),
                    new(Color.FromArgb(188, 255, 255, 255), 1)
                }, 35),
                BorderBrush = new LinearGradientBrush(new GradientStopCollection
                {
                    new(Color.FromArgb(245, 255, 255, 255), 0),
                    new(Color.FromArgb(105, 126, 150, 190), 0.52),
                    new(Color.FromArgb(215, 255, 255, 255), 1)
                }, 45),
                BorderThickness = new Thickness(1),
                Effect = new DropShadowEffect
                {
                    Color = Color.FromArgb(75, 35, 52, 85),
                    BlurRadius = 18,
                    ShadowDepth = 5,
                    Opacity = 0.45
                }
            };

            parent.Children.Add(glass);
            ApplyPreviewAnimation(node, new[] { glass });
            var inner = new StackPanel();
            glass.Child = inner;
            node.IsGlass = false;
            _glassDepth++;
            RenderElementCore(node, inner);
            _glassDepth--;
            node.IsGlass = true;
            return;
        }

        var beforeCount = parent.Children.Count;
        RenderElementCore(node, parent);
        var rendered = parent.Children.Cast<UIElement>().Skip(beforeCount).ToList();
        if (rendered.Count == 0) return;

        var needsLayoutWrapper = node.BackgroundColor is not null || node.Padding is not null ||
            node.Width is not null || node.Height is not null || node.Opacity is not null ||
            node.CornerRadius is not null;
        if (!needsLayoutWrapper) { ApplyPreviewAnimation(node, rendered); return; }

        foreach (var element in rendered) parent.Children.Remove(element);
        UIElement content;
        if (rendered.Count == 1)
        {
            content = rendered[0];
        }
        else
        {
            var contentStack = new StackPanel();
            foreach (var element in rendered) contentStack.Children.Add(element);
            content = contentStack;
        }

        var wrapper = new Border
        {
            Child = content,
            Background = node.BackgroundColor is null ? null : Brush(node.BackgroundColor),
            Padding = new Thickness(node.Padding ?? 0),
            CornerRadius = new CornerRadius(node.CornerRadius ?? 0),
            Width = node.Width ?? double.NaN,
            Height = node.Height ?? double.NaN,
            Opacity = node.Opacity ?? 1,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        parent.Children.Add(wrapper);
        ApplyPreviewAnimation(node, new[] { wrapper });
    }

    private void RenderElementCore(UiNode node, Panel parent)
    {
        switch (node.Type)
        {
            case "Text":
                AddText(node.StateStore?.ResolveText(node.Text) ?? node.Text, node.FontSize ?? 16, FontWeights.Regular,
                    node.ForegroundColor ?? "#17191D", parent);
                if (parent.Children.Count > 0 && parent.Children[parent.Children.Count - 1] is TextBlock previewText)
                {
                    if (node.Width is not null) previewText.Width = node.Width.Value;
                    if (node.Opacity is not null) previewText.Opacity = node.Opacity.Value;
                    if (node.LineLimit is not null)
                    {
                        previewText.TextTrimming = TextTrimming.CharacterEllipsis;
                        previewText.MaxHeight = node.FontSize.GetValueOrDefault(16) * 1.45 * node.LineLimit.Value;
                    }
                    previewText.FontWeight = node.IsBold ? FontWeights.Bold : FontWeights.Regular;
                    previewText.FontStyle = node.IsItalic ? FontStyles.Italic : FontStyles.Normal;
                    previewText.TextAlignment = node.TextAlignment switch
                    {
                        "center" => TextAlignment.Center,
                        "trailing" => TextAlignment.Right,
                        _ => TextAlignment.Left
                    };
                }
                break;

            case "Button":
                object buttonContent = node.Text;
                if (node.Children.Count > 0)
                {
                    var buttonLabel = new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    foreach (var labelChild in node.Children) RenderElement(labelChild, buttonLabel);
                    SetTextForeground(buttonLabel, Brush(node.ForegroundColor ?? "#FFFFFF"));
                    buttonContent = buttonLabel;
                }
                var button = new Button
                {
                    Content = buttonContent,
                    Padding = new Thickness(18, 11, 18, 11),
                    Margin = new Thickness(0, 5, 0, 9),
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    Background = Brush(node.BackgroundColor ?? "#087AFF"),
                    Foreground = Brush(node.ForegroundColor ?? "#FFFFFF"),
                    BorderThickness = new Thickness(0),
                    FontSize = 14,
                    Cursor = System.Windows.Input.Cursors.Hand
                };
                button.Click += (_, _) =>
                {
                    var changed = _previewRuntime.InvokeAction(node);
                    StatusText.Text = $"「{node.Text}」がタップされました";
                    if (changed && _currentRoot is not null) RebuildPreviewFromCurrentRoot();
                };
                parent.Children.Add(button);
                break;

            case "Image":
                AddText(node.SystemImage.Length > 0 ? Glyph(node.SystemImage) : "▧ " + node.Text,
                    32, FontWeights.Medium, "#3978D6", parent);
                break;

            case "Spacer":
                parent.Children.Add(new Border { Height = 20 });
                break;

            case "Divider":
                parent.Children.Add(new Border
                {
                    Height = 1, Background = Brush("#D7D9DE"),
                    Margin = new Thickness(0, 8, 0, 12)
                });
                break;

            case "ZStack":
                var overlay = new Grid();
                parent.Children.Add(overlay);
                foreach (var child in node.Children) RenderElement(child, overlay);
                break;

            case "VStack": case "HStack":
            case "ScrollView": case "NavigationSplitView":
            case "List": case "Form": case "Section": case "Group":
            case "LazyVStack": case "LazyHStack":
                var orientation = node.Type is "HStack" or "LazyHStack" or "GridRow" or "LazyHGrid"
                    ? Orientation.Horizontal : Orientation.Vertical;
                var stack = new StackPanel { Orientation = orientation };
                parent.Children.Add(stack);
                var renderedChildren = new List<FrameworkElement>();
                foreach (var child in node.Children)
                {
                    var childStart = stack.Children.Count;
                    RenderElement(child, stack);
                    renderedChildren.AddRange(stack.Children.Cast<UIElement>()
                        .Skip(childStart).OfType<FrameworkElement>());
                }
                var spacing = node.Spacing ?? 8;
                for (var childIndex = 0; childIndex < renderedChildren.Count - 1; childIndex++)
                {
                    var element = renderedChildren[childIndex];
                    var margin = element.Margin;
                    element.Margin = orientation == Orientation.Vertical
                        ? new Thickness(margin.Left, margin.Top, margin.Right, margin.Bottom + spacing)
                        : new Thickness(margin.Left, margin.Top, margin.Right + spacing, margin.Bottom);
                }
                break;

            case "NavigationStack":
                var navigationPanel = new StackPanel();
                parent.Children.Add(navigationPanel);
                if (node.NavigationContext?.Current is UiNode currentDestination)
                {
                    var backButton = new Button
                    {
                        Content = "‹  Back",
                        HorizontalAlignment = HorizontalAlignment.Left,
                        Padding = new Thickness(10, 6, 12, 6),
                        Margin = new Thickness(0, 0, 0, 10),
                        Background = Brush("#E8EDF5"),
                        Foreground = Brush("#1D2939")
                    };
                    backButton.Click += (_, _) =>
                    {
                        node.NavigationContext.GoBack();
                        RebuildPreviewFromCurrentRoot();
                    };
                    navigationPanel.Children.Add(backButton);
                    RenderElement(currentDestination, navigationPanel);
                }
                else
                {
                    foreach (var child in node.Children) RenderElement(child, navigationPanel);
                }
                break;

            case "LinearGradient": case "RadialGradient": case "AngularGradient":
                parent.Children.Add(new Border
                {
                    MinHeight = 720,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    VerticalAlignment = VerticalAlignment.Stretch,
                    Background = CreateGradientBrush(node)
                });
                break;

            case "Color":
                parent.Children.Add(new Border
                {
                    MinHeight = 760,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    VerticalAlignment = VerticalAlignment.Stretch,
                    Background = Brush(node.ForegroundColor ?? node.BackgroundColor ?? "#2874C8")
                });
                break;

            case "AsyncImage":
                AddText("▧  " + (node.Text.Length > 0 ? node.Text : "Image preview"), 14, FontWeights.Medium, "#667085", parent);
                break;

            case "Picker":
                if (!string.IsNullOrWhiteSpace(node.Text))
                    AddText(node.Text, 13, FontWeights.Medium, "#252A32", parent);
                var picker = new ComboBox
                {
                    MinWidth = 130,
                    Padding = new Thickness(8, 5, 8, 5),
                    Margin = new Thickness(0, 4, 0, 10),
                    HorizontalAlignment = HorizontalAlignment.Stretch
                };
                foreach (var option in node.Children)
                {
                    if (option.Type == "Text" && !string.IsNullOrWhiteSpace(option.Text))
                        picker.Items.Add(new PreviewPickerOption(option.Text, option.TagValue ?? option.Text));
                }
                if (node.BindingKey is not null && node.StateStore?.TryGet(node.BindingKey, out var pickerValue) == true)
                {
                    var selectedValue = Convert.ToString(pickerValue);
                    picker.SelectedItem = picker.Items.Cast<PreviewPickerOption>()
                        .FirstOrDefault(option => string.Equals(
                            Convert.ToString(option.Value), selectedValue, StringComparison.Ordinal));
                }
                if (picker.SelectedIndex < 0 && picker.Items.Count > 0) picker.SelectedIndex = 0;
                picker.SelectionChanged += (_, _) =>
                {
                    if (node.BindingKey is not null && picker.SelectedItem is PreviewPickerOption selectedOption)
                    {
                        _previewRuntime.SetBinding(node.StateStore, node.BindingKey, selectedOption.Value);
                        if (_currentRoot is not null) RebuildPreviewFromCurrentRoot();
                    }
                };
                parent.Children.Add(picker);
                break;

            case "ColorPicker":
                var colorPicker = new ComboBox
                {
                    MinWidth = 130,
                    Padding = new Thickness(8, 5, 8, 5),
                    Margin = new Thickness(0, 4, 0, 10),
                    HorizontalAlignment = HorizontalAlignment.Stretch
                };
                var colorChoices = new Dictionary<string, string>
                {
                    ["Blue"] = "#007AFF", ["Red"] = "#FF3B30",
                    ["Green"] = "#34C759", ["Purple"] = "#AF52DE",
                    ["Orange"] = "#FF9500"
                };
                foreach (var choice in colorChoices.Keys) colorPicker.Items.Add(choice);
                colorPicker.SelectedIndex = 0;
                colorPicker.SelectionChanged += (_, _) =>
                {
                    if (node.BindingKey is not null && colorPicker.SelectedItem is string choice)
                    {
                        _previewRuntime.SetBinding(node.StateStore, node.BindingKey, colorChoices[choice]);
                        if (_currentRoot is not null) RebuildPreviewFromCurrentRoot();
                    }
                };
                parent.Children.Add(colorPicker);
                break;

            case "DatePicker":
                if (!string.IsNullOrWhiteSpace(node.Text))
                    AddText(node.Text, 13, FontWeights.SemiBold, "#252A32", parent);
                var datePicker = new DatePicker { Margin = new Thickness(0, 5, 0, 10) };
                if (node.BindingKey is not null &&
                    node.StateStore?.TryGet(node.BindingKey, out var dateValue) == true &&
                    DateTime.TryParse(Convert.ToString(dateValue), out var initialDate))
                    datePicker.SelectedDate = initialDate;
                datePicker.SelectedDateChanged += (_, _) =>
                {
                    if (node.BindingKey is not null && datePicker.SelectedDate is DateTime selectedDate)
                    {
                        _previewRuntime.SetBinding(node.StateStore, node.BindingKey, selectedDate.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
                    }
                };
                parent.Children.Add(datePicker);
                break;

            case "Stepper":
                if (!string.IsNullOrWhiteSpace(node.Text))
                    AddText(node.Text, 13, FontWeights.SemiBold, "#252A32", parent);
                var stepperPanel = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(0, 5, 0, 10)
                };
                var stepperValue = 0d;
                if (node.BindingKey is not null && node.StateStore?.TryGet(node.BindingKey, out var storedStepValue) == true)
                    double.TryParse(Convert.ToString(storedStepValue, System.Globalization.CultureInfo.InvariantCulture),
                        System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out stepperValue);
                var stepperText = new TextBlock
                {
                    Text = stepperValue.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture),
                    MinWidth = 42,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextAlignment = TextAlignment.Center,
                    Foreground = Brush("#17191D")
                };
                var decrement = new Button { Content = "−", MinWidth = 34, Padding = new Thickness(8, 4, 8, 4) };
                var increment = new Button { Content = "+", MinWidth = 34, Padding = new Thickness(8, 4, 8, 4) };
                void ChangeStepper(double delta)
                {
                    var next = stepperValue + delta;
                    if (node.MinimumValue is double minimum) next = Math.Max(next, minimum);
                    if (node.MaximumValue is double maximum) next = Math.Min(next, maximum);
                    if (node.BindingKey is not null)
                        _previewRuntime.SetBinding(node.StateStore, node.BindingKey,
                            Math.Abs(next % 1) < 0.000001 ? (object)(int)next : next);
                    if (_currentRoot is not null) RebuildPreviewFromCurrentRoot();
                }
                decrement.Click += (_, _) => ChangeStepper(-1);
                increment.Click += (_, _) => ChangeStepper(1);
                stepperPanel.Children.Add(decrement);
                stepperPanel.Children.Add(stepperText);
                stepperPanel.Children.Add(increment);
                parent.Children.Add(stepperPanel);
                break;

            case "TextEditor":
                var textEditor = new TextBox
                {
                    Text = node.BindingKey is not null &&
                        node.StateStore?.TryGet(node.BindingKey, out var editorValue) == true
                            ? Convert.ToString(editorValue) ?? "" : node.Text,
                    AcceptsReturn = true,
                    MinHeight = 90,
                    Padding = new Thickness(10),
                    Margin = new Thickness(0, 5, 0, 10),
                    Background = Brushes.White,
                    Foreground = Brush("#17191D"),
                    TextWrapping = TextWrapping.Wrap,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto
                };
                if (node.BindingKey is not null)
                {
                    textEditor.TextChanged += (_, _) => _previewRuntime.SetBinding(node.StateStore, node.BindingKey, textEditor.Text);
                    textEditor.LostFocus += (_, _) =>
                    {
                        if (_currentRoot is not null) RebuildPreviewFromCurrentRoot();
                    };
                }
                parent.Children.Add(textEditor);
                break;

            case "NavigationLink":
                object navigationLinkContent = node.Text.Length > 0 ? node.Text : "Open";
                if (node.Children.Count > 1)
                {
                    var linkLabel = new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    foreach (var labelChild in node.Children[1].Children)
                        RenderElement(labelChild, linkLabel);
                    SetTextForeground(linkLabel, Brush("#075DB5"));
                    navigationLinkContent = linkLabel;
                }
                var navigationLink = new Button
                {
                    Content = navigationLinkContent,
                    Padding = new Thickness(12, 9, 12, 9),
                    Margin = new Thickness(0, 4, 0, 8),
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    Background = Brush("#E8F1FC"),
                    Foreground = Brush("#075DB5")
                };
                navigationLink.Click += (_, _) =>
                {
                    if (node.NavigationContext is not null && node.Children.Count > 0)
                    {
                        node.NavigationContext.Navigate(node.Children[0]);
                        RebuildPreviewFromCurrentRoot();
                    }
                };
                parent.Children.Add(navigationLink);
                break;

            case "Menu":
                var navButton = new Button { Content = node.Text.Length > 0 ? node.Text : "Menu", Padding = new Thickness(12, 9, 12, 9), Margin = new Thickness(0, 4, 0, 8), HorizontalAlignment = HorizontalAlignment.Stretch };
                parent.Children.Add(navButton);
                break;

            case "RoundedRectangle": case "Rectangle": case "Circle": case "Ellipse":
            case "Capsule": case "UnevenRoundedRectangle":
                var shapeHeight = node.Height ?? 76;
                var isEllipse = node.Type is "Circle" or "Ellipse";
                parent.Children.Add(new Border
                {
                    Width = node.Width ?? (isEllipse ? shapeHeight : double.NaN),
                    Height = shapeHeight,
                    MinWidth = 40,
                    CornerRadius = new CornerRadius(isEllipse || node.Type == "Capsule"
                        ? 100 : node.CornerRadius ?? 18),
                    Background = Brush(node.BackgroundColor ?? node.ForegroundColor ?? "#DDE7F8"),
                    BorderBrush = node.StrokeColor is null ? Brushes.Transparent : Brush(node.StrokeColor),
                    BorderThickness = new Thickness(node.StrokeColor is null ? 0 : node.StrokeWidth ?? 1),
                    Margin = new Thickness(0, 5, 0, 10)
                });
                break;

            case "Path":
                AddText("Path preview is limited to supported primitive shapes", 11, FontWeights.Normal, "#667085", parent);
                break;

            case "Toggle": case "TextField": case "SecureField":
            case "Slider": case "ProgressView":
                var toggleInitialValue = true;
                if (node.BindingKey is not null && node.StateStore is not null &&
                    node.StateStore.TryGet(node.BindingKey, out var toggleValue) && toggleValue is bool initialToggleValue)
                    toggleInitialValue = initialToggleValue;

                FrameworkElement control = node.Type switch
                {
                    "Toggle" => new CheckBox
                    {
                        Content = node.Text,
                        IsChecked = toggleInitialValue,
                        Margin = new Thickness(0, 5, 0, 10), Foreground = Brush("#17191D")
                    },
                    "TextField" => new TextBox
                    {
                        Text = "",
                        ToolTip = node.Text,
                        Padding = new Thickness(10),
                        Margin = new Thickness(0, 5, 0, 10),
                        Background = Brushes.White, Foreground = Brush("#17191D")
                    },
                    "SecureField" => new PasswordBox
                    {
                        Password = node.BindingKey is not null &&
                            node.StateStore?.TryGet(node.BindingKey, out var passwordValue) == true
                                ? Convert.ToString(passwordValue) ?? "" : "",
                        Padding = new Thickness(10), Margin = new Thickness(0, 5, 0, 10)
                    },
                    "Slider" => new Slider
                    {
                        Minimum = node.MinimumValue ?? 0,
                        Maximum = node.MaximumValue ?? 1,
                        Value = GetBoundNumericValue(node, 0.5),
                        Margin = new Thickness(0, 8, 0, 12)
                    },
                    _ => new ProgressBar
                    {
                        Minimum = node.MinimumValue ?? 0,
                        Maximum = node.MaximumValue ?? 1,
                        Value = GetBoundNumericValue(node, 0.65),
                        Height = 5, Margin = new Thickness(0, 8, 0, 12)
                    }
                };
                if (control is Slider boundSlider && node.BindingKey is not null)
                {
                    boundSlider.ValueChanged += (_, args) =>
                    {
                        _previewRuntime.SetBinding(node.StateStore, node.BindingKey, args.NewValue);
                    };
                    boundSlider.PreviewMouseLeftButtonUp += (_, _) =>
                    {
                        if (_currentRoot is not null) RebuildPreviewFromCurrentRoot();
                    };
                    boundSlider.KeyUp += (_, _) =>
                    {
                        _previewRuntime.SetBinding(node.StateStore, node.BindingKey, boundSlider.Value);
                        if (_currentRoot is not null) RebuildPreviewFromCurrentRoot();
                    };
                }
                if (control is CheckBox toggleControl && node.BindingKey is not null)
                {
                    toggleControl.Checked += (_, _) =>
                    {
                        _previewRuntime.SetBinding(node.StateStore, node.BindingKey, true);
                        if (_currentRoot is not null) RebuildPreviewFromCurrentRoot();
                    };
                    toggleControl.Unchecked += (_, _) =>
                    {
                        _previewRuntime.SetBinding(node.StateStore, node.BindingKey, false);
                        if (_currentRoot is not null) RebuildPreviewFromCurrentRoot();
                    };
                }
                if (control is PasswordBox boundPasswordBox && node.BindingKey is not null)
                {
                    boundPasswordBox.PasswordChanged += (_, _) =>
                        _previewRuntime.SetBinding(node.StateStore, node.BindingKey, boundPasswordBox.Password);
                    boundPasswordBox.LostFocus += (_, _) =>
                    {
                        if (_currentRoot is not null) RebuildPreviewFromCurrentRoot();
                    };
                }
                if (control is TextBox boundTextBox && node.BindingKey is not null)
                {
                    boundTextBox.Text = node.StateStore?.TryGet(node.BindingKey, out var textValue) == true
                        ? Convert.ToString(textValue) ?? "" : "";
                    boundTextBox.LostFocus += (_, _) =>
                    {
                        _previewRuntime.SetBinding(node.StateStore, node.BindingKey, boundTextBox.Text);
                        if (_currentRoot is not null) RebuildPreviewFromCurrentRoot();
                    };
                }
                if (node.Type is "TextField" or "SecureField" or "Slider" or "ProgressView")
                {
                    var labeledControl = new StackPanel();
                    if (!string.IsNullOrWhiteSpace(node.Text))
                        AddText(node.Text, 13, FontWeights.Medium, "#252A32", labeledControl);
                    labeledControl.Children.Add(control);
                    parent.Children.Add(labeledControl);
                }
                else
                {
                    parent.Children.Add(control);
                }
                break;

            case "Label":
                AddText(Glyph(node.SystemImage) + "  " + node.Text,
                    15, FontWeights.Medium, "#252A32", parent);
                break;

            case "CustomView":
                var previousCustomValues = new Dictionary<string, (bool Exists, object? Value)>(StringComparer.Ordinal);
                foreach (var argument in node.LocalState)
                {
                    object? previousValue = null;
                    var existed = node.StateStore is not null &&
                        node.StateStore.TryGet(argument.Key, out previousValue);
                    previousCustomValues[argument.Key] = (existed, previousValue);
                    node.StateStore?.Set(argument.Key, argument.Value);
                }
                foreach (var child in node.Children) RenderElement(child, parent);
                foreach (var previous in previousCustomValues)
                {
                    if (previous.Value.Exists) node.StateStore?.Set(previous.Key, previous.Value.Value);
                    else node.StateStore?.Remove(previous.Key);
                }
                break;

            case "ForEach":
                IReadOnlyList<object?> loopItems = node.InlineItems;
                if (node.InlineItems.Count == 0 && node.RangeStart is int rangeStart &&
                    node.RangeEndExclusive is int rangeEnd && rangeEnd > rangeStart)
                    loopItems = Enumerable.Range(rangeStart, Math.Min(rangeEnd - rangeStart, 1000))
                        .Cast<object?>().ToList();
                else if (node.InlineItems.Count == 0 && node.CollectionKey is not null)
                    node.StateStore?.TryGetCollection(node.CollectionKey, out loopItems);
                object? previousItem = null;
                var hadPreviousItem = node.StateStore is not null &&
                    node.StateStore.TryGet(node.ItemVariable, out previousItem);
                foreach (var item in loopItems)
                {
                    node.StateStore?.Set(node.ItemVariable, item);
                    foreach (var child in node.Children) RenderElement(child, parent);
                }
                if (node.StateStore is not null)
                {
                    if (hadPreviousItem) node.StateStore.Set(node.ItemVariable, previousItem);
                    else node.StateStore.Remove(node.ItemVariable);
                }
                break;

            case "Conditional":
                var conditionalStart = parent.Children.Count;
                var branchIndex = node.StateStore?.EvaluateCondition(node.ConditionExpression) == true ? 0 : 1;
                if (branchIndex < node.Children.Count)
                    RenderElement(node.Children[branchIndex], parent);
                ApplyPreviewAnimation(node, parent.Children.Cast<UIElement>().Skip(conditionalStart));
                break;

            case "EmptyView":
                break;

            case "AnyView": case "GeometryReader":
            case "GridRow":
            case "ViewThatFits": case "DisclosureGroup": case "GroupBox":
            case "ControlGroup": case "LabeledContent":
                var genericContainer = new StackPanel
                {
                    Orientation = node.Type is "GridRow" or "LazyHGrid"
                        ? Orientation.Horizontal : Orientation.Vertical,
                    Margin = new Thickness(0, 3, 0, 8)
                };
                if (node.BackgroundColor is not null)
                    genericContainer.Background = Brush(node.BackgroundColor);
                if (node.Padding is not null)
                    genericContainer.Margin = new Thickness(node.Padding.Value);
                parent.Children.Add(genericContainer);
                foreach (var child in node.Children) RenderElement(child, genericContainer);
                if (node.Type == "LabeledContent" && !string.IsNullOrWhiteSpace(node.Text))
                    AddText(node.Text, 13, FontWeights.SemiBold, "#252A32", genericContainer);
                break;

            case "Grid":
                var gridRows = new StackPanel();
                parent.Children.Add(gridRows);
                foreach (var child in node.Children) RenderElement(child, gridRows);
                break;

            case "LazyVGrid": case "LazyHGrid":
                var grid = new UniformGrid
                {
                    Columns = node.Type == "LazyHGrid" ? 0 : Math.Max(1, node.GridItemCount == 0 ? 2 : node.GridItemCount),
                    Rows = node.Type == "LazyHGrid" ? Math.Max(1, node.GridItemCount == 0 ? 2 : node.GridItemCount) : 0
                };
                parent.Children.Add(grid);
                foreach (var child in node.Children) RenderElement(child, grid);
                break;

            case "Gauge":
                parent.Children.Add(new ProgressBar
                {
                    Minimum = 0, Maximum = 100, Value = 65, Height = 8,
                    Margin = new Thickness(0, 8, 0, 12)
                });
                break;

            case "ContentUnavailableView":
                AddText("▧  " + (node.Text.Length > 0 ? node.Text : "No Content"),
                    18, FontWeights.SemiBold, "#667085", parent);
                break;

            case "ShareLink": case "EditButton": case "Link":
                parent.Children.Add(new Button
                {
                    Content = node.Text.Length > 0 ? node.Text : node.Type,
                    Padding = new Thickness(12, 8, 12, 8),
                    Margin = new Thickness(0, 4, 0, 8)
                });
                break;

            default:
                if (node.Children.Count > 0)
                    foreach (var child in node.Children) RenderElement(child, parent);
                else if (!string.IsNullOrWhiteSpace(node.Text))
                    AddText(node.Text, 14, FontWeights.Regular, "#252A32", parent);
                break;
        }
    }

    private static void SetTextForeground(Panel panel, Brush foreground)
    {
        foreach (var child in panel.Children)
        {
            if (child is TextBlock textBlock)
                textBlock.Foreground = foreground;
            else if (child is Panel nestedPanel)
                SetTextForeground(nestedPanel, foreground);
            else if (child is Border border && border.Child is Panel borderPanel)
                SetTextForeground(borderPanel, foreground);
            else if (child is ContentControl contentControl && contentControl.Content is Panel contentPanel)
                SetTextForeground(contentPanel, foreground);
        }
    }

    private void AddText(string value, double size, FontWeight weight, string color, Panel? parent = null)
    {
        if (_previewUsesDarkCanvas)
        {
            if (color.Equals("#17191D", StringComparison.OrdinalIgnoreCase)) color = "#F8FAFC";
            else if (color.Equals("#6B7280", StringComparison.OrdinalIgnoreCase)) color = "#D0D5DD";
        }

        // The material panel is already bright and translucent. Use stable,
        // high-contrast foreground text instead of reflective text gradients,
        // which caused glyphs to disappear on some backgrounds.
        Brush foreground = _glassDepth > 0 ? Brush("#26364A") : Brush(color);

        (parent ?? PreviewContent).Children.Add(new TextBlock
        {
            Text = value,
            FontSize = size,
            FontWeight = weight,
            Foreground = foreground,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 9),
            Effect = _glassDepth > 0
                ? new DropShadowEffect
                {
                    Color = Color.FromArgb(35, 0, 18, 42),
                    BlurRadius = 1,
                    ShadowDepth = 0,
                    Opacity = 0.22
                }
                : null
        });
    }

    private static SolidColorBrush Brush(string value)
        => (SolidColorBrush)new BrushConverter().ConvertFromString(value)!;

    private static string Glyph(string name) => name switch
    {
        "house" or "house.fill" => "⌂",
        "gear" or "gearshape" => "⚙",
        "sparkles" => "✦",
        "heart" or "heart.fill" => "♥",
        "person" or "person.fill" => "●",
        "star" or "star.fill" => "★",
        "waveform" => "≋",
        "bell" => "♢",
        "magnifyingglass" => "⌕",
        "chevron.right" => "›",
        "calendar" => "▦",
        "chart.bar" => "▥",
        "book" => "▤",
        "bolt" => "ϟ",
        "cloud" => "☁",
        _ => "✧"
    };
}