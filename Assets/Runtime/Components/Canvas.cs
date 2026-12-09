using System;
using InnoEditor.Annotations;
using InnoEngine.Reflection;
using InnoEngine.Scene;
using InnoEngine.Serialization;
using InnoEngine.UI;

namespace Inno.Plugin.Canvas;

/// <summary>
/// Declares a retained UI document on this object's transformed world plane.
/// </summary>
[StableTypeID("385f32c2-aa2f-4383-82d0-dcedb722e680")]
[Icon(IconIDs.CANVAS)]
public sealed partial class Canvas : GameBehavior
{
    private readonly CanvasRenderState m_renderState = new();
    private UIContextHandle m_context;
    private UIDocumentHandle m_loadedDocument;
    private IUIService? m_ui;
    private Guid m_documentID;
    private long m_documentVersion;
    private int m_viewportWidth;
    private int m_viewportHeight;
    private float m_density;
    private int m_referenceWidth = 800;
    private int m_referenceHeight = 450;

    /// <summary>
    /// Creates a Canvas with an isolated Core event hub for its document interactions.
    /// </summary>
    public Canvas()
    {
        m_events = m_eventDispatcher.CreateHub();
    }

    /// <summary>
    /// Gets or sets the imported RML document displayed by this canvas.
    /// </summary>
    [SerializableProperty]
    [Header("Document", "Choose the UI document rendered on this object's world plane.")]
    [InspectorName("Source")]
    public UIDocumentAsset? document { get; set; }

    /// <summary>
    /// Gets or sets the fixed horizontal RML layout extent in logical pixels.
    /// </summary>
    [SerializableProperty]
    [Header("Layout", "Logical size used for layout before the scene Transform is applied.")]
    [InspectorName("Width (px)")]
    [Range(1, 4096)]
    public int referenceWidth
    {
        get => m_referenceWidth;
        set => m_referenceWidth = value is >= 1 and <= 4096
                                  ? value
                                  : throw new ArgumentOutOfRangeException(nameof(value));
    }

    /// <summary>
    /// Gets or sets the fixed vertical RML layout extent in logical pixels.
    /// </summary>
    [SerializableProperty]
    [InspectorName("Height (px)")]
    [Range(1, 4096)]
    public int referenceHeight
    {
        get => m_referenceHeight;
        set => m_referenceHeight = value is >= 1 and <= 4096
                                   ? value
                                   : throw new ArgumentOutOfRangeException(nameof(value));
    }

    /// <summary>
    /// Gets whether the plugin currently owns a live UI context for this component.
    /// </summary>
    public bool isReady => m_ui is { } ui && IsCurrentDocument(ui, m_context, m_loadedDocument);

    /// <summary>
    /// Replaces an element's children with escaped plain text.
    /// </summary>
    /// <param name="elementID">
    /// The target element identifier.
    /// </param>
    /// <param name="text">
    /// The replacement text.
    /// </param>
    /// <returns>
    /// <see langword="true"/> when the active document contained the target element.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    /// The Canvas has not created its runtime document.
    /// </exception>
    public bool SetText(
        string elementID,
        string text
    ) {
        var (ui, context, loaded) = RequireDocument();
        return ui.SetText(context, loaded, elementID, text);
    }

    /// <summary>
    /// Replaces an element's children with explicitly language-tagged document content.
    /// </summary>
    /// <param name="elementID">
    /// The target element identifier.
    /// </param>
    /// <param name="content">
    /// The replacement language-tagged fragment.
    /// </param>
    /// <returns>
    /// <see langword="true"/> when the active document contained the target element.
    /// </returns>
    public bool SetContent(
        string elementID,
        UIDocumentFragment content
    ) {
        var (ui, context, loaded) = RequireDocument();
        return ui.SetContent(context, loaded, elementID, content);
    }

    /// <summary>
    /// Sets one attribute on an element in the active document.
    /// </summary>
    /// <param name="elementID">
    /// The target element identifier.
    /// </param>
    /// <param name="name">
    /// The attribute name.
    /// </param>
    /// <param name="value">
    /// The attribute value.
    /// </param>
    /// <returns>
    /// <see langword="true"/> when the active document contained the target element.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    /// The Canvas has not created its runtime document.
    /// </exception>
    public bool SetAttribute(
        string elementID,
        string name,
        string value
    ) {
        var (ui, context, loaded) = RequireDocument();
        return ui.SetAttribute(context, loaded, elementID, name, value);
    }

