using System;
using System.Buffers.Binary;
using InnoEditor.Shaders;
using InnoEngine.Rendering;

namespace Inno.Plugin.Canvas;

/// <summary>
/// Draws an isolated compiled Canvas shader without opening a UI context or Scene.
/// </summary>
[RenderPipelineExtension(PIPELINE_ID)]
public sealed class CanvasShaderPreviewPipeline : RenderPipeline
{
    /// <summary>
    /// Identifies the Editor-only Canvas shader preview pipeline.
    /// </summary>
    public const string PIPELINE_ID = "inno.canvas.shader-preview";

    private static readonly RenderBindingID TEXTURE_BINDING = new("s_canvasTexture");

    private static readonly RenderVertexLayout VERTEX_LAYOUT = new(
        [
            new RenderVertexAttribute(RenderVertexSemantic.Position, RenderVertexFormat.Float3, 0),
            new RenderVertexAttribute(RenderVertexSemantic.TextureCoordinate0, RenderVertexFormat.Float2, 12),
            new RenderVertexAttribute(RenderVertexSemantic.Color0, RenderVertexFormat.UInt8Normalized4, 20)
        ],
        24
    );

    private static readonly byte[] VERTEX_BYTES = CreateVertices();
    private static readonly byte[] INDEX_BYTES = [0, 0, 1, 0, 2, 0, 0, 0, 2, 0, 3, 0];
    private static readonly byte[] TEXTURE_BYTES = CreateTexture();
    private static readonly float[] IDENTITY = [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1];

    /// <summary>
    /// Gets the frame-only preview input channel.
    /// </summary>
    public static RenderDataChannelID channel => new(PIPELINE_ID);

    /// <inheritdoc/>
    public override void Build(RenderPipelineContext context)
    {
        if (!context.request.data.TryGet(channel, out ShaderPreviewContext? preview) || preview is null)
        {
            throw new InvalidOperationException("Canvas preview input is missing.");
        }
        if (!context.outputTexture.isValid)
        {
            throw new InvalidOperationException("A Canvas preview requires an offscreen output.");
        }
        if (!context.resourceService.TryResolveMaterialArtifact(
            preview.resourceID,
            preview.artifact,
            preview.material,
            CanvasIDs.materialContract,
            CanvasIDs.premultipliedRole,
            ShaderProgramKind.Raster,
            VERTEX_LAYOUT,
            null,
            preview.diagnostics,
            out RenderMaterialPass? material
        ) || material is null
        ) {
            return;
        }

        IRenderResourceService resources = context.resourceService;
        PersistentBufferHandle vertices = resources.AcquireBuffer(
            new RenderPersistentResourceID(PIPELINE_ID + "/vertices"),
            1,
            new PersistentBufferDescriptor(new RenderBufferDescriptor(4, 24, RenderBufferUsage.Vertex), VERTEX_LAYOUT),
            VERTEX_BYTES,
            "Canvas preview vertices"
        );
        PersistentBufferHandle indices = resources.AcquireBuffer(
            new RenderPersistentResourceID(PIPELINE_ID + "/indices"),
            1,
            new PersistentBufferDescriptor(
                new RenderBufferDescriptor(6, 2, RenderBufferUsage.Index),
                indexFormat: RenderIndexFormat.UInt16
            ),
            INDEX_BYTES,
            "Canvas preview indices"
        );
        PersistentTextureHandle texture = resources.AcquireTexture(
            new RenderPersistentResourceID(PIPELINE_ID + "/texture"),
            1,
            new RenderTextureDescriptor(8, 8, RenderTextureFormat.RGBA8, RenderTextureUsage.Sampled),
            [new RenderTextureSubresourceData(0, 0, TEXTURE_BYTES)],
            "Canvas preview texture"
        );

        var data = new DrawData(material, vertices, indices, texture, context.request.viewport);
        RasterPassBuilder pass = context.graph.AddRasterPass(
            "Canvas shader preview",
            new RenderPhaseID(PIPELINE_ID),
            data,
            static (
                value,
                render
            ) => Draw(value, render.commands)
        );
        pass.SetViewTransform(IDENTITY, IDENTITY);
        pass.UseColorAttachment(
            context.outputTexture,
            0,
            RenderLoadAction.Clear,
            RenderStoreAction.Store,
            new RenderClearColor(0.055f, 0.055f, 0.065f, 1f)
        );
        context.graph.MarkOutput(context.outputTexture);
    }

    private static void Draw(
        DrawData data,
        RenderCommandEncoder commands
    ) {
        commands.SetViewport(0, 0, data.viewport.width, data.viewport.height);
        data.material.Bind(commands);
        if (data.material.UsesBinding(TEXTURE_BINDING, RenderShaderBindingKind.Texture))
        {
            commands.BindTexture(TEXTURE_BINDING, data.texture, RenderSamplerState.linearClamp);
        }
        commands.BindVertexBuffer(data.vertices);
        commands.BindIndexBuffer(data.indices);
        commands.DrawIndexed(6);
    }

    private static byte[] CreateVertices()
    {
        float[] positionsAndUvs =
        [
            -0.8f, -0.8f, 0f, 0f, 1f,
             0.8f, -0.8f, 0f, 1f, 1f,
             0.8f,  0.8f, 0f, 1f, 0f,
            -0.8f,  0.8f, 0f, 0f, 0f
        ];
        var bytes = new byte[4 * 24];
        for (int vertex = 0; vertex < 4; vertex++)
        {
            for (int component = 0; component < 5; component++)
            {
                BinaryPrimitives.WriteSingleLittleEndian(
                    bytes.AsSpan(vertex * 24 + component * 4, 4),
                    positionsAndUvs[vertex * 5 + component]
                );
            }
            bytes.AsSpan(vertex * 24 + 20, 4).Fill(byte.MaxValue);
        }
        return bytes;
    }

    private static byte[] CreateTexture()
    {
        var pixels = new byte[8 * 8 * 4];
        for (int y = 0; y < 8; y++)
        {
            for (int x = 0; x < 8; x++)
            {
                int offset = (y * 8 + x) * 4;
                bool border = x is 0 or 7 || y is 0 or 7;
                pixels[offset] = border ? (byte)112 : (byte)77;
                pixels[offset + 1] = border ? (byte)140 : (byte)114;
                pixels[offset + 2] = byte.MaxValue;
                pixels[offset + 3] = byte.MaxValue;
            }
        }
        return pixels;
    }

    private sealed record DrawData(
        RenderMaterialPass material,
        PersistentBufferHandle vertices,
        PersistentBufferHandle indices,
        PersistentTextureHandle texture,
        RenderViewport viewport
    );
}
