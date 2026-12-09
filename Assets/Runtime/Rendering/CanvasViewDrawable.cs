using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using InnoEngine.Mathematics;
using InnoEngine.Rendering;
using InnoEngine.UI;

namespace Inno.Plugin.Canvas;

internal sealed class CanvasViewDrawable : IViewDrawable, IDisposable
{
    private const int VERTEX_STRIDE = 24;
    private static readonly RenderBindingID TEXTURE_BINDING = new("s_canvasTexture");

    private static readonly RenderVertexLayout VERTEX_LAYOUT = new(
        [
            new RenderVertexAttribute(RenderVertexSemantic.Position, RenderVertexFormat.Float3, 0),
            new RenderVertexAttribute(RenderVertexSemantic.TextureCoordinate0, RenderVertexFormat.Float2, 12),
            new RenderVertexAttribute(RenderVertexSemantic.Color0, RenderVertexFormat.UInt8Normalized4, 20)
        ],
        VERTEX_STRIDE
    );

    private static readonly RenderTextureDescriptor WHITE_TEXTURE = new(
        1,
        1,
        RenderTextureFormat.RGBA8,
        RenderTextureUsage.Sampled
    );

    private static readonly IReadOnlyList<RenderTextureSubresourceData> WHITE_DATA =
    [
        new RenderTextureSubresourceData(0, 0, [byte.MaxValue, byte.MaxValue, byte.MaxValue, byte.MaxValue])
    ];

    private readonly string m_scope;
    private readonly MaterialAsset m_material;
    private readonly CanvasRenderState m_renderState;
    private readonly Dictionary<int, GeometryState> m_geometry = [];
    private readonly HashSet<RenderPersistentResourceID> m_resourceIDs = [];
    private UIRenderFrame m_frame = UIRenderFrame.empty;
    private Matrix m_transform;
    private int m_width;
    private int m_height;
    private IRenderResourceService? m_resources;
    private bool m_disposed;

    internal CanvasViewDrawable(
        string scope,
        MaterialAsset material,
        CanvasRenderState renderState
    ) {
        ArgumentException.ThrowIfNullOrWhiteSpace(scope);
        ArgumentNullException.ThrowIfNull(material);
        ArgumentNullException.ThrowIfNull(renderState);
        m_scope = scope;
        m_material = material;
        m_renderState = renderState;
    }

