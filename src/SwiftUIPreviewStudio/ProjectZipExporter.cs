using System.IO;
using System.IO.Compression;
using System.Text;
using Microsoft.Win32;

namespace SwiftUIPreviewStudio;

internal static class ProjectZipExporter
{
    public static string? Export(UiNode root)
    {
        var dialog = new SaveFileDialog
        {
            Title = "SwiftUIプロジェクトZIPを書き出す",
            Filter = "ZIPファイル (*.zip)|*.zip",
            FileName = "SwiftUIPreviewExport.zip",
            AddExtension = true,
            DefaultExt = ".zip"
        };
        if (dialog.ShowDialog() != true) return null;

        using var stream = new FileStream(dialog.FileName, FileMode.Create, FileAccess.ReadWrite, FileShare.None);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Create);
        AddText(archive, "Sources/SwiftUIPreviewExport/ContentView.swift", SwiftCodeGenerator.Generate(root));
        AddText(archive, "Sources/SwiftUIPreviewExport/SwiftUIPreviewExportApp.swift", AppSource);
        AddText(archive, "project.yml", BuildProjectSpec(null));
        AddText(archive, ".github/workflows/build-ipa.yml", Workflow);
        AddText(archive, "README.md", Readme);
        return dialog.FileName;
    }

    private static void AddText(ZipArchive archive, string path, string content)
    {
        var entry = archive.CreateEntry(path, CompressionLevel.Optimal);
        using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
        writer.Write(content);
    }

    public static string? Export(string editorSource, string? projectRoot, string? currentFile)
    {
        var dialog = new SaveFileDialog
        {
            Title = "SwiftUIプロジェクトZIPを書き出す",
            Filter = "ZIPファイル (*.zip)|*.zip",
            FileName = "SwiftUIPreviewExport.zip",
            AddExtension = true,
            DefaultExt = ".zip"
        };
        if (dialog.ShowDialog() != true) return null;

        WriteArchive(dialog.FileName, editorSource, projectRoot, currentFile);
        return dialog.FileName;
    }

    internal static void WriteArchive(string outputPath, string editorSource, string? projectRoot, string? currentFile)
    {
        using var stream = new FileStream(outputPath, FileMode.Create, FileAccess.ReadWrite, FileShare.None);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Create);
        var sourceFiles = new List<string>();
        var includedSources = 0;
        var hasAppEntry = false;

        if (!string.IsNullOrWhiteSpace(projectRoot) && Directory.Exists(projectRoot) &&
            IsPathWithinRoot(projectRoot, currentFile))
        {
            sourceFiles = EnumerateSwiftFiles(projectRoot).ToList();
            foreach (var file in sourceFiles)
            {
                try
                {
                    var source = string.Equals(file, currentFile, StringComparison.OrdinalIgnoreCase)
                        ? editorSource ?? string.Empty
                        : File.ReadAllText(file);
                    var relative = Path.GetRelativePath(projectRoot, file).Replace(Path.DirectorySeparatorChar, '/');
                    AddText(archive, "Sources/SwiftUIPreviewExport/" + relative, source);
                    includedSources++;
                    hasAppEntry |= ContainsAppEntry(source);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            }

            CopyAssetFiles(archive, projectRoot);
        }

        if (includedSources == 0)
        {
            AddText(archive, "Sources/SwiftUIPreviewExport/ContentView.swift", editorSource ?? string.Empty);
            hasAppEntry = ContainsAppEntry(editorSource ?? string.Empty);
        }

        if (!hasAppEntry)
            AddText(archive, "Sources/SwiftUIPreviewExport/SwiftUIPreviewExportApp.swift", AppSource);

        AddText(archive, "project.yml", BuildProjectSpec(projectRoot));
        AddText(archive, ".github/workflows/build-ipa.yml", Workflow);
        AddText(archive, "README.md", Readme);
    }

    private static bool IsPathWithinRoot(string root, string? candidate)
    {
        if (string.IsNullOrWhiteSpace(candidate)) return false;
        var relative = Path.GetRelativePath(Path.GetFullPath(root), Path.GetFullPath(candidate));
        return !Path.IsPathRooted(relative) &&
            relative != ".." &&
            !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal);
    }


    private static IEnumerable<string> EnumerateSwiftFiles(string root)
    {
        var excluded = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".git", ".build", ".swiftpm", "DerivedData", "Pods", "Carthage",
            "node_modules", ".vs", "bin", "obj", "build"
        };
        var pending = new Stack<string>();
        pending.Push(root);
        while (pending.Count > 0)
        {
            var directory = pending.Pop();
            IEnumerable<string> files;
            IEnumerable<string> directories;
            try
            {
                files = Directory.EnumerateFiles(directory, "*.swift", SearchOption.TopDirectoryOnly).ToArray();
                directories = Directory.EnumerateDirectories(directory, "*", SearchOption.TopDirectoryOnly).ToArray();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { continue; }

            foreach (var file in files) yield return file;
            foreach (var child in directories)
                if (!excluded.Contains(Path.GetFileName(child))) pending.Push(child);
        }
    }

    private static void CopyAssetFiles(ZipArchive archive, string root)
    {
        var excluded = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".git", ".build", ".swiftpm", "DerivedData", "Pods", "Carthage",
            "node_modules", ".vs", "bin", "obj", "build"
        };
        var pending = new Stack<string>();
        pending.Push(root);
        while (pending.Count > 0)
        {
            var directory = pending.Pop();
            IEnumerable<string> files;
            IEnumerable<string> directories;
            try
            {
                files = Directory.EnumerateFiles(directory, "*", SearchOption.TopDirectoryOnly).ToArray();
                directories = Directory.EnumerateDirectories(directory, "*", SearchOption.TopDirectoryOnly).ToArray();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { continue; }

            foreach (var file in files)
            {
                var relative = Path.GetRelativePath(root, file);
                var normalized = relative.Replace(Path.DirectorySeparatorChar, '/');
                if (!normalized.Contains(".xcassets/", StringComparison.OrdinalIgnoreCase) &&
                    !normalized.StartsWith("Resources/", StringComparison.OrdinalIgnoreCase))
                    continue;
                try
                {
                    var entry = archive.CreateEntry("Sources/SwiftUIPreviewExport/" + normalized, CompressionLevel.Optimal);
                    using var input = File.OpenRead(file);
                    using var output = entry.Open();
                    input.CopyTo(output);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            }

            foreach (var child in directories)
                if (!excluded.Contains(Path.GetFileName(child))) pending.Push(child);
        }
    }

    private static bool ContainsAppEntry(string source)
        => source.Contains("@main", StringComparison.Ordinal) &&
           source.Contains(": App", StringComparison.Ordinal);

    private const string AppSource = """
import SwiftUI

@main
struct SwiftUIPreviewExportApp: App {
    var body: some Scene {
        WindowGroup {
            ContentView()
        }
    }
}
""";

    private static string BuildProjectSpec(string? projectRoot)
    {
        var projectSpec = ProjectSpec;
        var appIconName = FindAppIconName(projectRoot);
        var appIconSetting = appIconName is null ? "" : appIconName;
        return projectSpec.Replace("__APP_ICON_NAME__", appIconSetting, StringComparison.Ordinal);
    }

    private static string? FindAppIconName(string? projectRoot)
    {
        if (string.IsNullOrWhiteSpace(projectRoot) || !Directory.Exists(projectRoot)) return null;

        var excluded = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".git", ".build", ".swiftpm", "Pods", "Carthage", "DerivedData",
            "node_modules", ".vs", "bin", "obj", "build"
        };
        var pending = new Stack<string>();
        pending.Push(projectRoot);

        while (pending.Count > 0)
        {
            var directory = pending.Pop();
            IEnumerable<string> directories;
            try
            {
                directories = Directory.EnumerateDirectories(directory, "*", SearchOption.TopDirectoryOnly).ToArray();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { continue; }

            foreach (var child in directories)
            {
                var name = Path.GetFileName(child);
                if (name.EndsWith(".appiconset", StringComparison.OrdinalIgnoreCase))
                    return Path.GetFileNameWithoutExtension(name);
                if (!excluded.Contains(name))
                    pending.Push(child);
            }
        }
        return null;
    }

    private const string ProjectSpec = """
name: SwiftUIPreviewExport
options:
  bundleIdPrefix: com.example
  deploymentTarget:
    iOS: "16.0"
targets:
  SwiftUIPreviewExport:
    type: application
    platform: iOS
    sources:
      - Sources/SwiftUIPreviewExport
    settings:
      base:
        PRODUCT_BUNDLE_IDENTIFIER: com.example.SwiftUIPreviewExport
        PRODUCT_NAME: SwiftUIPreviewExport
        SWIFT_VERSION: "5.0"
        ASSETCATALOG_COMPILER_APPICON_NAME: "__APP_ICON_NAME__"
        TARGETED_DEVICE_FAMILY: "1,2"
        GENERATE_INFOPLIST_FILE: YES
        INFOPLIST_KEY_UIApplicationSceneManifest_Generation: YES
        INFOPLIST_KEY_UILaunchScreen_Generation: YES
        INFOPLIST_KEY_UISupportedInterfaceOrientations_iPhone: "UIInterfaceOrientationPortrait"
""";

    private const string Workflow = """
name: Build unsigned iOS package
on:
  workflow_dispatch:
  push:
    branches: [ main ]
jobs:
  build:
    runs-on: macos-15
    steps:
      - uses: actions/checkout@v4
      - name: Install XcodeGen
        run: brew install xcodegen
      - name: Generate Xcode project
        run: xcodegen generate
      - name: Build for iPhone
        run: |
          xcodebuild -project SwiftUIPreviewExport.xcodeproj \
            -scheme SwiftUIPreviewExport \
            -configuration Release \
            -sdk iphoneos \
            -destination 'generic/platform=iOS' \
            -derivedDataPath build/DerivedData \
            CODE_SIGNING_ALLOWED=NO build
      - name: Package unsigned IPA
        run: |
          APP_PATH="build/DerivedData/Build/Products/Release-iphoneos/SwiftUIPreviewExport.app"
          test -d "$APP_PATH"
          mkdir -p Payload
          cp -R "$APP_PATH" Payload/
          ditto -c -k --sequesterRsrc --keepParent Payload SwiftUIPreviewExport-unsigned.ipa
      - uses: actions/upload-artifact@v4
        with:
          name: SwiftUIPreviewExport-unsigned-IPA
          path: SwiftUIPreviewExport-unsigned.ipa
          if-no-files-found: error
""";

    private const string Readme = """
# SwiftUI Preview Studio Export

This is an XcodeGen-based iOS project generated from the supported SwiftUI Preview Studio subset.

## Build
1. Open this repository on GitHub.
2. Select Actions, then Build unsigned iOS package, then Run workflow.
3. Download the SwiftUIPreviewExport-unsigned-IPA artifact.

## Important signing note
The generated IPA is unsigned. It is a build/package artifact for inspection and is not installable on a normal iPhone until it is signed with a valid Apple development/distribution certificate and provisioning profile. This workflow does not create or bypass Apple signing credentials.

The ZIP contains the original Swift source files from the opened project and supported asset catalogs. If no @main App type is present, a minimal app entry point is added automatically. The generated iOS build does not sign the application.
""";
}