    /// <summary>
    /// Activates or deactivates one class on an element in the active document.
    /// </summary>
    /// <param name="elementID">
    /// The target element identifier.
    /// </param>
    /// <param name="className">
    /// The class name.
    /// </param>
    /// <param name="active">
    /// Whether the class should be active.
    /// </param>
    /// <returns>
    /// <see langword="true"/> when the active document contained the target element.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    /// The Canvas has not created its runtime document.
    /// </exception>
    public bool SetClass(
        string elementID,
        string className,
        bool active
    ) {
        var (ui, context, loaded) = RequireDocument();
        return ui.SetClass(context, loaded, elementID, className, active);
    }

    /// <summary>
    /// Registers one in-memory texture source for use by the active RML document.
    /// </summary>
    /// <param name="source">
    /// The source name referenced by RML.
    /// </param>
    /// <param name="texture">
    /// The immutable RGBA8 texture.
    /// </param>
    /// <exception cref="InvalidOperationException">
    /// The Canvas has not created its runtime context.
    /// </exception>
    public void RegisterTexture(
        string source,
        UITextureData texture
    ) {
        var (ui, context, _) = RequireDocument();
        ui.RegisterTexture(context, source, texture);
    }

    internal CanvasRenderState renderState => m_renderState;

    /// <inheritdoc/>
    protected override void Update()
    {
        if (m_ui is { } ui && !IsCurrentDocument(ui, m_context, m_loadedDocument))
        {
            ReleaseDocument();
        }
        m_eventDispatcher.Flush();
    }

    /// <inheritdoc/>
    protected override void OnDisable() => ReleaseDocument();

    /// <inheritdoc/>
    protected override void OnDestroy()
    {
        try
        {
            ReleaseDocument();
        }
        finally
        {
            m_events.Dispose();
        }
    }

    internal (IUIService ui, UIContextHandle context, UIDocumentHandle loadedDocument) EnsureDocument(
        int width,
        int height,
        float density
    ) {
        if (!isActiveAndEnabled)
        {
            throw new InvalidOperationException("Canvas must be attached to an active object and enabled.");
        }
        UIDocumentAsset source = document is { isMissing: false, source: not null } available
                                 ? available
                                 : throw new InvalidOperationException("Canvas has no usable UI document.");
        IUIService ui = UIExecutionContext.current;
        if (m_context.isValid
            && (!ReferenceEquals(m_ui, ui) || m_documentID != source.identity.persistentID
                || m_documentVersion != source.contentVersion)
        ) {
            ReleaseDocument();
        }
        if (!m_context.isValid)
        {
            UIContextHandle context = ui.CreateContext(
                new UIContextOptions($"Canvas/{identity.runtimeIdentity}", width, height, density)
            );
            try
            {
                UIDocumentHandle loaded = ui.LoadDocument(context, source);
                ui.ShowDocument(context, loaded);
                m_ui = ui;
                m_context = context;
                m_loadedDocument = loaded;
                m_documentID = source.identity.persistentID;
                m_documentVersion = source.contentVersion;
                m_viewportWidth = width;
                m_viewportHeight = height;
                m_density = density;
            }
            catch
            {
                ui.DestroyContext(context);
                throw;
            }
        }
        else if (m_viewportWidth != width || m_viewportHeight != height || m_density != density)
        {
            ui.SetViewport(m_context, width, height, density);
            m_viewportWidth = width;
            m_viewportHeight = height;
            m_density = density;
        }
        return (ui, m_context, m_loadedDocument);
    }

    internal bool IsCurrentDocument(
        IUIService ui,
        UIContextHandle context,
        UIDocumentHandle loadedDocument
    ) => !isDestroyed && isActiveAndEnabled
         && ReferenceEquals(m_ui, ui) && m_context == context && m_loadedDocument == loadedDocument
         && document is { isMissing: false, source: not null } source
         && source.identity.persistentID == m_documentID && source.contentVersion == m_documentVersion;

    private void ReleaseDocument()
    {
        m_eventDispatcher.DiscardPending();
        IUIService? ui = m_ui;
        UIContextHandle context = m_context;
        m_ui = null;
        m_context = default;
        m_loadedDocument = default;
        m_renderState.Clear();
        if (ui is not null && context.isValid)
        {
            try
            {
                ui.DestroyContext(context);
            }
            catch (ObjectDisposedException) { }
        }
    }

    private (IUIService ui, UIContextHandle context, UIDocumentHandle document) RequireDocument()
        => EnsureDocument(
            m_context.isValid ? m_viewportWidth : referenceWidth,
            m_context.isValid ? m_viewportHeight : referenceHeight,
            m_context.isValid ? m_density : 1f
        );
}