    public bool TryPrepare(
        RenderPipelineContext context,
        RenderView view,
        out IPreparedViewDrawable? prepared
    ) {
        ObjectDisposedException.ThrowIf(m_disposed, this);
        ArgumentNullException.ThrowIfNull(context);
        _ = view;
        prepared = null;
        m_resources = context.resourceService;
        context.resourceService.PrewarmMaterial(m_material);
        if (!context.resourceService.TryResolveGraphicsMaterial(
            m_material,
            CanvasIDs.materialContract,
            CanvasIDs.premultipliedRole,
            VERTEX_LAYOUT,
            overrides: null,
            out RenderMaterialPass? material
        )
            || material is null
        ) {
            return false;
        }
        PersistentTextureHandle white = AcquireWhite(context.resourceService);
        bool usesTexture = material.UsesBinding(TEXTURE_BINDING, RenderShaderBindingKind.Texture);
        var commands = new List<PreparedCommand>(m_frame.commands.Count);
        for (int index = 0; index < m_frame.commands.Count; index++)
        {
            UIDrawCommand draw = m_frame.commands[index];
            if (!m_renderState.meshes.TryGetValue(draw.mesh.value, out UIMeshUpdate? mesh))
            {
                throw new InvalidOperationException($"Canvas references unavailable mesh {draw.mesh.value}.");
            }
            GeometryState geometry = GetGeometry(index, draw, mesh);
            if (geometry.indexCount == 0)
            {
                continue;
            }
            if (geometry.index32 && !context.capabilities.Supports(GraphicsCapability.Index32))
            {
                continue;
            }
            RenderPersistentResourceID vertexID = VertexID(index);
            RenderPersistentResourceID indexID = IndexID(index);
            m_resourceIDs.Add(vertexID);
            m_resourceIDs.Add(indexID);
            PersistentBufferHandle vertices = context.resourceService.AcquireBuffer(
                vertexID,
                geometry.revision,
                new PersistentBufferDescriptor(
                    new RenderBufferDescriptor(geometry.vertexCount, VERTEX_STRIDE, RenderBufferUsage.Vertex),
                    VERTEX_LAYOUT
                ),
                geometry.vertices,
                $"Canvas {m_scope} vertices {index}"
            );
            PersistentBufferHandle indices = context.resourceService.AcquireBuffer(
                indexID,
                geometry.revision,
                new PersistentBufferDescriptor(
                    new RenderBufferDescriptor(
                        geometry.indexCount,
                        geometry.index32 ? sizeof(uint) : sizeof(ushort),
                        RenderBufferUsage.Index
                    ),
                    indexFormat: geometry.index32 ? RenderIndexFormat.UInt32 : RenderIndexFormat.UInt16
                ),
                geometry.indices,
                $"Canvas {m_scope} indices {index}"
            );
            PersistentTextureHandle texture = white;
            if (draw.texture.isValid)
            {
                if (!m_renderState.textures.TryGetValue(draw.texture.value, out UITextureUpdate? update))
                {
                    throw new InvalidOperationException($"Canvas references unavailable texture {draw.texture.value}.");
                }
                RenderPersistentResourceID textureID = TextureID(draw.texture.value);
                m_resourceIDs.Add(textureID);
                texture = context.resourceService.AcquireTexture(
                    textureID,
                    unchecked((long)update.revision),
                    new RenderTextureDescriptor(update.width, update.height, RenderTextureFormat.RGBA8, RenderTextureUsage.Sampled),
                    [new RenderTextureSubresourceData(0, 0, update.pixels.Span)],
                    $"Canvas {m_scope} texture {draw.texture.value}"
                );
            }
            commands.Add(new PreparedCommand(vertices, indices, geometry.indexCount, texture));
        }
        prepared = new PreparedDrawable(material, commands.ToArray(), usesTexture);
        return true;
    }

    public void Dispose()
    {
        if (m_disposed)
        {
            return;
        }
        if (m_resources is not null)
        {
            foreach (RenderPersistentResourceID id in m_resourceIDs)
            {
                try
                {
                    m_resources.Release(id);
                }
                catch (ObjectDisposedException) { }
            }
        }
        m_resourceIDs.Clear();
        m_geometry.Clear();
        m_frame = UIRenderFrame.empty;
        m_disposed = true;
    }

    internal void Update(
        UIRenderFrame frame,
        int width,
        int height,
        Matrix transform
    ) {
        ArgumentNullException.ThrowIfNull(frame);
        ObjectDisposedException.ThrowIf(m_disposed, this);
        m_frame = frame;
        m_width = width;
        m_height = height;
        m_transform = transform;
        m_renderState.Apply(frame);
        foreach (UITextureHandle texture in frame.releasedTextures)
        {
            Release(TextureID(texture.value));
        }
        foreach (int index in new List<int>(m_geometry.Keys))
        {
            if (index < frame.commands.Count)
            {
                continue;
            }
            m_geometry.Remove(index);
            Release(VertexID(index));
            Release(IndexID(index));
        }
    }

