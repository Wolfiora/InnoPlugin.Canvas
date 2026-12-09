using System;
using System.Collections.Generic;
using InnoEngine.Events;
using InnoEngine.UI;

namespace Inno.Plugin.Canvas;

public sealed partial class Canvas
{
    private readonly EventDispatcher m_eventDispatcher = new();
    private readonly EventHub m_events;

    /// <summary>
    /// Subscribes to document interactions through this Canvas's Core event hub.
    /// </summary>
    /// <param name="handler">
    /// The callback invoked for each document event.
    /// </param>
    /// <param name="priority">
    /// Listener priority within this Canvas. Higher values run first.
    /// </param>
    /// <returns>
    /// A token that removes the listener when disposed.
    /// </returns>
    public IDisposable Listen(
        Action<UIEvent> handler,
        int priority = 0
    ) {
        ArgumentNullException.ThrowIfNull(handler);
        return m_events.Listen<CanvasUIEvent>(uiEvent =>
        {
            if (m_ui is { } ui && IsCurrentDocument(ui, m_context, uiEvent.value.document))
            {
                handler(uiEvent.value);
            }
        }, priority);
    }

    /// <summary>
    /// Subscribes to one event on an identified element in this Canvas's document.
    /// </summary>
    /// <param name="elementID">
    /// The case-sensitive element identifier in the document.
    /// </param>
    /// <param name="eventType">
    /// The kind of UI event to receive.
    /// </param>
    /// <param name="handler">
    /// The callback invoked during this scene's update.
    /// </param>
    /// <param name="priority">
    /// Listener priority within this Canvas. Higher values run first.
    /// </param>
    /// <returns>
    /// A token that removes the listener when disposed.
    /// </returns>
    public IDisposable Listen(
        string elementID,
        UIEventType eventType,
        Action<UIEvent> handler,
        int priority = 0
    ) {
        ArgumentException.ThrowIfNullOrWhiteSpace(elementID);
        ArgumentNullException.ThrowIfNull(handler);
        return Listen(uiEvent =>
        {
            if (uiEvent.type == eventType && uiEvent.targetID == elementID)
            {
                handler(uiEvent);
            }
        }, priority);
    }

    internal void PublishEvents(IReadOnlyList<UIEvent> events)
    {
        ArgumentNullException.ThrowIfNull(events);
        foreach (UIEvent uiEvent in events)
        {
            if (uiEvent.document == m_loadedDocument)
            {
                m_eventDispatcher.Enqueue(new CanvasUIEvent(uiEvent));
            }
        }
    }

    private sealed class CanvasUIEvent(UIEvent value) : Event
    {
        internal UIEvent value { get; } = value;
    }
}
