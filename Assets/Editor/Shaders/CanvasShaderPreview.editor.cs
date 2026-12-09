using InnoEditor.Rendering;
using InnoEditor.Shaders;
using InnoEngine.Rendering;

namespace Inno.Plugin.Canvas;

/// <summary>
/// Previews the Canvas material contract on an isolated textured UI quad.
/// </summary>
[ShaderPreviewProvider("inno.canvas.material")]
public sealed class CanvasShaderPreview : ShaderPreviewProvider
{
    /// <inheritdoc/>
    public override EditorViewportLayer CreateLayer(ShaderPreviewContext context)
    {
        var data = new RenderFrameData();
        data.Set(CanvasShaderPreviewPipeline.channel, context);
        return new("inno.canvas.shader-preview", new RenderPipelineAsset
        {
            pipelineTypeId = CanvasShaderPreviewPipeline.PIPELINE_ID
        }, data, 0);
    }
}