    private GeometryState GetGeometry(
        int index,
        UIDrawCommand draw,
        UIMeshUpdate mesh
    ) {
        UIClipRectangle clip = draw.scissorEnabled
                               ? draw.scissor
                               : new UIClipRectangle(0, 0, m_width, m_height);
        var key = new GeometryKey(draw.mesh.value, mesh.revision, clip, m_width, m_height, m_transform);
        if (m_geometry.TryGetValue(index, out GeometryState? state) && state.key == key)
        {
            return state;
        }
        List<UIVertex> vertices = [];
        List<uint> indices = [];
        float left = Math.Clamp(clip.x, 0, m_width);
        float top = Math.Clamp(clip.y, 0, m_height);
        float right = Math.Clamp((long)clip.x + clip.width, 0, m_width);
        float bottom = Math.Clamp((long)clip.y + clip.height, 0, m_height);
        if (right > left && bottom > top)
        {
            for (int triangle = 0; triangle + 2 < mesh.indices.Count; triangle += 3)
            {
                var polygon = new List<UIVertex>(3)
                {
                    mesh.vertices[checked((int)mesh.indices[triangle])],
                    mesh.vertices[checked((int)mesh.indices[triangle + 1])],
                    mesh.vertices[checked((int)mesh.indices[triangle + 2])]
                };
                polygon = Clip(polygon, static vertex => vertex.x, left, keepGreater: true);
                polygon = Clip(polygon, static vertex => vertex.x, right, keepGreater: false);
                polygon = Clip(polygon, static vertex => vertex.y, top, keepGreater: true);
                polygon = Clip(polygon, static vertex => vertex.y, bottom, keepGreater: false);
                if (polygon.Count < 3)
                {
                    continue;
                }
                uint start = checked((uint)vertices.Count);
                vertices.AddRange(polygon);
                for (uint corner = 1; corner + 1 < polygon.Count; corner++)
                {
                    indices.Add(start);
                    indices.Add(start + corner);
                    indices.Add(start + corner + 1);
                }
            }
        }
        bool index32 = vertices.Count > ushort.MaxValue;
        var vertexBytes = new byte[checked(vertices.Count * VERTEX_STRIDE)];
        for (int vertexIndex = 0; vertexIndex < vertices.Count; vertexIndex++)
        {
            UIVertex vertex = vertices[vertexIndex];
            Vector3 world = Vector3.Transform(
                new Vector3(vertex.x / m_width - 0.5f, 0.5f - vertex.y / m_height, 0f),
                m_transform
            );
            Span<byte> target = vertexBytes.AsSpan(vertexIndex * VERTEX_STRIDE, VERTEX_STRIDE);
            BinaryPrimitives.WriteSingleLittleEndian(target, world.x);
            BinaryPrimitives.WriteSingleLittleEndian(target[4..], world.y);
            BinaryPrimitives.WriteSingleLittleEndian(target[8..], world.z);
            BinaryPrimitives.WriteSingleLittleEndian(target[12..], vertex.u);
            BinaryPrimitives.WriteSingleLittleEndian(target[16..], vertex.v);
            BinaryPrimitives.WriteUInt32LittleEndian(target[20..], vertex.color);
        }
        var indexBytes = new byte[indices.Count * (index32 ? sizeof(uint) : sizeof(ushort))];
        for (int valueIndex = 0; valueIndex < indices.Count; valueIndex++)
        {
            Span<byte> target = indexBytes.AsSpan(valueIndex * (index32 ? sizeof(uint) : sizeof(ushort)));
            if (index32)
            {
                BinaryPrimitives.WriteUInt32LittleEndian(target, indices[valueIndex]);
            }
            else
            {
                BinaryPrimitives.WriteUInt16LittleEndian(target, checked((ushort)indices[valueIndex]));
            }
        }
        long revision = unchecked((long)Hash(vertexBytes, indexBytes));
        state = new GeometryState(key, vertexBytes, indexBytes, vertices.Count, indices.Count, index32, revision);
        m_geometry[index] = state;
        return state;
    }

    private PersistentTextureHandle AcquireWhite(IRenderResourceService resources)
    {
        var id = new RenderPersistentResourceID($"{m_scope}.white");
        m_resourceIDs.Add(id);
        return resources.AcquireTexture(id, 1, WHITE_TEXTURE, WHITE_DATA, "Canvas white texture");
    }

