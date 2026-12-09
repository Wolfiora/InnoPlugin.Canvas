using System;
using System.Collections.Generic;
using Xunit;
using Inno.Adapter.UI.RmlUi.Authoring;
using Inno.Assets;
using Inno.UI.Assets;

namespace Inno.Plugin.Canvas.Tests;

public sealed class CanvasRcssImportTests
{
    [Fact]
    public void ExternalStylesAndFontPathsStayInsideTheirAssetSource()
    {
        List<AssetPath> reads = [];
        var frontend = new RmlUiDocumentFrontend();
        UIDocumentAnalysis result = frontend.Analyze(
            new UIDocumentSourceFile(
                "~Samples/Menu.rml",
                "<rml><head><link type='text/rcss' href='Styles/Menu.rcss' /></head><body /></rml>",
                path =>
                {
                    reads.Add(path);
                    return path.localPath.EndsWith("Menu.rcss", StringComparison.Ordinal)
                           ? "@import '../Common.rcss'; body { font-family: Interface; }"
                           : "@font-face { font-family: Interface; src: url('Fonts/Lato.ttf'); font-weight: 700; }";
                }
            )
        );

        Assert.True(result.succeeded);
        Assert.Equal([
            AssetPath.Project("~Samples/Styles/Menu.rcss"),
            AssetPath.Project("~Samples/Common.rcss")
        ], reads);
        Assert.Contains("<style>", result.text);
        Assert.Equal("~Samples/Fonts/Lato.ttf", Assert.Single(result.fonts).assetPath);
        Assert.Equal(700, Assert.Single(result.fonts).weight);
    }
}
