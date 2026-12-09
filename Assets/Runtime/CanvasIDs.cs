using InnoEngine.Rendering;

namespace Inno.Plugin.Canvas;

/// <summary>
/// Publishes the stable protocols owned by the Canvas rendering plugin.
/// </summary>
public static class CanvasIDs
{
    internal const string DEFAULT_MATERIAL_PATH = "Materials/Canvas.imaterial";

    /// <summary>
    /// Gets the world-content source extension identity.
    /// </summary>
    public const string CONTENT_SOURCE = "inno.canvas.world-content";

    /// <summary>
    /// Gets the Canvas shader creation template identity.
    /// </summary>
    public const string SHADER_TEMPLATE = "inno.canvas.shader-template";

    /// <summary>
    /// Gets the material contract consumed by the Canvas pipeline.
    /// </summary>
    public static ShaderContractID materialContract => new("inno.canvas.material");

    /// <summary>
    /// Gets the premultiplied-alpha pass role consumed by the Canvas pipeline.
    /// </summary>
    public static ShaderPassRoleID premultipliedRole => new("inno.canvas.premultiplied");
}
