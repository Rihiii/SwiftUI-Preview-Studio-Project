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
        AddText(archive, "project.yml", ProjectSpec);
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

The preview tool supports a limited SwiftUI-like subset: TabView, VStack, HStack, Text, Button, Spacer and tabItem/Label.
""";
}