    private void Release(RenderPersistentResourceID id)
    {
        if (m_resourceIDs.Remove(id))
        {
            m_resources?.Release(id);
        }
    }

    private RenderPersistentResourceID VertexID(int index) => new($"{m_scope}.draw.{index}.vertices");

    private RenderPersistentResourceID IndexID(int index) => new($"{m_scope}.draw.{index}.indices");

    private RenderPersistentResourceID TextureID(ulong id) => new($"{m_scope}.texture.{id}");

    private static List<UIVertex> Clip(
        IReadOnlyList<UIVertex> polygon,
        Func<UIVertex, float> coordinate,
        float boundary,
        bool keepGreater
    ) {
        var result = new List<UIVertex>(polygon.Count + 2);
        if (polygon.Count == 0)
        {
            return result;
        }
        UIVertex previous = polygon[^1];
        float previousCoordinate = coordinate(previous);
        bool previousInside = keepGreater ? previousCoordinate >= boundary : previousCoordinate <= boundary;
        foreach (UIVertex current in polygon)
        {
            float currentCoordinate = coordinate(current);
            bool currentInside = keepGreater ? currentCoordinate >= boundary : currentCoordinate <= boundary;
            if (previousInside != currentInside)
            {
                float t = (boundary - previousCoordinate) / (currentCoordinate - previousCoordinate);
                result.Add(Interpolate(previous, current, t));
            }
            if (currentInside)
            {
                result.Add(current);
            }
            previous = current;
            previousCoordinate = currentCoordinate;
            previousInside = currentInside;
        }
        return result;
    }

    private static UIVertex Interpolate(
        UIVertex a,
        UIVertex b,
        float t
    ) {
        uint color = 0;
        for (int shift = 0; shift < 32; shift += 8)
        {
            float channel = ((a.color >> shift) & 0xFF) * (1f - t) + ((b.color >> shift) & 0xFF) * t;
            color |= (uint)Math.Clamp((int)MathF.Round(channel), 0, 255) << shift;
        }
        return new UIVertex(
            a.x + (b.x - a.x) * t,
            a.y + (b.y - a.y) * t,
            a.u + (b.u - a.u) * t,
            a.v + (b.v - a.v) * t,
            color
        );
    }

    private static ulong Hash(
        ReadOnlySpan<byte> vertices,
        ReadOnlySpan<byte> indices
    ) {
        ulong value = 14_695_981_039_346_656_037UL;
        foreach (byte item in vertices)
        {
            value = unchecked((value ^ item) * 1_099_511_628_211UL);
        }
        foreach (byte item in indices)
        {
            value = unchecked((value ^ item) * 1_099_511_628_211UL);
        }
        return value;
    }

    private readonly record struct GeometryKey(
        ulong mesh,
        ulong revision,
        UIClipRectangle clip,
        int width,
        int height,
        Matrix transform
    );

    private sealed record GeometryState(
        GeometryKey key,
        byte[] vertices,
        byte[] indices,
        int vertexCount,
        int indexCount,
        bool index32,
        long revision
    );

    private readonly record struct PreparedCommand(
        PersistentBufferHandle vertices,
        PersistentBufferHandle indices,
        int indexCount,
        PersistentTextureHandle texture
    );

    private sealed class PreparedDrawable(
        RenderMaterialPass material,
        PreparedCommand[] draws,
        bool usesTexture
    ) : IPreparedViewDrawable
    {
        public void Encode(RenderCommandEncoder commands)
        {
            material.Bind(commands);
            commands.SetStencil(RenderStencilState.disabled);
            foreach (PreparedCommand draw in draws)
            {
                if (usesTexture)
                {
                    commands.BindTexture(TEXTURE_BINDING, draw.texture, RenderSamplerState.linearClamp);
                }
                commands.BindVertexBuffer(draw.vertices);
                commands.BindIndexBuffer(draw.indices);
                commands.DrawIndexed(draw.indexCount);
            }
        }
    }
}
